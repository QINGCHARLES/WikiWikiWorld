using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Diagnostics;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>
/// Reports completed HTTP 500 responses to LoveRats LogWeb without delaying the response.
/// </summary>
/// <param name="HttpClientFactory">Provides the client configured for the LogWeb ingestion endpoint.</param>
/// <param name="HostEnvironment">Identifies the deployment environment for submitted events.</param>
/// <param name="Logger">Records delivery problems in the application's own logs.</param>
/// <param name="ApiKey">The LogWeb credential used to authenticate each submission.</param>
internal sealed class LogWebErrorReporter(
	IHttpClientFactory HttpClientFactory,
	IHostEnvironment HostEnvironment,
	ILogger<LogWebErrorReporter> Logger,
	string ApiKey) : BackgroundService
{
	internal const string ClientName = "LogWeb";
	private static readonly Uri Endpoint = new("https://log.iloverats.lol/api/logevent");
	private readonly Channel<string> PendingEvents = Channel.CreateBounded<string>(new BoundedChannelOptions(128)
	{
		SingleReader = true
	});

	/// <summary>
	/// Captures the original request target and queues one event if the completed response status is 500.
	/// </summary>
	/// <param name="Context">The request before redirects or error-page re-execution.</param>
	public void ObserveResponse(HttpContext Context)
	{
		HostString Host = Context.Request.Host;
		PathString Path = Context.Request.PathBase + Context.Request.Path;
		string Method = Context.Request.Method;
		Context.Response.OnCompleted(() =>
		{
			if (Context.Response.StatusCode == StatusCodes.Status500InternalServerError)
			{
				string Message = $"HTTP 500 for {Method} {Host.ToUriComponent()}{Path.ToUriComponent()} (request {Context.TraceIdentifier})";
				if (Context.Features.Get<IExceptionHandlerFeature>() is { } ExceptionFeature)
				{
					Message += $"\nException: {ExceptionFeature.Error.GetType().FullName}";
				}

				if (!PendingEvents.Writer.TryWrite(Message))
				{
					Logger.LogWarning("LogWeb's delivery queue is full. Dropped the HTTP 500 event for request {RequestId}.", Context.TraceIdentifier);
				}
			}

			return Task.CompletedTask;
		});
	}

	/// <summary>
	/// Sends queued events serially. Each submission is attempted once because LogWeb creates a new row for every POST.
	/// </summary>
	/// <param name="CancellationToken">Cancels the queue reader and any in-flight delivery on application shutdown.</param>
	/// <returns>A task that runs until the application stops.</returns>
	protected override async Task ExecuteAsync(CancellationToken CancellationToken)
	{
		string EnvironmentName = HostEnvironment.IsProduction() ? "Production" : HostEnvironment.IsStaging() ? "Staging" : "Dev";

		await foreach (string Message in PendingEvents.Reader.ReadAllAsync(CancellationToken))
		{
			using HttpClient Client = HttpClientFactory.CreateClient(ClientName);
			using HttpRequestMessage Request = new(HttpMethod.Post, Endpoint)
			{
				Content = JsonContent.Create(new { Source = "WikiWikiWorld", Severity = "Error", Environment = EnvironmentName, Message })
			};
			try
			{
				Request.Headers.Add("X-Api-Key", ApiKey);
				using HttpResponseMessage Response = await Client.SendAsync(Request, HttpCompletionOption.ResponseHeadersRead, CancellationToken);
				if (Response.StatusCode != HttpStatusCode.Created)
				{
					Logger.LogWarning("LogWeb rejected an HTTP 500 event with HTTP {LogWebStatusCode}.", (int)Response.StatusCode);
				}
			}
			catch (HttpRequestException Exception)
			{
				Logger.LogWarning("LogWeb delivery failed with HTTP transport error {HttpRequestError}.", Exception.HttpRequestError);
			}
			catch (FormatException)
			{
				Logger.LogWarning("LogWeb delivery failed because the API key is not a valid HTTP header value.");
			}
			catch (OperationCanceledException) when (!CancellationToken.IsCancellationRequested)
			{
				Logger.LogWarning("LogWeb delivery timed out.");
			}
		}
	}
}
