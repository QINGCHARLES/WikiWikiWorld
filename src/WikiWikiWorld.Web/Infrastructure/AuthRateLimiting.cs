using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.SignIn;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>
/// Per-client rate limits for sign-in, registration and the account email pages, using ASP.NET Core's built-in rate limiter.
/// Apply a policy with <c>[EnableRateLimiting(AuthRateLimiting.SignInPolicy)]</c>; only POST requests count.
/// <see cref="TextSearchPolicy"/> is different: it limits how many slow pages are built at once, whoever asks.
/// </summary>
public static class AuthRateLimiting
{
	/// <summary>Policy shared by the login page and <c>POST api/auth/token</c>, so the two count together.</summary>
	public const string SignInPolicy = "SignIn";

	/// <summary>Policy for the registration form.</summary>
	public const string RegisterPolicy = "Register";

	/// <summary>Policy for pages that take a verification or password-reset code.</summary>
	public const string CodePolicy = "Code";

	/// <summary>Policy for pages that send an account email: resend, correct the address, and forgot password.</summary>
	public const string AccountEmailPolicy = "AccountEmail";

	/// <summary>
	/// Policy for pages that search the text of every article. A crawler requesting them faster than they finish once
	/// used all the server's CPU and stopped the whole site (2026-12-22).
	/// </summary>
	public const string TextSearchPolicy = "TextSearch";

	/// <summary>Registers the rate limiter with the account policies and the 429 response.</summary>
	/// <param name="Services">The service collection.</param>
	/// <returns>The same service collection.</returns>
	public static IServiceCollection AddAuthRateLimiting(this IServiceCollection Services) =>
		Services.AddRateLimiter(Options =>
		{
			Options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
			Options.AddPolicy(SignInPolicy, Context => CreatePartition(Context, static Limits =>
				RateLimiter.CreateChained(
					CreateWindow(Limits.SignInAttemptsPerMinute, TimeSpan.FromMinutes(1)),
					CreateWindow(Limits.SignInAttemptsPerHour, TimeSpan.FromHours(1)))));
			Options.AddPolicy(RegisterPolicy, Context => CreatePartition(Context, static Limits =>
				CreateWindow(Limits.RegistrationAttemptsPerHour, TimeSpan.FromHours(1))));
			Options.AddPolicy(CodePolicy, Context => CreatePartition(Context, static Limits =>
				CreateWindow(Limits.CodeAttemptsPer15Minutes, TimeSpan.FromMinutes(15))));
			Options.AddPolicy(AccountEmailPolicy, Context => CreatePartition(Context, static Limits =>
				CreateWindow(Limits.AccountEmailRequestsPerHour, TimeSpan.FromHours(1))));
			// One search at a time for visitors and one for members, so a crawler cannot take the members' turn. Authentication
			// runs later, so the session cookie's presence decides; a false cookie only gains the second turn.
			Options.AddPolicy(TextSearchPolicy, static Context => RateLimitPartition.GetConcurrencyLimiter(
				Context.Request.Cookies.ContainsKey(SignInDefaults.SessionCookieName),
				static _ => new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 2, QueueProcessingOrder = QueueProcessingOrder.OldestFirst }));
			Options.OnRejected = OnRejectedAsync;
		});

	/// <summary>
	/// Returns the key identifying one client: an IPv4 address, or the /64 network of an IPv6 address, since a
	/// single home or server is normally given a whole /64.
	/// </summary>
	/// <param name="ClientAddress">The remote address of the request.</param>
	/// <returns>The partition key, or <c>unknown</c> when there is no address.</returns>
	public static string GetClientKey(IPAddress? ClientAddress)
	{
		if (ClientAddress is null)
			return "unknown";

		if (ClientAddress.IsIPv4MappedToIPv6)
			ClientAddress = ClientAddress.MapToIPv4();

		if (ClientAddress.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
			return ClientAddress.ToString();

		Span<byte> Bytes = stackalloc byte[16];
		ClientAddress.TryWriteBytes(Bytes, out _);
		Bytes[8..].Clear();
		return $"{new IPAddress(Bytes)}/64";
	}

	/// <summary>
	/// Picks the partition for a request: no limit for anything but POST or for a client key configured in
	/// <see cref="AuthRateLimitOptions.SharedAddresses"/>, otherwise one limiter per client.
	/// </summary>
	/// <param name="Context">The request.</param>
	/// <param name="CreateLimiter">Builds the limiter for a new client from the configured limits.</param>
	/// <returns>The rate-limit partition for the request.</returns>
	private static RateLimitPartition<string> CreatePartition(HttpContext Context, Func<AuthRateLimitOptions, RateLimiter> CreateLimiter)
	{
		if (!HttpMethods.IsPost(Context.Request.Method))
			return RateLimitPartition.GetNoLimiter(string.Empty);

		AuthRateLimitOptions Limits = Context.RequestServices.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value;
		string ClientKey = GetClientKey(Context.Connection.RemoteIpAddress);
		if (Limits.SharedAddresses.Contains(ClientKey, StringComparer.OrdinalIgnoreCase))
			return RateLimitPartition.GetNoLimiter(string.Empty);

		return RateLimitPartition.Get(ClientKey, _ => CreateLimiter(Limits));
	}

	/// <summary>Creates a fixed-window limiter that refuses at once rather than queueing.</summary>
	/// <param name="PermitLimit">Requests allowed per window.</param>
	/// <param name="Window">The window length.</param>
	/// <returns>The limiter.</returns>
	private static FixedWindowRateLimiter CreateWindow(int PermitLimit, TimeSpan Window) =>
		new(new FixedWindowRateLimiterOptions { PermitLimit = PermitLimit, Window = Window, QueueLimit = 0, AutoReplenishment = true });

	/// <summary>
	/// Completes a refused request: sets <c>Retry-After</c> when known, logs the event and, for API requests,
	/// writes a short text body. Page requests are left empty so the status-code page explains the refusal.
	/// </summary>
	/// <param name="Context">The rejection context.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A task that completes when the response is written.</returns>
	private static ValueTask OnRejectedAsync(OnRejectedContext Context, CancellationToken CancellationToken)
	{
		HttpContext Http = Context.HttpContext;
		if (Context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan RetryAfter))
		{
			Http.Response.Headers.RetryAfter = ((int)Math.Ceiling(RetryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
		}

		if (Http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == TextSearchPolicy)
		{
			// Not a sign-in event, and too frequent during a crawl to log.
			Http.Response.Headers.RetryAfter = "60";
			return ValueTask.CompletedTask;
		}

		string Policy = Http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "unknown";
		Http.RequestServices.GetRequiredService<AuthEventLog>().RateLimited(Policy, Http.Request.Path, Http.Connection.RemoteIpAddress);

		return Http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
			? new ValueTask(Http.Response.WriteAsync("Too many attempts. Wait and try again later.", CancellationToken))
			: ValueTask.CompletedTask;
	}
}
