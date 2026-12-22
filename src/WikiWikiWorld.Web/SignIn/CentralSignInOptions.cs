using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Settings for the central login that every wiki and magazedia.org share. Each wiki shows its own
/// forms and shares the session through the SSO site at <see cref="Authority"/>. With no authority, sessions are not shared.
/// </summary>
public sealed class CentralSignInOptions : IValidatableObject
{
	/// <summary>The configuration section name.</summary>
	public const string SectionName = "CentralSignIn";

	/// <summary>Gets or sets the HTTPS origin of the login site, such as <c>https://wikiwikiworld.org</c>. Empty turns the feature off.</summary>
	public string? Authority { get; set; }

	/// <summary>Gets or sets the login site's name, used in its pages and as the sender of account emails.</summary>
	[Required]
	public string SiteName { get; set; } = "WikiWikiWorld";

	/// <summary>
	/// Gets or sets the wiki host whose account forms are used when the visitor's own site has none: for the clients in
	/// <see cref="Clients"/>, and for registration on a wiki that cannot send email.
	/// </summary>
	public string? FormsHost { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the wikis reach the login site over the loopback address. They run in the
	/// same process, so this avoids depending on the host routing a container's traffic to its own public address. TLS
	/// still checks the login site's name.
	/// </summary>
	public bool UseLoopbackBackchannel { get; set; } = true;

	/// <summary>Gets or sets the separately deployed websites that may use the login.</summary>
	public List<ExternalSignInClient> Clients { get; set; } = [];

	/// <summary>Gets a value indicating whether the central login is turned on.</summary>
	public bool IsEnabled => !string.IsNullOrWhiteSpace(Authority);

	/// <summary>Gets the login site's address.</summary>
	/// <returns>The HTTPS origin.</returns>
	/// <exception cref="InvalidOperationException">The central login is turned off.</exception>
	public Uri GetAuthorityUri() => IsEnabled ? new Uri(Authority!) : throw new InvalidOperationException("The central login is not configured.");

	/// <summary>Builds the address of one of this application's hosts. They all use the port of <see cref="Authority"/>.</summary>
	/// <param name="Host">The host, without port.</param>
	/// <returns>The HTTPS origin, without a trailing slash.</returns>
	public string GetOrigin(string Host) => new UriBuilder(GetAuthorityUri()) { Host = Host }.Uri.GetLeftPart(UriPartial.Authority);

	/// <summary>Determines whether a request host is the login site.</summary>
	/// <param name="Host">The request host, without port.</param>
	/// <returns>True for the login site's host; always false when the feature is off.</returns>
	public bool IsSignInHost(string? Host) => IsEnabled && string.Equals(Host, GetAuthorityUri().Host, StringComparison.OrdinalIgnoreCase);

	/// <summary>Checks that the authority is a bare HTTPS origin and that every client is complete.</summary>
	/// <param name="Context">The validation context.</param>
	/// <returns>The problems found.</returns>
	public IEnumerable<ValidationResult> Validate(ValidationContext Context)
	{
		if (!IsEnabled)
			yield break;

		if (!IsHttpsOrigin(Authority))
			yield return new ValidationResult("CentralSignIn:Authority must be an HTTPS origin without a path.", [nameof(Authority)]);

		if (string.IsNullOrWhiteSpace(FormsHost))
			yield return new ValidationResult("CentralSignIn:FormsHost must name the wiki whose account forms other sites use.", [nameof(FormsHost)]);

		foreach (ExternalSignInClient Client in Clients)
		{
			if (string.IsNullOrWhiteSpace(Client.ClientId) || Client.ClientId == SignInDefaults.WikiClientId)
				yield return new ValidationResult("Each CentralSignIn client needs its own ClientId.", [nameof(Clients)]);
			if (!IsHttpsOrigin(Client.BaseUrl))
				yield return new ValidationResult($"CentralSignIn client {Client.ClientId} needs an HTTPS origin as its BaseUrl.", [nameof(Clients)]);
		}
	}

	/// <summary>Determines whether an address is an HTTPS scheme, host and optional port with nothing after it.</summary>
	/// <param name="Address">The address to check.</param>
	/// <returns>True for a bare HTTPS origin.</returns>
	private static bool IsHttpsOrigin(string? Address) =>
		Uri.TryCreate(Address, UriKind.Absolute, out Uri? Parsed) && Parsed.Scheme == Uri.UriSchemeHttps
			&& Parsed.PathAndQuery == "/" && Parsed.Fragment.Length == 0 && Parsed.UserInfo.Length == 0;
}

/// <summary>A website outside this application that signs its visitors in through the central login.</summary>
public sealed class ExternalSignInClient
{
	/// <summary>Gets or sets the client identifier it sends.</summary>
	public string ClientId { get; set; } = string.Empty;

	/// <summary>Gets or sets the name shown to operators.</summary>
	public string DisplayName { get; set; } = string.Empty;

	/// <summary>Gets or sets its HTTPS origin. Visitors are only ever sent back to fixed paths under this address.</summary>
	public string BaseUrl { get; set; } = string.Empty;

	/// <summary>Gets or sets its secret, from the environment and never from a tracked file. Without one the client is not registered.</summary>
	public string? Secret { get; set; }

	/// <summary>Gets or sets a value indicating whether it may ask for a visitor's access to the magazedia.org catalogue.</summary>
	public bool MayReadCatalogueAccess { get; set; }
}
