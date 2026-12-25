using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Collects the URLs of changed pages and tells search engines about them in batches through IndexNow.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="IndexNowSaveInterceptor"/> queues pages once a save commits. Every
/// <see cref="IndexNowOptions.BatchIntervalSeconds"/> one request per host is posted, since a key file vouches for
/// its own host only. A page is announced at most once in 24 hours; if it changes again it waits until then. Each host
/// also has a daily limit, with full articles, downloads, renames and deletions ahead of stubs.
/// </para>
/// <para>
/// Notices sent and pages waiting are kept in <see cref="IndexNowOptions.StatePath"/>, because releases restart the
/// site several times a day. A failed request is logged and not retried: the sitemap still lists every page, so a
/// lost batch only delays discovery. Nothing runs while no key is configured.
/// </para>
/// </remarks>
public sealed class IndexNowSubmitter(
	IHttpClientFactory HttpClientFactory,
	IOptions<IndexNowOptions> Options,
	ILogger<IndexNowSubmitter> Logger) : BackgroundService
{
	/// <summary>The name of the HTTP client registered for IndexNow requests.</summary>
	public const string ClientName = "IndexNow";

	/// <summary>How many pages may wait before new stubs are dropped, bounding the state file during a bulk import.</summary>
	private const int MaxWaitingStubs = 10_000;

	/// <summary>How many pages may wait before anything new is dropped.</summary>
	private const int MaxWaitingPages = 20_000;

	/// <summary>The period in which a page is announced once and the daily limits apply.</summary>
	private static readonly TimeSpan LimitWindow = TimeSpan.FromHours(24);

	private readonly Lock StateLock = new();

	/// <summary>Pages to announce, by URL. Guarded by <see cref="StateLock"/>.</summary>
	private readonly Dictionary<string, WaitingPage> Waiting = new(StringComparer.Ordinal);

	/// <summary>Pages announced within <see cref="LimitWindow"/>, by URL. Guarded by <see cref="StateLock"/>.</summary>
	private readonly Dictionary<string, SentPage> Sent = new(StringComparer.Ordinal);

	/// <summary>Whether the state differs from the file. Guarded by <see cref="StateLock"/>.</summary>
	private bool HasUnsavedState;

	/// <summary>Gets a value indicating whether a key is configured, so changed pages are worth collecting.</summary>
	public bool IsEnabled => Options.Value.IsEnabled;

	/// <summary>
	/// Queues changed pages for the next batch with room. Does nothing while IndexNow is off.
	/// </summary>
	/// <param name="Pages">Pages that were created, substantially changed, moved, deleted or restored.</param>
	public void Enqueue(IEnumerable<IndexNowPage> Pages)
	{
		ArgumentNullException.ThrowIfNull(Pages);
		if (!IsEnabled)
			return;

		int DroppedCount = 0;
		lock (StateLock)
		{
			foreach (IndexNowPage Page in Pages)
			{
				string Url = Page.Url.AbsoluteUri;
				if (Waiting.TryGetValue(Url, out WaitingPage? Existing))
				{
					// Keep its place in the queue, and its higher priority if a later edit ranks lower.
					Waiting[Url] = Existing with { Priority = (IndexNowPriority)Math.Max((int)Existing.Priority, (int)Page.Priority) };
				}
				else if (Waiting.Count >= (Page.Priority == IndexNowPriority.Stub ? MaxWaitingStubs : MaxWaitingPages))
				{
					DroppedCount++;
					continue;
				}
				else
				{
					Waiting[Url] = new(Page.Priority, DateTimeOffset.UtcNow);
				}

				HasUnsavedState = true;
			}
		}

		if (DroppedCount > 0)
			Logger.LogWarning("The IndexNow queue is full; {DroppedCount} changed pages were not queued.", DroppedCount);
	}

	/// <summary>
	/// Sends waiting pages on a fixed interval until the application stops, saving the state after each round.
	/// </summary>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>A task that completes once the state has been saved for the next start.</returns>
	protected override async Task ExecuteAsync(CancellationToken CancellationToken)
	{
		if (!IsEnabled)
			return;

		LoadState();
		using PeriodicTimer Timer = new(TimeSpan.FromSeconds(Options.Value.BatchIntervalSeconds));
		try
		{
			while (await Timer.WaitForNextTickAsync(CancellationToken))
			{
				await SendWaitingAsync(CancellationToken);
				SaveState();
			}
		}
		catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
		{
			// Stopping: whatever is still waiting is saved below and sent after the restart.
		}
		finally
		{
			SaveState();
		}
	}

	/// <summary>
	/// Posts one request per host with the waiting pages its limits allow.
	/// </summary>
	/// <param name="CancellationToken">Cancels the requests still to be sent, leaving their pages waiting.</param>
	/// <returns>A task that completes once every host's request has been answered or has failed.</returns>
	private async Task SendWaitingAsync(CancellationToken CancellationToken)
	{
		foreach (KeyValuePair<string, string[]> Batch in SelectBatches())
		{
			Dictionary<string, WaitingPage> Taken = [];
			lock (StateLock)
			{
				// Taken out first, so an edit saved during the request is queued again rather than lost.
				foreach (string Url in Batch.Value)
				{
					if (Waiting.Remove(Url, out WaitingPage? Page))
						Taken[Url] = Page;
				}
			}

			bool IsAccepted;
			try
			{
				IsAccepted = await SendAsync(Batch.Key, Batch.Value, CancellationToken);
			}
			catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
			{
				lock (StateLock)
				{
					foreach (KeyValuePair<string, WaitingPage> Page in Taken)
						Waiting[Page.Key] = Page.Value;
				}

				throw;
			}

			lock (StateLock)
			{
				HasUnsavedState = true;
				if (IsAccepted)
				{
					DateTimeOffset Now = DateTimeOffset.UtcNow;
					foreach (KeyValuePair<string, WaitingPage> Page in Taken)
						Sent[Page.Key] = new(Page.Value.Priority, Now);
				}
			}
		}
	}

	/// <summary>
	/// Chooses each host's next pages: those not announced in the last 24 hours, full pages before stubs and older
	/// changes before newer ones, within what is left of the daily limits.
	/// </summary>
	/// <returns>The URLs to send, by host; hosts with nothing to send are absent.</returns>
	private Dictionary<string, string[]> SelectBatches()
	{
		IndexNowOptions Settings = Options.Value;
		Dictionary<string, string[]> Batches = new(StringComparer.OrdinalIgnoreCase);
		lock (StateLock)
		{
			DateTimeOffset WindowStart = DateTimeOffset.UtcNow - LimitWindow;
			foreach (string Url in Sent.Where(Page => Page.Value.DateSent <= WindowStart).Select(Page => Page.Key).ToArray())
			{
				Sent.Remove(Url);
				HasUnsavedState = true;
			}

			ILookup<string, IndexNowPriority> SentByHost = Sent.ToLookup(
				Page => new Uri(Page.Key).Host, Page => Page.Value.Priority, StringComparer.OrdinalIgnoreCase);
			foreach (IGrouping<string, KeyValuePair<string, WaitingPage>> HostPages in Waiting
				.Where(Page => !Sent.ContainsKey(Page.Key))
				.GroupBy(Page => new Uri(Page.Key).Host, StringComparer.OrdinalIgnoreCase))
			{
				int Room = Math.Max(0, Settings.DailyLimit - SentByHost[HostPages.Key].Count());
				int StubRoom = Math.Max(0, Settings.DailyStubLimit - SentByHost[HostPages.Key].Count(Priority => Priority == IndexNowPriority.Stub));
				KeyValuePair<string, WaitingPage>[] Ordered = [.. HostPages.OrderBy(Page => Page.Value.DateQueued)];
				string[] Urls =
				[
					.. Ordered.Where(Page => Page.Value.Priority == IndexNowPriority.Full)
						.Concat(Ordered.Where(Page => Page.Value.Priority == IndexNowPriority.Stub).Take(StubRoom))
						.Take(Room)
						.Select(Page => Page.Key)
				];
				if (Urls.Length > 0)
					Batches[HostPages.Key] = Urls;
			}
		}

		return Batches;
	}

	/// <summary>
	/// Restores the notices and waiting pages of the previous run. A missing or unreadable file means starting afresh,
	/// which at worst repeats a day's notices.
	/// </summary>
	private void LoadState()
	{
		string StatePath = Options.Value.StatePath;
		try
		{
			if (!File.Exists(StatePath) || JsonSerializer.Deserialize<IndexNowState>(File.ReadAllText(StatePath)) is not { } State)
				return;

			lock (StateLock)
			{
				foreach (KeyValuePair<string, SentPage> Page in State.Sent ?? [])
					Sent.TryAdd(Page.Key, Page.Value);
				foreach (KeyValuePair<string, WaitingPage> Page in State.Waiting ?? [])
					Waiting.TryAdd(Page.Key, Page.Value);
			}
		}
		catch (Exception Exception) when (Exception is IOException or UnauthorizedAccessException or JsonException)
		{
			Logger.LogWarning(Exception, "The IndexNow state could not be read; starting without it.");
		}
	}

	/// <summary>
	/// Writes the state if it changed, replacing the file in one step so a crash cannot leave half of it.
	/// </summary>
	private void SaveState()
	{
		string Json;
		lock (StateLock)
		{
			if (!HasUnsavedState)
				return;

			Json = JsonSerializer.Serialize(new IndexNowState(Sent, Waiting));
			HasUnsavedState = false;
		}

		string StatePath = Options.Value.StatePath;
		try
		{
			File.WriteAllText(StatePath + ".tmp", Json);
			File.Move(StatePath + ".tmp", StatePath, overwrite: true);
		}
		catch (Exception Exception) when (Exception is IOException or UnauthorizedAccessException)
		{
			Logger.LogWarning(Exception, "The IndexNow state could not be saved.");
			lock (StateLock)
			{
				HasUnsavedState = true;
			}
		}
	}

	/// <summary>
	/// Posts one batch of URLs on a single host to the IndexNow endpoint and logs the outcome.
	/// </summary>
	/// <param name="Host">The host every URL belongs to.</param>
	/// <param name="Urls">The URLs. The daily limit keeps them within the protocol's 10,000 a request.</param>
	/// <param name="CancellationToken">Cancels the request.</param>
	/// <returns><see langword="true"/> when the endpoint accepted the batch.</returns>
	private async Task<bool> SendAsync(string Host, IReadOnlyList<string> Urls, CancellationToken CancellationToken)
	{
		IndexNowOptions Settings = Options.Value;
		string Key = Settings.Key!;
		IndexNowRequest Body = new(Host, Key, $"https://{Host}/{Key}.txt", Urls);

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
				return true;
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

		return false;
	}

	/// <summary>A page waiting to be announced.</summary>
	/// <param name="Priority">How soon it should be announced.</param>
	/// <param name="DateQueued">When its first unannounced change was saved, in UTC.</param>
	private sealed record WaitingPage(IndexNowPriority Priority, DateTimeOffset DateQueued);

	/// <summary>A page announced recently.</summary>
	/// <param name="Priority">The priority it was sent with, which decides the limit it counts against.</param>
	/// <param name="DateSent">When the endpoint accepted it, in UTC.</param>
	private sealed record SentPage(IndexNowPriority Priority, DateTimeOffset DateSent);

	/// <summary>The contents of the state file.</summary>
	/// <param name="Sent">Pages announced in the last 24 hours, by URL.</param>
	/// <param name="Waiting">Pages still to be announced, by URL.</param>
	private sealed record IndexNowState(Dictionary<string, SentPage>? Sent, Dictionary<string, WaitingPage>? Waiting);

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
