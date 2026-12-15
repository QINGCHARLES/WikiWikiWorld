using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.Configuration;

/// <summary>How account emails leave the application.</summary>
public enum EmailDelivery
{
	/// <summary>Write each message as an <c>.eml</c> file in <see cref="EmailOptions.DropFolder"/>; nothing is sent.</summary>
	Files,

	/// <summary>Send through Postmark's HTTP API with <see cref="EmailOptions.ApiKey"/>.</summary>
	Postmark,
}

/// <summary>
/// Settings for account emails: verification, password reset and password-changed notices.
/// </summary>
/// <remarks>
/// Development writes files instead of sending, because its database is a copy of live and holds real addresses.
/// Production sends through Postmark; its server token comes from the secrets file as <c>Email__ApiKey</c>.
/// </remarks>
public sealed class EmailOptions : IValidatableObject
{
	/// <summary>The configuration section these settings bind to.</summary>
	public const string SectionName = "Email";

	/// <summary>Gets or sets how messages are delivered. There is no default, so each environment must choose.</summary>
	[Required]
	public EmailDelivery? Delivery { get; set; }

	/// <summary>Gets or sets the sender address. The display name is the name of the site the person is using.</summary>
	[Required]
	[EmailAddress]
	public string FromAddress { get; set; } = "no-reply@magazedia.com";

	/// <summary>Gets or sets the Postmark server token. Required when <see cref="Delivery"/> is Postmark.</summary>
	public string? ApiKey { get; set; }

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
	[Range(0, 3600)]
	public int ResendCooldownSeconds { get; set; } = 60;

	/// <summary>Requires <see cref="ApiKey"/> when sending through Postmark.</summary>
	/// <param name="ValidationContext">The validation context.</param>
	/// <returns>The validation failures, if any.</returns>
	public IEnumerable<ValidationResult> Validate(ValidationContext ValidationContext)
	{
		if (Delivery == EmailDelivery.Postmark && string.IsNullOrWhiteSpace(ApiKey))
			yield return new ValidationResult("Email:ApiKey is required when Email:Delivery is Postmark.", [nameof(ApiKey)]);
	}
}
