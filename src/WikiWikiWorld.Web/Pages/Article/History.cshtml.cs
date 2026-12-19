using System.Globalization;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.Helpers;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Page model for viewing the revision history of an article.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class ArticleHistoryModel(WikiWikiWorldDbContext Context, SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
    // Bind query string parameters (SupportsGet enables binding on GET requests).
    /// <summary>
    /// Gets or sets the URL slug of the article.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string UrlSlug { get; set; } = string.Empty;

    /// <summary>
    /// Gets the canonical article path for the current article revision.
    /// </summary>
    public string CanonicalArticlePath { get; private set; } = string.Empty;

    // List of all article revisions.
    /// <summary>
    /// Gets the list of revisions for the article.
    /// </summary>
    public IReadOnlyList<ArticleRevision> ArticleRevisions { get; private set; } = [];

    /// <summary>
    /// Gets a dictionary mapping user IDs to usernames for display.
    /// </summary>
    public IReadOnlyDictionary<Guid, string> UserNames { get; private set; } = new Dictionary<Guid, string>();

    /// <summary>
    /// Gets a dictionary mapping user IDs to profile picture GUIDs.
    /// </summary>
    public IReadOnlyDictionary<Guid, Guid?> UserProfilePics { get; private set; } = new Dictionary<Guid, Guid?>();

    /// <summary>
    /// Gets the title of the current revision, or the latest available revision if the article has no current revision.
    /// </summary>
    public string ArticleTitle { get; private set; } = string.Empty;

	/// <summary>Identifies an older visible revision within this article's history.</summary>
	[BindProperty(SupportsGet = true, Name = "fromrevision")]
	public int? From { get; set; }

	/// <summary>Identifies the later revision being examined.</summary>
	[BindProperty(SupportsGet = true, Name = "torevision")]
	public int? To { get; set; }

	/// <summary>Requests literal Markdown instead of readable text.</summary>
	[BindProperty(SupportsGet = true)]
	public bool Source { get; set; }

	/// <summary>Forces the separate comparison view even for small changes.</summary>
	[BindProperty(SupportsGet = true)]
	public bool Full { get; set; }

	/// <summary>The selected pair, restricted to non-deleted revisions of the resolved article.</summary>
	public RevisionDiff? Comparison { get; private set; }

	/// <summary>One-based position of the passage displayed beneath the selected revision.</summary>
	[BindProperty(SupportsGet = true)]
	public int PassageNumber { get; set; } = 1;

	/// <summary>Builds a link to a specific pair without carrying unrelated query parameters.</summary>
	/// <param name="Earlier">An older revision ID.</param>
	/// <param name="Later">A newer revision ID.</param>
	/// <param name="Expanded">Open the dedicated comparison page.</param>
	/// <param name="Markdown">Show source instead of prose.</param>
	/// <returns>A canonical history URL with the selected pair.</returns>
	public string CompareUrl(int Earlier, int Later, bool Expanded = false, bool Markdown = false) =>
		$"{CanonicalArticlePath}/history?fromrevision={Earlier}&torevision={Later}" + (Expanded ? "&full=true" : "") + (Markdown ? "&source=true" : "");

    /// <summary>
    /// Loads an article's history across slug changes and redirects former addresses to the current history.
    /// </summary>
    /// <param name="CancellationToken">A token that cancels the database reads when the request ends.</param>
    /// <param name="LegacyFrom">Older revision from a bookmark created before the query keys were renamed.</param>
    /// <param name="LegacyTo">Newer revision paired with the legacy older revision.</param>
    /// <returns>The history page, a redirect to its current address, or an error result for an invalid or missing article.</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken,
		[FromQuery(Name = "from")] int? LegacyFrom = null, [FromQuery(Name = "to")] int? LegacyTo = null)
    {
		if (From is null && To is null)
		{
			From = LegacyFrom;
			To = LegacyTo;
		}

		if (SiteId <= 0 || string.IsNullOrWhiteSpace(Culture) || string.IsNullOrWhiteSpace(UrlSlug))
			return BadRequest("Invalid parameters.");

		// History is a maintenance view of an article, not content for search results.
		AllowSearchEngineIndexingOfPage = false;

		string RequestedUrlSlug = UrlSlug;
		string LookupUrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
		UrlSlug = LookupUrlSlug;

		// A current article at this slug takes precedence over any former occupants.
		Guid? CanonicalArticleId = await Context.EditionArticles
			.Where(r => r.UrlSlug == LookupUrlSlug)
			.OrderByDescending(r => r.IsCurrent)
			.ThenByDescending(r => r.DateCreated)
			.Select(r => (Guid?)r.CanonicalArticleId)
			.FirstOrDefaultAsync(CancellationToken);

		if (CanonicalArticleId is null)
			return NotFound("No revisions found for this article.");

		ArticleRevisionsByCanonicalIdSpec HistorySpec = new(CanonicalArticleId.Value, MaxDate: null);
		ArticleRevisions = await Context.ArticleRevisions.WithSpecification(HistorySpec)
			.OrderByDescending(r => r.DateCreated).ThenByDescending(r => r.Id).ToListAsync(CancellationToken);

		ArticleRevision? CurrentRevision = ArticleRevisions.FirstOrDefault(r => r.IsCurrent) ?? ArticleRevisions.FirstOrDefault();
		if (CurrentRevision is null)
			return NotFound("No revisions found for this article.");

		CanonicalArticlePath = ArticleUrlHelper.BuildArticlePath(CurrentRevision);
		ArticleTitle = CurrentRevision.Title;
		string Destination = From is int A && To is int B ? CompareUrl(A, B, Full, Source) : ArticleUrlHelper.BuildRelativePath(CurrentRevision, "history");
		if (!Full && From.HasValue && To.HasValue && PassageNumber > 1)
			Destination += $"&passagenumber={PassageNumber}";
		if (CurrentRevision.IsCurrent && !CurrentRevision.UrlSlug.Equals(LookupUrlSlug, StringComparison.Ordinal))
			return Redirect(Destination);
		if (ArticleUrlHelper.RequiresCanonicalRedirect(RequestedUrlSlug, CurrentRevision.Type))
			return RedirectPermanent(Destination);

		if (!ModelState.IsValid || From.HasValue != To.HasValue) return BadRequest();
		if (From.HasValue)
		{
			ArticleRevision? Later = ArticleRevisions.FirstOrDefault(r => r.Id == To);
			ArticleRevision? Earlier = ArticleRevisions.SkipWhile(r => r.Id != To).Skip(1).FirstOrDefault(r => r.Id == From);
			if (Earlier is null || Later is null) return NotFound();
			Comparison = RevisionDiff.Compare(Earlier, Later, Source);
			if (!Full && (PassageNumber < 1 || PassageNumber > Math.Max(1, Comparison.Passages.Count)))
				return BadRequest();
		}
		else Full = false;

		List<Guid> UserIds = ArticleRevisions.Select(r => r.CreatedByUserId).Distinct().ToList();
		UserByIdsSpec UserSpec = new(UserIds);
		List<User> Users = await Context.Users.WithSpecification(UserSpec).ToListAsync(CancellationToken);

		UserNames = Users
			.Where(u => u.UserName is not null)
			.ToDictionary(u => u.Id, u => u.UserName!);

		UserProfilePics = Users.ToDictionary(u => u.Id, u => u.ProfilePicGuid);

		Response.Headers.Vary = "Datastar-Request";
		return !Full && Request.Headers["Datastar-Request"] == "true" ? Partial("_RevisionTimeline", this) : Page();
    }

    /// <summary>
    /// Converts a DateTimeOffset to the 15-21 digit revision format.
    /// </summary>
    /// <param name="date">The DateTimeOffset to format.</param>
    /// <returns>A string representing the formatted revision timestamp.</returns>
    public static string FormatRevisionTimestamp(DateTimeOffset date)
    {
		string Timestamp = date.ToString("yyyyMMddHHmmssfffffff", CultureInfo.InvariantCulture);
		// Seconds are part of every revision permalink even when the fractional part is empty.
		return Timestamp[..14] + Timestamp[14..].TrimEnd('0');
    }
}
