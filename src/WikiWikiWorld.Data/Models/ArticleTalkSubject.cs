namespace WikiWikiWorld.Data.Models;

/// <summary>
/// Represents a subject in an article's talk page.
/// </summary>
public sealed record ArticleTalkSubject
{
    /// <summary>
    /// Gets the unique identifier for this subject.
    /// </summary>
    public int Id { get; init; }

    /// <summary>
    /// Gets the site identifier.
    /// </summary>
    public int SiteId { get; init; }

    /// <summary>
    /// Gets the canonical article identifier.
    /// </summary>
    public Guid CanonicalArticleId { get; init; }

    /// <summary>
    /// Gets the subject text.
    /// </summary>
    public required string Subject { get; init; }

    /// <summary>
    /// Gets the URL slug for the subject.
    /// </summary>
    public required string UrlSlug { get; init; }

    /// <summary>
    /// Gets the user identifier who created this subject.
    /// </summary>
    public Guid CreatedByUserId { get; init; }

    /// <summary>
    /// Gets the date and time when this subject was created.
    /// </summary>
    public DateTimeOffset DateCreated { get; init; }

    /// <summary>
    /// Gets the date and time when this subject was deleted, if applicable.
    /// </summary>
    public DateTimeOffset? DateDeleted { get; init; }

	/// <summary>UTC time of pinning, or null for a topic in the regular chronological list.</summary>
	public DateTimeOffset? DatePinned { get; set; }

	/// <summary>Account that pinned this topic, cleared on unpin or account removal.</summary>
	public Guid? PinnedByUserId { get; set; }

	/// <summary>
	/// UTC time the topic became VIP-only, or null for a topic everyone can see. Only accounts allowed to see VIP-only
	/// topics may find it; for everyone else it is treated as missing.
	/// </summary>
	public DateTimeOffset? DateRestricted { get; set; }

	/// <summary>Account that made this topic VIP-only, cleared when it is opened again or the account is removed.</summary>
	public Guid? RestrictedByUserId { get; set; }

    /// <summary>
    /// Gets the posts associated with this subject.
    /// </summary>
    public ICollection<ArticleTalkSubjectPost> ArticleTalkSubjectPosts { get; init; } = [];
}

