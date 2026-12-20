using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.Configuration;

/// <summary>How account emails leave the application.</summary>
public enum EmailDelivery
{
	/// <summary>Write each message as an <c>.eml</c> file in <see cref="EmailOptions.DropFolder"/>; nothing is sent.</summary>
	Files,

	/// <summary>Send through the site's Zoho CPaaS Agent.</summary>
	Zoho,
}

/// <summary>
/// Settings for account emails: verification, password reset and password-changed notices.
/// </summary>
/// <remarks>
/// Development writes files instead of sending, because its database is a copy of live and holds real addresses.
/// Each sending site has its own monitored mailbox and Agent key.
/// </remarks>
public sealed class EmailOptions : IValidatableObject
{
	/// <summary>The configuration section these settings bind to.</summary>
	public const string SectionName = "Email";

	/// <summary>Gets or sets how messages are delivered. Shared settings default to local file delivery.</summary>
	[Required]
	public EmailDelivery? Delivery { get; set; }

	/// <summary>Sender configuration indexed by the stable site ID, independent of site ordering.</summary>
	public Dictionary<int, EmailSite> Sites { get; set; } = [];

	/// <summary>
	/// Gets or sets the folder <see cref="EmailDelivery.Files"/> writes to; a relative path is under the data folder.
	/// </summary>
	public string DropFolder { get; set; } = "dev-mail";

	/// <summary>
	/// Gets or sets an address that receives every message in place of its real recipient, for end-to-end checks
	/// against a real inbox. The real recipient is named in the subject.
	/// </summary>
	[EmailAddress]
	public string? RedirectAllTo { get; set; }

	/// <summary>Gets or sets how many verification or reset emails one address may receive per hour.</summary>
	[Range(1, 100)]
	public int MaxPerRecipientPerHour { get; set; } = 3;

	/// <summary>Gets or sets how many verification or reset emails one address may receive per day.</summary>
	[Range(1, 1000)]
	public int MaxPerRecipientPerDay { get; set; } = 10;

	/// <summary>Gets or sets how long an account must wait before asking for the same kind of email again, in seconds.</summary>
	[Range(60, 3600)]
	public int ResendCooldownSeconds { get; set; } = 60;

	/// <summary>Checks configured senders without exposing their credentials in startup diagnostics.</summary>
	/// <param name="ValidationContext">The options validation context.</param>
	/// <returns>Configuration problems by site.</returns>
	public IEnumerable<ValidationResult> Validate(ValidationContext ValidationContext)
	{
		if (Sites.Count == 0)
			yield return new("Configure at least one Email:Sites sender.");

		foreach ((int Id, EmailSite Site) in Sites)
		{
			if (!new EmailAddressAttribute().IsValid(Site.FromAddress)
				|| !new RegularExpressionAttribute("#[0-9a-fA-F]{6}").IsValid(Site.Accent))
				yield return new($"Invalid Email:Sites:{Id} sender or accent.");

			if (Delivery == EmailDelivery.Zoho && (Site.Key.Length == 0 || Site.Key.Any(char.IsWhiteSpace)
				|| Site.Key.Equals(EmailSite.Scheme, StringComparison.OrdinalIgnoreCase)))
				yield return new($"Configure Email:Sites:{Id}:ApiKey for Zoho.");
		}
	}
}

/// <summary>Per-site sending identity and HTML accent. The display name comes from SiteConfiguration.</summary>
public sealed class EmailSite
{
	/// <summary>Monitored mailbox or forwarding alias for direct replies.</summary>
	public string FromAddress { get; set; } = string.Empty;

	/// <summary>Light brand color behind dark button text.</summary>
	public string Accent { get; set; } = "#e1e7ee";

	/// <summary>Agent credential from the environment, optionally including Zoho's authorization scheme.</summary>
	public string ApiKey { get; set; } = string.Empty;

	/// <summary>Strips the scheme included by Zoho's copy button so it appears exactly once.</summary>
	internal string Key => ApiKey.Trim().StartsWith(Scheme + " ", StringComparison.OrdinalIgnoreCase)
		? ApiKey.Trim()[(Scheme.Length + 1)..].Trim() : ApiKey.Trim();

	/// <summary>Authorization scheme for the Zoho CPaaS email endpoint.</summary>
	internal const string Scheme = "Zoho-enczapikey";
}
