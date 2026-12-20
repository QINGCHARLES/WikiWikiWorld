using System.Net;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>The result of checking a Turnstile token.</summary>
public enum TurnstileOutcome
{
	/// <summary>Cloudflare confirmed the token for this site.</summary>
	Passed,

	/// <summary>The token was missing, invalid, already used, expired, or issued for another hostname.</summary>
	Failed,

	/// <summary>Cloudflare could not be reached or answered with an error. The check fails closed.</summary>
	Unavailable,
}

/// <summary>
/// Checks a Cloudflare Turnstile token on the server with the <c>siteverify</c> endpoint. A token can be redeemed
/// only once, so a replayed token fails.
/// </summary>
/// <param name="Options">The Turnstile settings.</param>
/// <param name="Sites">Configured public hosts for this deployment.</param>
/// <param name="HttpClientFactory">Creates the <see cref="ClientName"/> client.</param>
/// <param name="Logger">Logs an unreachable verifier.</param>
public sealed partial class TurnstileVerifier(
	IOptions<TurnstileOptions> Options,
	IOptions<SiteConfiguration> Sites,
	IHttpClientFactory HttpClientFactory,
	ILogger<TurnstileVerifier> Logger)
{
	/// <summary>The name of the HTTP client used for <c>siteverify</c>.</summary>
	public const string ClientName = "Turnstile";

	/// <summary>The form field the widget writes its token into.</summary>
	public const string ResponseFieldName = "cf-turnstile-response";

	/// <summary>
	/// Checks a token with Cloudflare.
	/// </summary>
	/// <param name="Token">The token the widget posted, if any.</param>
	/// <param name="ClientAddress">The visitor's address, passed on as Cloudflare recommends.</param>
	/// <param name="ExpectedHostname">The host the page was served from.</param>
	/// <param name="ExpectedAction">Action assigned to this handler, independent of the submitted form.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>Whether the token passed, failed, or could not be checked.</returns>
	public async Task<TurnstileOutcome> VerifyAsync(string? Token, IPAddress? ClientAddress, string ExpectedHostname, string ExpectedAction, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(Token) || Token.Length > 2048)
			return TurnstileOutcome.Failed;

		TurnstileOptions Settings = Options.Value;
		Dictionary<string, string> Form = new()
		{
			["secret"] = Settings.SecretKey,
			["response"] = Token,
		};
		if (ClientAddress is not null)
			Form["remoteip"] = (ClientAddress.IsIPv4MappedToIPv6 ? ClientAddress.MapToIPv4() : ClientAddress).ToString();

		SiteVerifyResponse? Result;
		try
		{
			using HttpClient Client = HttpClientFactory.CreateClient(ClientName);
			using FormUrlEncodedContent Content = new(Form);
			using HttpResponseMessage Response = await Client.PostAsync(Settings.VerifyEndpoint, Content, CancellationToken);
			if (!Response.IsSuccessStatusCode)
			{
				LogUnavailable(Logger, $"HTTP {(int)Response.StatusCode}");
				return TurnstileOutcome.Unavailable;
			}

			Result = await Response.Content.ReadFromJsonAsync<SiteVerifyResponse>(CancellationToken);
		}
		catch (Exception Error) when (Error is HttpRequestException or System.Text.Json.JsonException
			|| (Error is TaskCanceledException && !CancellationToken.IsCancellationRequested))
		{
			LogUnavailable(Logger, Error.GetType().Name);
			return TurnstileOutcome.Unavailable;
		}

		if (Result is null)
			return TurnstileOutcome.Unavailable;

		if (Result.ErrorCodes?.Contains("internal-error", StringComparer.Ordinal) == true)
			return TurnstileOutcome.Unavailable;

		if (!Result.Success)
			return TurnstileOutcome.Failed;

		// Cloudflare's development keys return example.com without an action.
		if (!Settings.VerifyHostname)
			return Result.Hostname == "example.com" && Result.Action is null ? TurnstileOutcome.Passed : TurnstileOutcome.Failed;

		return string.Equals(Result.Action, ExpectedAction, StringComparison.Ordinal)
			&& string.Equals(Result.Hostname, ExpectedHostname, StringComparison.OrdinalIgnoreCase)
			&& !ExpectedHostname.Equals("localhost", StringComparison.OrdinalIgnoreCase)
			&& !ExpectedHostname.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
			&& !IPAddress.TryParse(ExpectedHostname, out _)
			&& Sites.Value.Sites.Any(Site => Site.Domains.Contains(ExpectedHostname, StringComparer.OrdinalIgnoreCase))
			? TurnstileOutcome.Passed
			: TurnstileOutcome.Failed;
	}

	/// <summary>The parts of Cloudflare's <c>siteverify</c> answer that are checked.</summary>
	/// <param name="Success">Whether the token is valid.</param>
	/// <param name="Hostname">The hostname the widget was solved on.</param>
	/// <param name="Action">The action Cloudflare associated with this token.</param>
	/// <param name="ErrorCodes">Cloudflare's error codes, if any.</param>
	private sealed record class SiteVerifyResponse(
		[property: JsonPropertyName("success")] bool Success,
		[property: JsonPropertyName("hostname")] string? Hostname,
		[property: JsonPropertyName("action")] string? Action,
		[property: JsonPropertyName("error-codes")] string[]? ErrorCodes);

	/// <summary>Logs a verifier that could not be reached.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Reason">What went wrong.</param>
	[LoggerMessage(EventId = 7011, Level = LogLevel.Warning, Message = "Turnstile siteverify unavailable: {Reason}")]
	private static partial void LogUnavailable(ILogger Logger, string Reason);
}
