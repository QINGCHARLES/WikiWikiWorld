namespace WikiWikiWorld.Data.Models;

/// <summary>What an <see cref="EmailVerification"/> proves when it is used.</summary>
public enum EmailVerificationPurpose
{
	/// <summary>Confirms the address of a new or changed account.</summary>
	Verify,

	/// <summary>Allows the account's password to be reset.</summary>
	Reset,
}

/// <summary>
/// One email sent to prove control of an address: it carries a link token and a short code, either of which works
/// once. Only hashes are stored. Sending a new one for the same account and purpose voids the earlier ones, and the
/// rows double as the record of how many emails each address has been sent.
/// </summary>
public sealed class EmailVerification
{
	/// <summary>Gets the row identifier.</summary>
	public int Id { get; init; }

	/// <summary>Gets the account the email was sent for.</summary>
	public required Guid UserId { get; init; }

	/// <summary>Gets what the email proves.</summary>
	public required EmailVerificationPurpose Purpose { get; init; }

	/// <summary>
	/// Gets the normalized address the email was sent to. Verification succeeds only while the account still has this
	/// address, and the per-recipient send caps count by it.
	/// </summary>
	public required string NormalizedEmail { get; init; }

	/// <summary>Gets the SHA-256 hash of the link token, as lowercase hex.</summary>
	public required string LinkTokenHash { get; init; }

	/// <summary>Gets the SHA-256 hash of <see cref="CodeSalt"/> followed by the code, as lowercase hex.</summary>
	public required string CodeHash { get; init; }

	/// <summary>Gets the random salt for <see cref="CodeHash"/>, as lowercase hex.</summary>
	public required string CodeSalt { get; init; }

	/// <summary>Gets when the email was sent.</summary>
	public required DateTimeOffset DateCreated { get; init; }

	/// <summary>Gets when the link stops working.</summary>
	public required DateTimeOffset DateLinkExpires { get; init; }

	/// <summary>Gets when the code stops working.</summary>
	public required DateTimeOffset DateCodeExpires { get; init; }

	/// <summary>Gets or sets how many wrong codes have been entered; reaching the limit voids the row.</summary>
	public int FailedCodeAttempts { get; set; }

	/// <summary>Gets or sets when the row was used or voided by a newer email; <see langword="null"/> while usable.</summary>
	public DateTimeOffset? DateConsumed { get; set; }
}
