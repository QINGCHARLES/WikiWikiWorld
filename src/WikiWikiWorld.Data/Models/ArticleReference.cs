namespace WikiWikiWorld.Data.Models;

/// <summary>
/// The ways a page can point at another page. Values are stored in the database: never renumber them, only add.
/// </summary>
/// <remarks>
/// <see cref="HeaderImage"/> to <see cref="FileLink"/> come from the parsed article and are listed by "What uses this
/// file" in this order. <see cref="SourceLink"/> and <see cref="SourceFileLink"/> come from the raw text, so they also
/// cover links inside infobox fields and other directives, and are read by "What links here".
/// </remarks>
public enum ArticleReferenceKind
{
	/// <summary>A <c>{{HeaderImage file:…}}</c> banner.</summary>
	HeaderImage = 1,

	/// <summary>A <c>CoverImage=</c> item in a <c>{{CoverCarousel}}</c>.</summary>
	CoverCarousel = 2,

	/// <summary>An explicit <c>CoverImage=</c> on a <c>{{CoverGrid}}</c> tile.</summary>
	CoverGrid = 3,

	/// <summary>A block or inline <c>{{Image file:…}}</c>.</summary>
	Image = 4,

	/// <summary>A <c>{{Video file:…}}</c> player.</summary>
	Video = 5,

	/// <summary>The sprite sheet behind an <c>{{IssuePages}}</c> block.</summary>
	IssuePages = 6,

	/// <summary>A logo token in the article's display title.</summary>
	DisplayTitleLogo = 7,

	/// <summary>A <c>{{Redirect file:…}}</c> that sends readers to the file.</summary>
	Redirect = 8,

	/// <summary>An ordinary Markdown link to <c>file:…</c> that the article renders.</summary>
	FileLink = 9,

	/// <summary>A <c>](slug)</c> link anywhere in the raw text, without a <c>file:</c> prefix.</summary>
	SourceLink = 10,

	/// <summary>A <c>](file:slug)</c> link anywhere in the raw text.</summary>
	SourceFileLink = 11
}

/// <summary>Records that a current revision points at another page, whether or not that page exists.</summary>
/// <remarks>
/// Only current, undeleted revisions have rows. A target is found by slug alone: join filtered article revisions to
/// apply site, language and deletion scope.
/// </remarks>
public sealed class ArticleReference
{
	/// <summary>Gets the revision whose text or display title contains the reference.</summary>
	public int ArticleRevisionId { get; init; }

	/// <summary>Gets the target's slug in invariant lowercase, without the <c>file:</c> prefix.</summary>
	public required string TargetSlug { get; init; }

	/// <summary>Gets how the revision points at the target.</summary>
	public required ArticleReferenceKind Kind { get; init; }
}
