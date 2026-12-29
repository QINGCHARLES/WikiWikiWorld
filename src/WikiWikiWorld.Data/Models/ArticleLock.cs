namespace WikiWikiWorld.Data.Models;

/// <summary>
/// Limits editing of one article to chosen roles. The article is unlocked when it has no row. The lock follows the
/// article's canonical identifier, so moving the article to another address keeps it locked.
/// </summary>
public sealed class ArticleLock
{
	/// <summary>Gets the site the article belongs to.</summary>
	public int SiteId { get; init; }

	/// <summary>Gets the culture of the edition the article belongs to.</summary>
	public required string Culture { get; init; }

	/// <summary>Gets the identifier shared by every revision of the locked article.</summary>
	public Guid CanonicalArticleId { get; init; }

	/// <summary>
	/// Gets or sets the names of the roles that may edit besides Administrator, which always may. Empty means
	/// Administrators only. Stored as a JSON array.
	/// </summary>
	public List<string> AllowedRoles { get; set; } = [];

	/// <summary>Gets or sets the reason shown to people who cannot edit, or <see langword="null"/> when none was given.</summary>
	public string? Reason { get; set; }

	/// <summary>Gets or sets the account that locked the article or last changed its lock; null when that account no longer exists.</summary>
	public Guid? LockedByUserId { get; set; }

	/// <summary>Gets or sets when the article was locked or its lock was last changed.</summary>
	public DateTimeOffset DateLocked { get; set; }
}
