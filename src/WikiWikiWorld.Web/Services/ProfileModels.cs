namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Identifies the contributor and the viewer's relationship to them for profile and account pages.
/// </summary>
public sealed record class ProfileHeader
{
	/// <summary>
	/// Gets the profile owner's user identifier.
	/// </summary>
	public required Guid UserId { get; init; }

	/// <summary>
	/// Gets the profile owner's user name as stored, which may differ in case from the requested route value.
	/// </summary>
	public required string UserName { get; init; }

	/// <summary>
	/// Gets the application-relative avatar URL, or <see langword="null"/> when the user has no profile picture.
	/// </summary>
	public string? AvatarPath { get; init; }

	/// <summary>
	/// Gets the instant the account was created, falling back to the user's first revision for accounts registered
	/// before join dates were recorded; <see langword="null"/> when neither is known.
	/// </summary>
	public DateTimeOffset? DateJoined { get; init; }

	/// <summary>
	/// Gets a value indicating whether the signed-in viewer owns this profile.
	/// </summary>
	public required bool IsOwner { get; init; }

	/// <summary>
	/// Gets a value indicating whether the viewer is signed in.
	/// </summary>
	public required bool IsViewerAuthenticated { get; init; }

	/// <summary>
	/// Gets a value indicating whether the viewer may see VIP-only discussion topics, so the activity feed can include
	/// posts in them.
	/// </summary>
	public required bool ViewerMayViewRestrictedTalk { get; init; }

	/// <summary>
	/// Gets a value indicating whether the user has an existing profile article (the <c>@UserName</c> user page).
	/// </summary>
	public required bool HasProfileArticle { get; init; }

	/// <summary>
	/// Gets a value indicating whether the profile article has been written, as opposed to still holding the
	/// placeholder text of the user page created at registration.
	/// </summary>
	public required bool IsProfileArticleWritten { get; init; }

	/// <summary>
	/// Gets the profile article's <c>{{ShortDescription}}</c> text, shown as the one-line bio, or <see langword="null"/>.
	/// </summary>
	public string? Summary { get; init; }

	/// <summary>
	/// Gets the contribution totals for the current site and culture.
	/// </summary>
	public required ProfileStats Stats { get; init; }

	/// <summary>Gets whether this profile has any public bookmark lists, including empty lists.</summary>
	public bool HasPublicBookmarkLists { get; init; }

	/// <summary>
	/// Gets the canonical path shared by the profile and its underlying user article.
	/// </summary>
	public string ProfilePath => $"/@{UserName}";
}

/// <summary>
/// Contribution totals for one user on the current site and culture. Deleted revisions are excluded, and so
/// are revisions of user pages.
/// </summary>
public sealed record class ProfileStats
{
	/// <summary>
	/// Gets the number of article revisions the user has saved, excluding user pages.
	/// </summary>
	public required int EditCount { get; init; }

	/// <summary>
	/// Gets the number of distinct articles, other than user pages, the user has saved at least one revision of.
	/// </summary>
	public required int ArticlesEditedCount { get; init; }

	/// <summary>
	/// Gets the number of articles whose first surviving revision the user wrote, excluding their own user page.
	/// </summary>
	public required int ArticlesStartedCount { get; init; }
}

/// <summary>
/// The contributor's public activity and optional authored profile.
/// </summary>
public sealed record class ProfileOverview
{
	/// <summary>
	/// Gets the most recent edits and talk posts, newest first.
	/// </summary>
	public required IReadOnlyList<ProfileActivityItem> RecentActivity { get; init; }

	/// <summary>
	/// Gets the current revision of the user's profile article, or <see langword="null"/> when they have not written one.
	/// </summary>
	public ArticleRevision? ProfileArticle { get; init; }
}

/// <summary>
/// Distinguishes the kinds of entries in the profile activity feed.
/// </summary>
public enum ProfileActivityKind
{
	/// <summary>
	/// The first surviving revision of an article.
	/// </summary>
	Created,

	/// <summary>
	/// A later revision of an existing article.
	/// </summary>
	Edited,

	/// <summary>
	/// A post in an article talk subject.
	/// </summary>
	Discussed
}

/// <summary>
/// One entry in the profile activity feed or contributions list.
/// </summary>
/// <param name="Kind">Whether the entry is a creation, an edit, or a talk post.</param>
/// <param name="Title">The article title, including the parent article for discussion posts.</param>
/// <param name="Path">The absolute URL path the entry links to.</param>
/// <param name="Summary">The edit summary or discussion subject, if any.</param>
/// <param name="ArticleType">The type of article the entry concerns.</param>
/// <param name="Date">When the revision or post was saved.</param>
public sealed record class ProfileActivityItem(
	ProfileActivityKind Kind,
	string Title,
	string Path,
	string? Summary,
	ArticleType ArticleType,
	DateTimeOffset Date);

/// <summary>
/// One page of a user's revisions, newest first.
/// </summary>
/// <param name="Items">The revisions on this page.</param>
/// <param name="PageNumber">The one-based page number.</param>
/// <param name="HasNextPage">Whether older revisions exist beyond this page.</param>
public sealed record class ProfileContributionPage(IReadOnlyList<ProfileActivityItem> Items, int PageNumber, bool HasNextPage);
