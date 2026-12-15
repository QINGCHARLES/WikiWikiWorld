using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.Configuration;

/// <summary>
/// Per-client limits on sign-in and registration attempts, applied by <see cref="Infrastructure.AuthRateLimiting"/>.
/// </summary>
/// <remarks>
/// Only POST requests count. A client is one IPv4 address or one IPv6 /64 network. The limits are deliberately
/// loose enough that a person retrying a forgotten password never meets them.
/// </remarks>
public sealed class AuthRateLimitOptions
{
	/// <summary>Configuration section bound at startup.</summary>
	public const string SectionName = "AuthRateLimits";

	/// <summary>Sign-in attempts (login page and API token, counted together) allowed per client per minute.</summary>
	[Range(1, int.MaxValue)]
	public int SignInAttemptsPerMinute { get; set; } = 10;

	/// <summary>Sign-in attempts (login page and API token, counted together) allowed per client per hour.</summary>
	[Range(1, int.MaxValue)]
	public int SignInAttemptsPerHour { get; set; } = 50;

	/// <summary>Registration form submissions allowed per client per hour, successful or not.</summary>
	[Range(1, int.MaxValue)]
	public int RegistrationAttemptsPerHour { get; set; } = 5;

	/// <summary>
	/// Verification and reset code entries allowed per client per 15 minutes. Each code also dies after five wrong
	/// tries, so this mostly stops one client working through many accounts.
	/// </summary>
	[Range(1, int.MaxValue)]
	public int CodeAttemptsPer15Minutes { get; set; } = 10;

	/// <summary>
	/// Requests that send an account email (resend, correct the address, forgot password) allowed per client per hour.
	/// Each recipient address is also capped separately, see <see cref="EmailOptions"/>.
	/// </summary>
	[Range(1, int.MaxValue)]
	public int AccountEmailRequestsPerHour { get; set; } = 5;

	/// <summary>
	/// Client keys (see <see cref="Infrastructure.AuthRateLimiting.GetClientKey"/>) that stand for many visitors
	/// at once, such as a container bridge gateway that relays every IPv6 connection. They are not rate limited:
	/// any shared bucket, however large, would let one bot lock every visitor behind the address out together.
	/// </summary>
	public string[] SharedAddresses { get; set; } = [];
}
