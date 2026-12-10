using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Collects the URLs of changed pages and tells search engines about them in batches through IndexNow.
/// </summary>
/// <remarks>
/// <see cref="IndexNowSaveInterceptor"/> queues URLs once a save commits. Every
/// <see cref="IndexNowOptions.BatchIntervalSeconds"/> the queue is drained, repeats are dropped, and one request per
/// host is posted, since a key file vouches for its own host only. A failed request is logged and not retried: the
/// sitemap still lists every page, so a lost batch only delays discovery. Nothing runs while no key is configured.
/// </remarks>
public sealed class IndexNowSubmitter(
	IHttpClientFactory HttpClientFactory,
	IOptions<IndexNowOptions> Options,
	ILogger<IndexNowSubmitter> Logger) : BackgroundService
{
	/// <summary>The name of the HTTP client registered for IndexNow requests.</summary>
	public const string ClientName = "IndexNow";

	/// <summary>The protocol's limit on URLs in one request.</summary>
	private const int MaxUrlsPerRequest = 10_000;

	/// <summary>How many URLs may wait between batches before new ones are dropped, bounding memory during a bulk import.</summary>
	private const int MaxPendingUrls = 50_000;

	/// <summary>How long the final batch may take while the application shuts down.</summary>
	private static readonly TimeSpan ShutdownFlushTimeout = TimeSpan.FromSeconds(10);

	private readonly Channel<Uri> PendingUrls = Channel.CreateBounded<Uri>(new BoundedChannelOptions(MaxPendingUrls)
	{
		FullMode = BoundedChannelFullMode.DropWrite,
		SingleReader = true
	});

	/// <summary>Gets a value indicating whether a key is configured, so changed URLs are worth collecting.</summary>
	public bool IsEnabled => Options.Value.IsEnabled;

	/// <summary>
	/// Queues changed page URLs for the next batch. Does nothing while IndexNow is off.
	/// </summary>
	/// <param name="Urls">Absolute https URLs of pages that were created, changed or deleted.</param>
	public void Enqueue(IEnumerable<Uri> Urls)
	{
		ArgumentNullException.ThrowIfNull(Urls);
		if (!IsEnabled)
			return;

		int DroppedCount = 0;
		foreach (Uri Url in Urls)
		{
			if (!PendingUrls.Writer.TryWrite(Url))
				DroppedCount++;
		}

		if (DroppedCount > 0)
			Logger.LogWarning("The IndexNow queue is full; {DroppedCount} changed URLs were not queued.", DroppedCount);
	}

	/// <summary>
	/// Sends the queued URLs on a fixed interval until the application stops, then sends what is left once more.
	/// </summary>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>A task that completes once the final batch has been sent or has timed out.</returns>
	protected override async Task ExecuteAsync(CancellationToken CancellationToken)
	{
		if (!IsEnabled)
			return;

		using PeriodicTimer Timer = new(TimeSpan.FromSeconds(Options.Value.BatchIntervalSeconds));
		try
		{
			while (await Timer.WaitForNextTickAsync(CancellationToken))
			{
				await SendPendingAsync(CancellationToken);
			}
		}
		catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
		{
			// Stopping: fall through to the final batch so saves from the last few minutes are not lost on a redeploy.
		}

		using CancellationTokenSource FinalBatch = new(ShutdownFlushTimeout);
		try
		{
			await SendPendingAsync(FinalBatch.Token);
		}
		catch (OperationCanceledException) when (FinalBatch.IsCancellationRequested)
		{
			Logger.LogWarning("The final IndexNow batch did not finish before shutdown.");
		}
	}

	/// <summary>
	/// Drains the queue, drops repeated URLs, and posts one request per host (split at the protocol's size limit).
	/// </summary>
	/// <param name="CancellationToken">Cancels the requests still to be sent.</param>
	/// <returns>A task that completes once every host's request has been answered or has failed.</returns>
	private async Task SendPendingAsync(CancellationToken CancellationToken)
	{
		HashSet<Uri> Urls = [];
		while (PendingUrls.Reader.TryRead(out Uri? Url))
		{
			Urls.Add(Url);
		}

		foreach (IGrouping<string, Uri> HostUrls in Urls.GroupBy(Url => Url.Host, StringComparer.OrdinalIgnoreCase))
		{
			foreach (Uri[] Chunk in HostUrls.Chunk(MaxUrlsPerRequest))
			{
				await SendAsync(HostUrls.Key, Chunk, CancellationToken);
			}
		}
	}

	/// <summary>
	/// Posts one batch of URLs on a single host to the IndexNow endpoint and logs the outcome.
	/// </summary>
	/// <param name="Host">The host every URL belongs to.</param>
	/// <param name="Urls">The URLs, at most <see cref="MaxUrlsPerRequest"/>.</param>
	/// <param name="CancellationToken">Cancels the request.</param>
	/// <returns>A task that completes once the response has been read or the request has failed.</returns>
	private async Task SendAsync(string Host, IReadOnlyList<Uri> Urls, CancellationToken CancellationToken)
	{
		IndexNowOptions Settings = Options.Value;
		string Key = Settings.Key!;
		IndexNowRequest Body = new(Host, Key, $"https://{Host}/{Key}.txt", [.. Urls.Select(Url => Url.AbsoluteUri)]);

		try
		{
			// Sent as a buffered string so the request has a Content-Length rather than a chunked body.
			using StringContent Content = new(JsonSerializer.Serialize(Body), Encoding.UTF8, MediaTypeNames.Application.Json);
			using HttpClient Client = HttpClientFactory.CreateClient(ClientName);
			using HttpResponseMessage Response = await Client.PostAsync(Settings.Endpoint, Content, CancellationToken);

			// 200 means received and 202 means received with the key still to be checked; anything else is a refusal.
			if (Response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Accepted)
			{
				Logger.LogInformation("IndexNow accepted {UrlCount} URLs for {Host} ({StatusCode}).", Urls.Count, Host, (int)Response.StatusCode);
			}
			else
			{
				Logger.LogWarning("IndexNow refused {UrlCount} URLs for {Host}: {StatusCode} {ReasonPhrase}.",
					Urls.Count, Host, (int)Response.StatusCode, Response.ReasonPhrase);
			}
		}
		catch (HttpRequestException Exception)
		{
			Logger.LogWarning(Exception, "Sending {UrlCount} URLs for {Host} to IndexNow failed.", Urls.Count, Host);
		}
		catch (OperationCanceledException) when (!CancellationToken.IsCancellationRequested)
		{
			Logger.LogWarning("Sending {UrlCount} URLs for {Host} to IndexNow timed out.", Urls.Count, Host);
		}
	}

	/// <summary>The JSON body of an IndexNow batch submission.</summary>
	/// <param name="Host">The host all <paramref name="UrlList"/> entries belong to.</param>
	/// <param name="Key">The site's IndexNow key.</param>
	/// <param name="KeyLocation">The absolute URL of the key file on <paramref name="Host"/>.</param>
	/// <param name="UrlList">The absolute URLs that changed.</param>
	private sealed record IndexNowRequest(
		[property: JsonPropertyName("host")] string Host,
		[property: JsonPropertyName("key")] string Key,
		[property: JsonPropertyName("keyLocation")] string KeyLocation,
		[property: JsonPropertyName("urlList")] IReadOnlyList<string> UrlList);
}
