using System.Security.Claims;
using Markdig;
using Markdig.Syntax;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Loads the data behind the profile pages. All article and talk queries go through the context's site and culture
/// query filters, so totals describe the user's work on the site being viewed. Contribution figures leave out user
/// pages (<see cref="ArticleType.User"/>): every account gets one created automatically, and editing a user page is not
/// encyclopedia work, so a new member starts from zero.
/// </summary>
/// <param name="Context">The database context for the current request.</param>
/// <param name="UserManager">Resolves users and the signed-in viewer.</param>
/// <param name="PipelineFactory">Supplies the article Markdown pipeline used to read the profile article's short description.</param>
/// <param name="Permissions">Decides whether the viewer may see activity in VIP-only discussion topics.</param>
public sealed class ProfileService(WikiWikiWorldDbContext Context, UserManager<User> UserManager, IMarkdownPipelineFactory PipelineFactory,
	PermissionService Permissions)
{
	/// <summary>
	/// The number of entries in the overview's activity feed.
	/// </summary>
	private const int RecentActivityCount = 3;

	/// <summary>
	/// Loads the shared header for a profile, including the viewer's relationship to it.
	/// </summary>
	/// <param name="UserName">The requested user name; matching is case-insensitive.</param>
	/// <param name="Viewer">The principal making the request.</param>
	/// <param name="SiteId">The current site, used for the avatar path.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The header, or <see langword="null"/> when no active user has that name.</returns>
	public async Task<ProfileHeader?> GetHeaderAsync(string UserName, ClaimsPrincipal Viewer, int SiteId, CancellationToken CancellationToken)
	{
		ArgumentNullException.ThrowIfNull(Viewer);
		if (string.IsNullOrWhiteSpace(UserName))
		{
			return null;
		}

		User? TargetUser = await UserManager.FindByNameAsync(UserName);
		if (TargetUser is null)
		{
			return null;
		}

		bool IsViewerAuthenticated = Viewer.Identity?.IsAuthenticated ?? false;
		bool IsOwner = IsViewerAuthenticated
			&& Guid.TryParse(UserManager.GetUserId(Viewer), out Guid ViewerId)
			&& ViewerId == TargetUser.Id;
		string StoredUserName = TargetUser.UserName ?? UserName;
		string ProfileArticleSlug = $"@{StoredUserName}";

		ProfileStats Stats = await GetStatsAsync(TargetUser.Id, CancellationToken);

		// Accounts registered before the join date was recorded hold the default value; their first revision is the
		// best available stand-in.
		DateTimeOffset? DateJoined = TargetUser.DateCreated > DateTimeOffset.UnixEpoch
			? TargetUser.DateCreated
			: await Context.ArticleRevisions
				.Where(r => r.CreatedByUserId == TargetUser.Id)
				.OrderBy(r => r.DateCreated)
				.ThenBy(r => r.Id)
				.Select(r => (DateTimeOffset?)r.DateCreated)
				.FirstOrDefaultAsync(CancellationToken);
		string? ProfileArticleText = await Context.EditionArticles
			.Where(r => r.UrlSlug == ProfileArticleSlug && r.IsCurrent)
			.OrderByDescending(r => r.Id)
			.Select(r => r.Text)
			.FirstOrDefaultAsync(CancellationToken);
		bool IsProfileArticleWritten = ProfileArticleText is not null
			&& !string.Equals(ProfileArticleText.Trim(), ArticleRevisionService.GetDefaultUserArticleText(StoredUserName), StringComparison.Ordinal);
		return new ProfileHeader
		{
			UserId = TargetUser.Id,
			UserName = StoredUserName,
			AvatarPath = TargetUser.ProfilePicGuid.HasValue
				? $"/sitefiles/{SiteId.ToString(CultureInfo.InvariantCulture)}/profilepics/{TargetUser.ProfilePicGuid.Value}.png"
				: null,
			DateJoined = DateJoined,
			IsOwner = IsOwner,
			IsViewerAuthenticated = IsViewerAuthenticated,
			ViewerMayViewRestrictedTalk = await Permissions.HasPermissionAsync(Viewer, Permission.ViewRestrictedTalk, CancellationToken),
			HasProfileArticle = ProfileArticleText is not null,
			IsProfileArticleWritten = IsProfileArticleWritten,
			Summary = IsProfileArticleWritten && ProfileArticleText is not null ? ReadSummary(ProfileArticleText) : null,
			Stats = Stats,
			HasPublicBookmarkLists = await Context.BookmarkLists.AnyAsync(l => l.CreatedByUserId == TargetUser.Id && l.IsPublic, CancellationToken)
		};
	}

	/// <summary>
	/// Loads the latest public activity and the profile article, excluding the automatic registration placeholder.
	/// </summary>
	/// <param name="Header">The header already loaded for this request.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The overview data.</returns>
	public async Task<ProfileOverview> GetOverviewAsync(ProfileHeader Header, CancellationToken CancellationToken)
	{
		ArgumentNullException.ThrowIfNull(Header);

		IReadOnlyList<ProfileActivityItem> RecentActivity = await GetRecentActivityAsync(Header.UserId, Header.ViewerMayViewRestrictedTalk, CancellationToken);

		string ProfileArticleSlug = $"@{Header.UserName}";
		ArticleRevision? ProfileArticle = Header.IsProfileArticleWritten
			? await Context.EditionArticles
				.AsNoTracking()
				.Where(r => r.UrlSlug == ProfileArticleSlug && r.IsCurrent)
				.OrderByDescending(r => r.Id)
				.FirstOrDefaultAsync(CancellationToken)
			: null;

		return new ProfileOverview
		{
			RecentActivity = RecentActivity,
			ProfileArticle = ProfileArticle
		};
	}

	/// <summary>
	/// Loads one page of the user's revisions, newest first, marking which ones created their article.
	/// </summary>
	/// <param name="UserId">The profile owner.</param>
	/// <param name="PageNumber">The one-based page number; values below 1 are treated as 1.</param>
	/// <param name="PageSize">The number of revisions per page.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The requested page, linking each entry to its revision snapshot, and whether another page follows.</returns>
	public async Task<ProfileContributionPage> GetContributionsAsync(Guid UserId, int PageNumber, int PageSize, CancellationToken CancellationToken)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PageSize);
		PageNumber = Math.Max(1, PageNumber);

		IReadOnlyList<ProfileActivityItem> Items = await GetRevisionItemsAsync(UserId, (PageNumber - 1) * PageSize, PageSize + 1, LinkToRevision: true, CancellationToken);
		return new ProfileContributionPage([.. Items.Take(PageSize)], PageNumber, Items.Count > PageSize);
	}

	/// <summary>
	/// Loads a slice of the user's revisions, newest first, marking which ones created their article.
	/// </summary>
	/// <param name="UserId">The profile owner.</param>
	/// <param name="Skip">The number of newer revisions to skip.</param>
	/// <param name="Take">The maximum number of revisions to return.</param>
	/// <param name="LinkToRevision"><see langword="true"/> to link each entry to its revision snapshot; <see langword="false"/> to link the live article.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The revisions as activity entries.</returns>
	private async Task<IReadOnlyList<ProfileActivityItem>> GetRevisionItemsAsync(Guid UserId, int Skip, int Take, bool LinkToRevision, CancellationToken CancellationToken)
	{
		var Rows = await GetContributionRevisions(UserId)
			.OrderByDescending(r => r.DateCreated)
			.ThenByDescending(r => r.Id)
			.Skip(Skip)
			.Take(Take)
			.Select(r => new { r.CanonicalArticleId, r.Title, r.UrlSlug, r.Type, r.RevisionReason, r.DateCreated })
			.ToListAsync(CancellationToken);

		List<Guid> ArticleIds = [.. Rows.Select(r => r.CanonicalArticleId).Distinct()];
		Dictionary<Guid, DateTimeOffset> FirstRevisionDates = await GetFirstRevisionDatesQuery(Context.ArticleRevisions.Where(r => ArticleIds.Contains(r.CanonicalArticleId)))
			.ToDictionaryAsync(f => f.CanonicalArticleId, f => f.FirstDate, CancellationToken);

		return [.. Rows.Select(r => new ProfileActivityItem(
			FirstRevisionDates.TryGetValue(r.CanonicalArticleId, out DateTimeOffset FirstDate) && FirstDate == r.DateCreated
				? ProfileActivityKind.Created
				: ProfileActivityKind.Edited,
			r.Title,
			LinkToRevision
				? ArticleUrlHelper.BuildRelativePath(r.UrlSlug, r.Type, $"revision/{r.DateCreated.UtcDateTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}")
				: ArticleUrlHelper.BuildArticlePath(r.UrlSlug, r.Type),
			string.IsNullOrWhiteSpace(r.RevisionReason) ? null : r.RevisionReason,
			r.Type,
			r.DateCreated))];
	}

	/// <summary>
	/// Counts the user's revisions, edited articles and started articles.
	/// </summary>
	/// <param name="UserId">The profile owner.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The contribution totals.</returns>
	private async Task<ProfileStats> GetStatsAsync(Guid UserId, CancellationToken CancellationToken)
	{
		IQueryable<ArticleRevision> UserRevisions = GetContributionRevisions(UserId);

		int EditCount = await UserRevisions.CountAsync(CancellationToken);
		int ArticlesEditedCount = await UserRevisions.Select(r => r.CanonicalArticleId).Distinct().CountAsync(CancellationToken);

		// An article was started by the user when one of their revisions carries its earliest timestamp.
		IQueryable<Guid> EditedArticleIds = UserRevisions.Select(r => r.CanonicalArticleId);
		int ArticlesStartedCount = await UserRevisions
			.Join(GetFirstRevisionDatesQuery(Context.ArticleRevisions.Where(r => EditedArticleIds.Contains(r.CanonicalArticleId))),
				r => new { r.CanonicalArticleId, r.DateCreated },
				f => new { f.CanonicalArticleId, DateCreated = f.FirstDate },
				(r, f) => r.CanonicalArticleId)
			.Distinct()
			.CountAsync(CancellationToken);

		return new ProfileStats
		{
			EditCount = EditCount,
			ArticlesEditedCount = ArticlesEditedCount,
			ArticlesStartedCount = ArticlesStartedCount
		};
	}

	/// <summary>
	/// Builds the query for the user's revisions that count as contributions: everything except user pages.
	/// </summary>
	/// <param name="UserId">The profile owner.</param>
	/// <returns>A composable query of the user's contribution revisions.</returns>
	private IQueryable<ArticleRevision> GetContributionRevisions(Guid UserId)
		=> GetContributionRevisions(Context).Where(r => r.CreatedByUserId == UserId);

	/// <summary>Excludes user pages from both profile histories and admin contribution counts.</summary>
	/// <param name="Context">The request context supplying site and culture filters.</param>
	/// <returns>Visible revisions eligible for credit, across all authors.</returns>
	internal static IQueryable<ArticleRevision> GetContributionRevisions(WikiWikiWorldDbContext Context)
		=> Context.ArticleRevisions.Where(r => r.Type != ArticleType.User);

	/// <summary>
	/// Groups revisions by article and finds each article's earliest surviving timestamp, the time its first revision
	/// was saved. Timestamps, not identifiers, decide which revision came first, because identifiers are not guaranteed
	/// to follow time for imported or backfilled revisions. The grouping is uncorrelated, so SQLite evaluates it once:
	/// ArticleRevisions has no index on CanonicalArticleId, and a per-row lookup would rescan the table for every row.
	/// </summary>
	/// <param name="Revisions">The revisions to group, already narrowed to the articles of interest.</param>
	/// <returns>A composable query of article identifiers with their first revision time.</returns>
	private static IQueryable<ArticleFirstRevision> GetFirstRevisionDatesQuery(IQueryable<ArticleRevision> Revisions)
		=> Revisions
			.GroupBy(r => r.CanonicalArticleId)
			.Select(g => new ArticleFirstRevision { CanonicalArticleId = g.Key, FirstDate = g.Min(r => r.DateCreated) });

	/// <summary>
	/// An article identifier paired with the time its first surviving revision was saved.
	/// </summary>
	private sealed class ArticleFirstRevision
	{
		/// <summary>
		/// Gets the canonical article identifier.
		/// </summary>
		public Guid CanonicalArticleId { get; init; }

		/// <summary>
		/// Gets the timestamp of the article's earliest surviving revision.
		/// </summary>
		public DateTimeOffset FirstDate { get; init; }
	}

	/// <summary>
	/// Merges the newest revisions and talk posts into one feed.
	/// </summary>
	/// <param name="UserId">The profile owner.</param>
	/// <param name="IncludeRestricted">Whether posts in VIP-only topics may be listed, because the viewer can see them.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>Up to <see cref="RecentActivityCount"/> entries, newest first.</returns>
	private async Task<IReadOnlyList<ProfileActivityItem>> GetRecentActivityAsync(Guid UserId, bool IncludeRestricted, CancellationToken CancellationToken)
	{
		IReadOnlyList<ProfileActivityItem> Edits = await GetRevisionItemsAsync(UserId, 0, RecentActivityCount, LinkToRevision: false, CancellationToken);

		var Posts = await Context.ArticleTalkSubjectPosts
			.Where(p => p.CreatedByUserId == UserId)
			.Join(Context.ArticleTalkSubjects.Where(s => IncludeRestricted || s.DateRestricted == null), p => p.ArticleTalkSubjectId, s => s.Id, (p, s) => new { p.Id, p.DateCreated, s.Subject, SubjectSlug = s.UrlSlug, s.CanonicalArticleId })
			.Join(Context.ArticleRevisions.Where(r => r.IsCurrent), x => x.CanonicalArticleId, r => r.CanonicalArticleId,
				(x, r) => new { x.Id, x.DateCreated, x.Subject, x.SubjectSlug, r.Title, r.UrlSlug, r.Type })
			.OrderByDescending(x => x.DateCreated)
			.ThenByDescending(x => x.Id)
			.Take(RecentActivityCount)
			.ToListAsync(CancellationToken);

		IEnumerable<ProfileActivityItem> PostItems = Posts.Select(p => new ProfileActivityItem(
			ProfileActivityKind.Discussed,
			p.Title,
			ArticleUrlHelper.BuildRelativePath(p.UrlSlug, p.Type, $"talk/{p.SubjectSlug}"),
			p.Subject,
			p.Type,
			p.DateCreated));

		return [.. Edits.Concat(PostItems).OrderByDescending(i => i.Date).Take(RecentActivityCount)];
	}

	/// <summary>
	/// Reads the optional one-line bio using the same Markdown syntax as the contributor's article.
	/// </summary>
	/// <param name="Text">The authored profile Markdown.</param>
	/// <returns>The first short description, or null when absent or blank.</returns>
	private string? ReadSummary(string Text)
	{
		MarkdownDocument Document = Markdown.Parse(Text, PipelineFactory.GetPipeline());
		string? Summary = Document.Descendants<ShortDescriptionBlock>().FirstOrDefault()?.Content;
		return string.IsNullOrWhiteSpace(Summary) ? null : Summary.Trim();
	}
}
