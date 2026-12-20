using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.Configuration;

/// <summary>
/// Settings for Cloudflare Turnstile, the one-off captcha shown after a new account proves its email address.
/// </summary>
/// <remarks>
/// The site key is public and lives in appsettings. The secret key comes from the secrets file as
/// <c>Turnstile__SecretKey</c>. Development uses Cloudflare's published always-pass test keys.
/// </remarks>
public sealed class TurnstileOptions
{
	/// <summary>The configuration section these settings bind to.</summary>
	public const string SectionName = "Turnstile";

	/// <summary>Bind account activation to its own challenge.</summary>
	public const string SignupAction = "signup";

	/// <summary>Keep password-reset challenges separate from new account activation.</summary>
	public const string ResetAction = "password_reset";

	/// <summary>The script that renders the widget.</summary>
	public const string ScriptUrl = "https://challenges.cloudflare.com/turnstile/v0/api.js";

	/// <summary>The origin the widget's frame and script come from, for the Content-Security-Policy.</summary>
	public const string Origin = "https://challenges.cloudflare.com";

	/// <summary>Gets or sets the public site key rendered into the page.</summary>
	[Required]
	public string SiteKey { get; set; } = string.Empty;

	/// <summary>Gets or sets the secret key used to check tokens with Cloudflare.</summary>
	[Required]
	public string SecretKey { get; set; } = string.Empty;

	/// <summary>Gets or sets the endpoint tokens are checked against.</summary>
	[Required]
	[Url]
	public string VerifyEndpoint { get; set; } = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

	/// <summary>
	/// Gets or sets whether the hostname Cloudflare reports for a solved widget must match the request's host. On in
	/// production. Only development test keys may omit the action and report <c>example.com</c>.
	/// </summary>
	public bool VerifyHostname { get; set; } = true;
}
