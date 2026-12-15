using System.Net;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>Why a sign-in attempt was refused, as written to the auth event log.</summary>
public enum SignInFailureReason
{
	/// <summary>No account has the given username.</summary>
	UnknownAccount,

	/// <summary>The account exists but an administrator has disabled it.</summary>
	DisabledAccount,

	/// <summary>The account is the development-only test account and this is not Development.</summary>
	ReservedAccount,

	/// <summary>The password did not match.</summary>
	WrongPassword,

	/// <summary>Identity lockout is in force after repeated wrong passwords.</summary>
	LockedOut,

	/// <summary>Identity refused the sign-in for another reason, such as an unconfirmed account.</summary>
	NotAllowed
}

/// <summary>Why an entered verification or password-reset code was not accepted.</summary>
public enum CodeRejectionReason
{
	/// <summary>No usable email is waiting: none was sent, it was used, a newer one replaced it, or its code expired.</summary>
	NoneWaiting,

	/// <summary>The code did not match.</summary>
	WrongCode,

	/// <summary>The code did not match and that was the last allowed try, so the email can no longer be used.</summary>
	TooManyAttempts,
}

/// <summary>Why a registration form submission was refused before any account was created.</summary>
public enum RegistrationRejectionReason
{
	/// <summary>The hidden field that people never see was filled in.</summary>
	Honeypot,

	/// <summary>The form came back sooner after it was served than a person can fill it in.</summary>
	SubmittedTooFast,

	/// <summary>The form's signed issue time was missing, tampered with or older than its lifetime.</summary>
	MissingOrExpiredForm,

	/// <summary>The username or email belongs to the development-only test account.</summary>
	ReservedAccount
}

/// <summary>
/// Writes one structured line per refused sign-in, refused registration and rate-limit hit, under a single
/// logger category so the lines can be filtered, counted or matched by a log watcher such as fail2ban.
/// </summary>
/// <remarks>
/// Lines carry the client address, the endpoint and a reason. They never carry the submitted username, email or
/// password: a password typed into the username box would otherwise land in the log.
/// </remarks>
/// <param name="Logger">The logger for the <c>WikiWikiWorld.Web.Infrastructure.AuthEventLog</c> category.</param>
public sealed partial class AuthEventLog(ILogger<AuthEventLog> Logger)
{
	/// <summary>Records a refused sign-in attempt.</summary>
	/// <param name="Endpoint">Where the attempt was made, such as <c>login</c> or <c>api/auth/token</c>.</param>
	/// <param name="ClientAddress">The remote address of the request, if known.</param>
	/// <param name="Reason">Why the attempt was refused.</param>
	public void SignInFailed(string Endpoint, IPAddress? ClientAddress, SignInFailureReason Reason) =>
		LogSignInFailed(Logger, Endpoint, Describe(ClientAddress), Reason);

	/// <summary>Records a registration submission refused by the bot checks or the reserved-account rule.</summary>
	/// <param name="ClientAddress">The remote address of the request, if known.</param>
	/// <param name="Reason">Why the submission was refused.</param>
	public void RegistrationRejected(IPAddress? ClientAddress, RegistrationRejectionReason Reason) =>
		LogRegistrationRejected(Logger, Describe(ClientAddress), Reason);

	/// <summary>Records an entered code that was not accepted.</summary>
	/// <param name="Purpose">What the code was for: Verify or Reset.</param>
	/// <param name="ClientAddress">The remote address of the request, if known.</param>
	/// <param name="Reason">Why the code was not accepted.</param>
	public void CodeRejected(string Purpose, IPAddress? ClientAddress, CodeRejectionReason Reason) =>
		LogCodeRejected(Logger, Purpose, Describe(ClientAddress), Reason);

	/// <summary>Records a captcha that was failed or could not be checked.</summary>
	/// <param name="Endpoint">The page that asked for the captcha.</param>
	/// <param name="ClientAddress">The remote address of the request, if known.</param>
	/// <param name="Outcome">The verifier's outcome, such as Failed or Unavailable.</param>
	public void CaptchaFailed(string Endpoint, IPAddress? ClientAddress, string Outcome) =>
		LogCaptchaFailed(Logger, Endpoint, Describe(ClientAddress), Outcome);

	/// <summary>Records a request turned away by an auth rate limit.</summary>
	/// <param name="Policy">The rate-limit policy that refused the request.</param>
	/// <param name="Path">The request path.</param>
	/// <param name="ClientAddress">The remote address of the request, if known.</param>
	public void RateLimited(string Policy, string Path, IPAddress? ClientAddress) =>
		LogRateLimited(Logger, Policy, Path, Describe(ClientAddress));

	/// <summary>Formats a remote address for the log, writing IPv4-mapped IPv6 addresses in their IPv4 form.</summary>
	/// <param name="ClientAddress">The remote address, or <see langword="null"/> when the server could not tell.</param>
	/// <returns>The address as text, or <c>unknown</c>.</returns>
	private static string Describe(IPAddress? ClientAddress) =>
		ClientAddress is null ? "unknown"
		: ClientAddress.IsIPv4MappedToIPv6 ? ClientAddress.MapToIPv4().ToString()
		: ClientAddress.ToString();

	/// <summary>Source-generated writer for <see cref="SignInFailed"/>.</summary>
	/// <param name="Logger">The logger to write to.</param>
	/// <param name="Endpoint">Where the attempt was made.</param>
	/// <param name="ClientAddress">The formatted client address.</param>
	/// <param name="Reason">Why the attempt was refused.</param>
	[LoggerMessage(EventId = 7001, Level = LogLevel.Information, Message = "Auth sign-in refused at {Endpoint} from {ClientAddress}: {Reason}")]
	private static partial void LogSignInFailed(ILogger Logger, string Endpoint, string ClientAddress, SignInFailureReason Reason);

	/// <summary>Source-generated writer for <see cref="RegistrationRejected"/>.</summary>
	/// <param name="Logger">The logger to write to.</param>
	/// <param name="ClientAddress">The formatted client address.</param>
	/// <param name="Reason">Why the submission was refused.</param>
	[LoggerMessage(EventId = 7002, Level = LogLevel.Information, Message = "Auth registration refused from {ClientAddress}: {Reason}")]
	private static partial void LogRegistrationRejected(ILogger Logger, string ClientAddress, RegistrationRejectionReason Reason);

	/// <summary>Source-generated writer for <see cref="RateLimited"/>.</summary>
	/// <param name="Logger">The logger to write to.</param>
	/// <param name="Policy">The rate-limit policy that refused the request.</param>
	/// <param name="Path">The request path.</param>
	/// <param name="ClientAddress">The formatted client address.</param>
	[LoggerMessage(EventId = 7003, Level = LogLevel.Warning, Message = "Auth rate limit {Policy} hit at {Path} from {ClientAddress}")]
	private static partial void LogRateLimited(ILogger Logger, string Policy, string Path, string ClientAddress);

	/// <summary>Writes event 7004.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Purpose">What the code was for.</param>
	/// <param name="ClientAddress">The formatted client address.</param>
	/// <param name="Reason">Why the code was not accepted.</param>
	[LoggerMessage(EventId = 7004, Level = LogLevel.Information, Message = "Auth {Purpose} code refused from {ClientAddress}: {Reason}")]
	private static partial void LogCodeRejected(ILogger Logger, string Purpose, string ClientAddress, CodeRejectionReason Reason);

	/// <summary>Writes event 7005.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Endpoint">The page that asked for the captcha.</param>
	/// <param name="ClientAddress">The formatted client address.</param>
	/// <param name="Outcome">The verifier's outcome.</param>
	[LoggerMessage(EventId = 7005, Level = LogLevel.Information, Message = "Auth captcha not passed at {Endpoint} from {ClientAddress}: {Outcome}")]
	private static partial void LogCaptchaFailed(ILogger Logger, string Endpoint, string ClientAddress, string Outcome);
}
