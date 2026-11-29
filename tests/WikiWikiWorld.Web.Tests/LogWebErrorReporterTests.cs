using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WikiWikiWorld.Web.Infrastructure;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies reporting against real HTTP response completion and exception-handler re-execution.
/// </summary>
public sealed class LogWebErrorReporterTests
{
	/// <summary>
	/// Ensures explicit and exception-generated 500s are sent once with their original site and path.
	/// </summary>
	/// <returns>A task that completes after the local server and delivery worker have stopped.</returns>
	[Fact]
	public async Task ReportsOnlyCompleted500sAcrossHosts()
	{
		Channel<JsonElement> Events = Channel.CreateUnbounded<JsonElement>();
		WebApplicationBuilder Builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
		{
			EnvironmentName = Environments.Production,
			ContentRootPath = Path.GetTempPath()
		});
		Builder.WebHost.UseUrls("http://127.0.0.1:0");
		Builder.Services.AddHttpClient(LogWebErrorReporter.ClientName)
			.ConfigurePrimaryHttpMessageHandler(() => new LogWebReceiver(Events.Writer));
		await using WebApplication App = Builder.Build();
		using LogWebErrorReporter Reporter = new(App.Services.GetRequiredService<IHttpClientFactory>(), App.Environment,
			App.Services.GetRequiredService<ILogger<LogWebErrorReporter>>(), "test-key");
		App.Use((Context, Next) =>
		{
			Reporter.ObserveResponse(Context);
			return Next(Context);
		});
		App.UseExceptionHandler("/Error");
		App.UseRouting();
		App.MapGet("/Error", () => Results.Text("Error page", statusCode: StatusCodes.Status500InternalServerError));
		App.MapGet("/throws", static string () => throw new InvalidOperationException("private diagnostic"));
		App.MapGet("/explicit", () => Results.StatusCode(StatusCodes.Status500InternalServerError));
		App.MapGet("/unavailable", () => Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

		using CancellationTokenSource Deadline = new(TimeSpan.FromSeconds(15));
		await Reporter.StartAsync(Deadline.Token);
		await App.StartAsync(Deadline.Token);
		using HttpClient Client = new() { BaseAddress = new Uri(Assert.Single(App.Urls)) };
		Client.DefaultRequestHeaders.Host = "en.magazedia.com";
		using HttpResponseMessage Failure = await Client.GetAsync("/throws?token=private", Deadline.Token);
		Assert.Equal(HttpStatusCode.InternalServerError, Failure.StatusCode);
		Assert.Equal("Error page", await Failure.Content.ReadAsStringAsync(Deadline.Token));
		JsonElement First = await Events.Reader.ReadAsync(Deadline.Token);
		Assert.Equal("WikiWikiWorld", First.GetProperty("source").GetString());
		Assert.Equal("Error", First.GetProperty("severity").GetString());
		Assert.Equal("Production", First.GetProperty("environment").GetString());
		string? Message = First.GetProperty("message").GetString();
		Assert.StartsWith("HTTP 500 for GET en.magazedia.com/throws (request ", Message);
		Assert.Contains("System.InvalidOperationException", Message, StringComparison.Ordinal);
		Assert.DoesNotContain("private", Message, StringComparison.Ordinal);

		Client.DefaultRequestHeaders.Host = "en.cinepedia.wiki";
		using HttpResponseMessage Missing = await Client.GetAsync("/missing", Deadline.Token);
		Assert.Equal(HttpStatusCode.NotFound, Missing.StatusCode);
		using HttpResponseMessage Unavailable = await Client.GetAsync("/unavailable", Deadline.Token);
		Assert.Equal(HttpStatusCode.ServiceUnavailable, Unavailable.StatusCode);
		using HttpResponseMessage Explicit = await Client.GetAsync("/explicit", Deadline.Token);
		Assert.Equal(HttpStatusCode.InternalServerError, Explicit.StatusCode);
		JsonElement Second = await Events.Reader.ReadAsync(Deadline.Token);
		Assert.StartsWith("HTTP 500 for GET en.cinepedia.wiki/explicit (request ", Second.GetProperty("message").GetString());
		await App.StopAsync(Deadline.Token);
		await Reporter.StopAsync(Deadline.Token);
		Assert.False(Events.Reader.TryRead(out _));
	}

	/// <summary>Captures authenticated JSON submissions without contacting the production receiver.</summary>
	/// <param name="Events">Receives each submitted event for assertions.</param>
	private sealed class LogWebReceiver(ChannelWriter<JsonElement> Events) : HttpMessageHandler
	{
		/// <inheritdoc/>
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage Request, CancellationToken CancellationToken)
		{
			Assert.Equal(HttpMethod.Post, Request.Method);
			Assert.Equal("https://log.iloverats.lol/api/logevent", Request.RequestUri?.AbsoluteUri);
			Assert.Equal("test-key", Assert.Single(Request.Headers.GetValues("X-Api-Key")));
			JsonElement Event = await Request.Content!.ReadFromJsonAsync<JsonElement>(CancellationToken);
			await Events.WriteAsync(Event, CancellationToken);
			return new HttpResponseMessage(HttpStatusCode.Created);
		}
	}
}
