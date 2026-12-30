using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Services;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Page model for viewing an article or revision.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="UserManager">The user manager.</param>
/// <param name="ArticleRenderer">The article renderer.</param>
/// <param name="ArticleRevisionService">The article revision service.</param>
/// <param name="BookmarkService">The bookmark service.</param>
/// <param name="PublicationHeadBuilder">Builds catalogue metadata for current publication articles.</param>
/// <param name="MarkdownPipelineFactory">The article pipeline, for reading a category's label from its members.</param>
public sealed class ViewModel(
    WikiWikiWorldDbContext Context,
    SiteResolverService SiteResolverService,
    UserManager<User> UserManager,
    IArticleRenderer ArticleRenderer,
    ArticleRevisionService ArticleRevisionService,
    BookmarkService BookmarkService,
    PublicationHeadBuilder PublicationHeadBuilder,
    IMarkdownPipelineFactory MarkdownPipelineFactory) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Gets whether this is a category's automatic page: nobody has written <c>/category:&lt;slug&gt;</c>, but articles
	/// belong to the category, so the page lists them (<see cref="CategoryMembersExtension.BuildAutomaticPage"/>). It has
	/// no history, authors, discussion or bookmarks, offers a link to write the page instead of Edit, and is not indexed.
	/// </summary>
	public bool IsAutomaticCategoryPage { get; private set; }

	/// <summary>
	/// Builds the automatic page for a missing <c>category:</c> slug whose category has members on this site and language.
	/// </summary>
	/// <param name="LookupUrlSlug">The requested slug, already normalized for lookup.</param>
	/// <param name="CancellationToken">Request cancellation.</param>
	/// <returns>A task whose result is the unsaved page titled with the category's label, or <see langword="null"/> when
	/// the slug is not a category's or nothing belongs to the category, which stays a 404.</returns>
	private async Task<ArticleRevision?> BuildAutomaticCategoryPageAsync(string LookupUrlSlug, CancellationToken CancellationToken)
	{
		if (!LookupUrlSlug.StartsWith(CategoryMembersExtension.SlugPrefix, StringComparison.OrdinalIgnoreCase)) return null;
		string CategorySlug = CategoryMembersExtension.CategorySlugOf(LookupUrlSlug);
		if (CategorySlug.Length == 0
			|| await CategoryMembersExtension.CountMembersAsync(Context, CategorySlug, SiteId, Culture, CancellationToken) == 0) return null;
		string Label = await CategoryMembersExtension.FindLabelAsync(Context, MarkdownPipelineFactory.GetPipeline(), CategorySlug,
			SiteId, Culture, CancellationToken);
		return CategoryMembersExtension.BuildAutomaticPage(LookupUrlSlug, Label, SiteId, Culture);
	}

	/// <summary>Gets the hero's image description, or an empty value for decorative artwork.</summary>
	public string HeaderImageAltText { get; private set; } = string.Empty;

	/// <summary>Gets the metadata for a current publication or issue article.</summary>
	public PublicationHead? Head { get; private set; }

	/// <summary>Gets the jump destination and count for a publication with a single issue grid.</summary>
	public (string Anchor, int Count)? IssueGrid { get; private set; }

	/// <summary>Gets the HTML-safe JSON-LD of an indexable category page, or <see langword="null"/> for any other page.</summary>
	public string? CategoryJsonLd { get; private set; }

	/// <summary>Gets the reciprocal language links for a current Magazedia article.</summary>
	public IReadOnlyList<PublicationAlternate> LanguageAlternates { get; private set; } = [];

	/// <summary>Gets the exact revision path for both RIS links on an eligible Magazedia article.</summary>
	public string? CitationRevisionPath { get; private set; }

	/// <summary>Whether the article identifies an original issue in addition to the wiki entry.</summary>
	public bool CanCiteIssue => CitationFacts?.IsIssue == true;

    /// <summary>
    /// Gets or sets the URL slug of the article.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string UrlSlug { get; set; } = string.Empty;

    /// <summary>
    /// Gets the raw URL slug that was requested.
    /// </summary>
    public string RequestedUrlSlug { get; private set; } = string.Empty;

    /// <summary>
    /// Gets or sets the specific revision timestamp to view (optional).
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string? Revision { get; set; }

	/// <summary>Gets or sets the requested page of category members; rendering clamps invalid ranges.</summary>
	[BindProperty(SupportsGet = true)]
	public int CategoryPage { get; set; } = 1;

	/// <summary>
	/// Gets the absolute canonical URL for indexable non-article pages (such as categories and info pages)
	/// that do not emit a share preview card, or <see langword="null"/> otherwise.
	/// </summary>
	public string? CanonicalUrl { get; private set; }

    /// <summary>
    /// Gets or sets the revision currently being displayed (could be current or history).
    /// </summary>
    public ArticleRevision? DisplayedRevision { get; set; }

    /// <summary>
    /// Gets the current (latest) revision of the article.
    /// </summary>
    public ArticleRevision? CurrentRevision { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the displayed revision is the current one.
    /// </summary>
    public bool IsViewingCurrentRevision { get; private set; } = false;

    /// <summary>
    /// Gets or sets the rendered HTML content of the article.
    /// </summary>
    public string ArticleRevisionHtml { get; set; } = string.Empty;

    /// <summary>
    /// Gets the rendered HTML for the article's display title (including any resolved SVG logos).
    /// </summary>
    public string DisplayTitleHtml { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the header's fit-to-width custom properties from <see cref="DisplayTitleHelper.BuildFitStyle"/>,
    /// or <see langword="null"/> when the title has no text words.
    /// </summary>
    public string? DisplayTitleFitStyle { get; private set; }

    /// <summary>
    /// Gets the displayed revision's canonical title for the browser title and image alternative text,
    /// preserving punctuation independently of the optional formatted display heading.
    /// </summary>
    public string PlainTextTitle { get; private set; } = string.Empty;

	/// <summary>Gets the revision title with its optional editorial phrase for the HTML head.</summary>
	public string BrowserTitle { get; private set; } = string.Empty;

    /// <summary>
    /// Gets whether a specific revision was loaded and is no longer the current one.
    /// </summary>
    public bool IsPriorRevision { get; private set; }

	/// <summary>Gets the lock on the current article, or <see langword="null"/> when anyone signed in may edit it.</summary>
	public ArticleLock? Lock { get; private set; }

	/// <summary>Gets the read-only source URL when viewing a previous revision.</summary>
	public string? RevisionSourcePath => IsPriorRevision && DisplayedRevision is { } Previous && Revision is { } Timestamp
		? $"{ArticleUrlHelper.BuildRevisionPath(Previous, Timestamp)}/source"
		: null;

    /// <summary>
    /// Gets or sets a value indicating whether the title has changed compared to the current revision.
    /// </summary>
    public bool HasTitleChanged { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the URL slug has changed.
    /// </summary>
    public bool HasUrlSlugChanged { get; set; }

    /// <summary>
    /// Gets the canonical article path for the displayed revision.
    /// </summary>
    public string DisplayedArticlePath => DisplayedRevision is null ? string.Empty : ArticleUrlHelper.BuildArticlePath(DisplayedRevision);

    /// <summary>
    /// Gets the canonical article path for the current revision.
    /// </summary>
    public string CurrentArticlePath => CurrentRevision is null ? string.Empty : ArticleUrlHelper.BuildArticlePath(CurrentRevision);

    /// <summary>
    /// Gets the canonical slug for the displayed revision.
    /// </summary>
    public string DisplayedCanonicalUrlSlug => DisplayedRevision is null ? string.Empty : ArticleUrlHelper.BuildCanonicalSlug(DisplayedRevision.UrlSlug, DisplayedRevision.Type);

    /// <summary>
    /// Gets the canonical slug for the current revision.
    /// </summary>
    public string CurrentCanonicalUrlSlug => CurrentRevision is null ? string.Empty : ArticleUrlHelper.BuildCanonicalSlug(CurrentRevision.UrlSlug, CurrentRevision.Type);

    /// <summary>
    /// TempData key storing the source title of a completed redirect.
    /// </summary>
    public const string RedirectedFromTitleTempDataKey = "RedirectedFromTitle";

    /// <summary>
    /// TempData key storing the resolved destination slug so the banner renders only on the target page.
    /// </summary>
    public const string RedirectedToSlugTempDataKey = "RedirectedToSlug";

    /// <summary>
    /// Gets the title of the redirect page that forwarded the visitor here, if any.
    /// </summary>
    public string? RedirectedFromTitle { get; private set; }

    /// <summary>
    /// Gets the save warnings from the save that led here; empty unless this viewer just saved this article.
    /// </summary>
    public IReadOnlyList<string> SaveWarnings { get; private set; } = [];

    /// <summary>
    /// Gets or sets the list of recent authors.
    /// </summary>
    public IReadOnlyList<ArticleAuthor> RecentAuthors { get; set; } = [];

    /// <summary>
    /// Gets or sets the categories associated with the article.
    /// </summary>
    public IReadOnlyList<Category> Categories { get; set; } = [];

    /// <summary>Gets the same revision details used in the history list for the initially displayed file.</summary>
    public FileRevisionHistoryItem? FilePreview { get; private set; }

    /// <summary>
    /// Gets the list of all file revision history items for this file article.
    /// </summary>
    public IReadOnlyList<FileRevisionHistoryItem> FileRevisionHistory { get; private set; } = [];

    /// <summary>
    /// Gets the display text of the source citation for this file, if provided.
    /// </summary>
    public string? FileSourceText { get; private set; }

    /// <summary>
    /// Gets the optional URL of the source citation for this file.
    /// </summary>
    public string? FileSourceUrl { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the FileSourceUrl is an approved domain.
    /// </summary>
    public bool IsFileSourceApprovedDomain { get; private set; }

    /// <summary>
    /// Gets the eyebrow display label extracted from the markdown, if present.
    /// </summary>
    public string? EyebrowLabel { get; private set; }

    /// <summary>
    /// Gets the eyebrow type extracted from the markdown, or <see langword="null"/> when the article has no valid eyebrow.
    /// </summary>
    public EyebrowType? Eyebrow { get; private set; }

    /// <summary>
    /// Gets the subtitle text extracted from the markdown, if present.
    /// </summary>
    public string? SubtitleText { get; private set; }

    /// <summary>
    /// Gets the bookmark control state for the displayed article: the signed-in user's lists and which contain it.
    /// </summary>
    public BookmarkControlModel BookmarkControl { get; private set; } = new(string.Empty, IsSignedIn: false, []);

	/// <summary>Gets the current number of active discussion threads, including when viewing an older revision.</summary>
	public int ThreadCount { get; private set; }

	/// <summary>Gets the discussion list URL using the current article slug when available.</summary>
	public string TalkPath => (CurrentRevision ?? DisplayedRevision) is { } Article
		? ArticleUrlHelper.BuildRelativePath(Article, "talk") : string.Empty;

	/// <summary>Gets the discussion action label: an invitation ("Discuss") when there are no threads yet, otherwise the thread count.</summary>
	public string TalkLabel => ThreadCount == 0
		? SharedResource.Text("Discuss")
		: SharedResource.Plural("Talk.Threads", ThreadCount);

    /// <summary>
    /// Gets a value indicating whether to render the publication-upload call-to-action aside.
    /// True when the displayed revision is a standard Article whose eyebrow marks a single publication issue
    /// (magazine, zine, journal or newsletter) and that does not already embed a {{DownloadsBox ...}} extension.
    /// </summary>
    public bool ShowPublicationUploadAside =>
        DisplayedRevision is { Type: ArticleType.Article } R
        && Eyebrow is { } Type && EyebrowExtension.IsPublicationIssue(Type)
        && !R.Text.Contains("{{DownloadsBox ", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Loads the requested revision and resolves its current article by identity even after a rename.
    /// Direct requests for a user article without a revision go to its public profile.
    /// Uses the saved title for metadata and the optional display title for the formatted heading.
    /// Builds the head for a current Magazedia publication or issue.
    /// </summary>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>The page or result.</returns>
	public Task<IActionResult> OnGetAsync(CancellationToken CancellationToken) =>
		LoadAsync(ForCitation: false, CancellationToken);

	/// <summary>Resolves the article and metadata, redirects out-of-range category pages and keeps historical HTML out of search engines.</summary>
	/// <param name="ForCitation">Require an exact match for pinned exports and build metadata even for an old revision.</param>
	/// <param name="CancellationToken">Cancels the lookup and rendering.</param>
	/// <returns>The resolved page, a redirect or an error if the requested article is unavailable.</returns>
	private async Task<IActionResult> LoadAsync(bool ForCitation, CancellationToken CancellationToken)
	{
        if (SiteId < 1 || string.IsNullOrWhiteSpace(Culture) || string.IsNullOrWhiteSpace(UrlSlug))
        {
            return BadRequest("Invalid parameters.");
        }

        RequestedUrlSlug = UrlSlug;
        string LookupUrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
        UrlSlug = LookupUrlSlug;

		if (ArticleRevisionService.IsUserPageSlug(UrlSlug) && !UrlSlug.Contains('/') && string.IsNullOrWhiteSpace(Revision))
			return LocalRedirectPermanent($"/@{Uri.EscapeDataString(UrlSlug[1..])}");

        ArticleRevision? SpecificRevision = null;

		if (!string.IsNullOrWhiteSpace(Revision) && RevisionDateParser.TryParseRevisionRange(Revision, out DateTimeOffset RevisionFrom, out DateTimeOffset RevisionUntil))
		{
			ArticleRevisionBySlugAndDateSpec SpecificSpec = new(UrlSlug, RevisionFrom, RevisionUntil);
			SpecificRevision = await Context.EditionArticles.WithSpecification(SpecificSpec).FirstOrDefaultAsync(CancellationToken);
		}
		// A stale citation link must never silently cite a newer article or another edit in the same second.
		if (ForCitation && Revision is not null && (SpecificRevision is null
			|| !string.Equals(Revision, ArticleHistoryModel.FormatRevisionTimestamp(SpecificRevision.DateCreated), StringComparison.Ordinal)))
			return NotFound();

		if (SpecificRevision is null)
		{
			ArticleRevisionsBySlugSpec CurrentSpec = new(UrlSlug, IsCurrent: true);
			CurrentRevision = await Context.EditionArticles
				.WithSpecification(CurrentSpec)
				.FirstOrDefaultAsync(CancellationToken);
		}
		else
		{
			CurrentRevision = SpecificRevision.IsCurrent ? SpecificRevision : await Context.ArticleRevisions
				.AsNoTracking()
				.FirstOrDefaultAsync(r => r.CanonicalArticleId == SpecificRevision.CanonicalArticleId && r.IsCurrent, CancellationToken);
		}
		IsPriorRevision = SpecificRevision is { IsCurrent: false };
		IsViewingCurrentRevision = !IsPriorRevision;

        DisplayedRevision = SpecificRevision ?? CurrentRevision;

        if (DisplayedRevision is not null && ArticleUrlHelper.RequiresCanonicalRedirect(RequestedUrlSlug, DisplayedRevision.Type))
        {
            string CanonicalPath = !string.IsNullOrWhiteSpace(Revision)
                ? ArticleUrlHelper.BuildRevisionPath(DisplayedRevision, Revision)
                : ArticleUrlHelper.BuildArticlePath(DisplayedRevision);

            return RedirectPermanent(CanonicalPath);
        }

        if (DisplayedRevision is not null
            && DisplayedRevision.Type == ArticleType.Category
            && string.IsNullOrWhiteSpace(Revision)
            && Request.Query.ContainsKey("CategoryPage")
            && CategoryPage <= 1)
        {
            return RedirectPermanent(ArticleUrlHelper.BuildArticlePath(DisplayedRevision));
        }

		if (DisplayedRevision is null)
		{
			// The old slug can be reused, so a rename redirect must remain temporary.
			if (string.IsNullOrWhiteSpace(Revision) && await FindRenamedArticleAsync(UrlSlug, CancellationToken) is { } RenamedArticle)
				return Redirect(ArticleUrlHelper.BuildArticlePath(RenamedArticle));

			if (!string.IsNullOrWhiteSpace(Revision) || await BuildAutomaticCategoryPageAsync(UrlSlug, CancellationToken) is not { } AutomaticPage)
				return NotFound();

			DisplayedRevision = AutomaticPage;
			IsAutomaticCategoryPage = true;
			IsViewingCurrentRevision = true;
		}

        if (string.IsNullOrWhiteSpace(Revision)
            && DisplayedRevision.Type == ArticleType.Redirect
            && RedirectExtension.TryExtractTarget(DisplayedRevision.Text, out string RedirectTargetSlug, out string? RedirectFragment)
            && !RedirectTargetSlug.Equals(DisplayedRevision.UrlSlug, StringComparison.OrdinalIgnoreCase))
        {
            ArticleRevisionsBySlugSpec TargetSpec = new(RedirectTargetSlug, IsCurrent: true);
            ArticleRevision? TargetRevision = await Context.EditionArticles
                .AsNoTracking()
                .WithSpecification(TargetSpec)
                .FirstOrDefaultAsync(CancellationToken);

            if (TargetRevision is not null && TargetRevision.Type != ArticleType.Redirect)
            {
                if (TempData is not null)
                {
                    TempData[RedirectedFromTitleTempDataKey] = DisplayedRevision.Title;
                    TempData[RedirectedToSlugTempDataKey] = TargetRevision.UrlSlug;
                }

                string TargetPath = ArticleUrlHelper.BuildArticlePath(TargetRevision);
                if (!string.IsNullOrEmpty(RedirectFragment))
                {
                    TargetPath = $"{TargetPath}#{RedirectFragment}";
                }

                return Redirect(TargetPath);
            }
        }

        ConsumeRedirectNotice(DisplayedRevision);
		SaveWarnings = ArticleSaveWarnings.Consume(TempData, string.IsNullOrWhiteSpace(Revision) ? DisplayedRevision.UrlSlug : null);

        // Fetch recent authors (username and profile pic GUID) for this article.
        DateTimeOffset? MaxRevisionDate = IsViewingCurrentRevision ? null : DisplayedRevision.DateCreated;
        if (!IsAutomaticCategoryPage)
        {
            RecentAuthors = await ArticleRevisionService.GetRecentAuthorsAsync(DisplayedRevision.CanonicalArticleId, MaxRevisionDate, CancellationToken);
            ThreadCount = await ArticleRevisionService.GetThreadCountAsync(DisplayedRevision.CanonicalArticleId, CancellationToken);
            Lock = await WikiWikiWorld.Web.Infrastructure.ArticleLockRules.FindAsync(Context, DisplayedRevision.CanonicalArticleId, CancellationToken);
        }

        if (IsAutomaticCategoryPage)
        {
            // A bare generated list, often of one member: search engines index a category once someone writes its page.
            AllowSearchEngineIndexingOfPage = false;
        }
        else if (IsPriorRevision)
        {
            HasTitleChanged = DisplayedRevision?.Title != CurrentRevision?.Title;
            HasUrlSlugChanged = DisplayedRevision?.UrlSlug != CurrentRevision?.UrlSlug;
            AllowSearchEngineIndexingOfPage = false;
        }
        else
        {
            AllowSearchEngineIndexingOfPage = DisplayedRevision?.Type is not (ArticleType.Redirect or ArticleType.File)
				&& !(DisplayedRevision is not null && MaintenanceCategories.Contains(DisplayedRevision.Type, DisplayedRevision.UrlSlug))
				&& string.IsNullOrWhiteSpace(Revision);
        }

        ArticleRevision RevisionToRender = DisplayedRevision ?? throw new InvalidOperationException("Displayed revision was not loaded.");
        PlainTextTitle = RevisionToRender.Title;
        DisplayTitleHtml = await DisplayTitleHelper.RenderHtmlAsync(
            RevisionToRender.DisplayTitle,
            RevisionToRender.Title,
            Context,
            SiteId,
            Culture,
            CancellationToken);
        DisplayTitleFitStyle = DisplayTitleHelper.BuildFitStyle(RevisionToRender.DisplayTitle, RevisionToRender.Title);

        string EditUrl = IsPriorRevision ? string.Empty : ArticleUrlHelper.BuildRelativePath(RevisionToRender, "edit");
		RenderedArticle RenderedArticle = await ArticleRenderer.RenderAsync(RevisionToRender, SiteId, Culture, EditUrl, CancellationToken, CategoryPage);
		if (RevisionToRender.Type == ArticleType.Category && string.IsNullOrWhiteSpace(Revision)
			&& CategoryPage > RenderedArticle.CategoryPageCount)
		{
			// The member list already clamps to the last page. Its URL can change as the category grows.
			string Path = ArticleUrlHelper.BuildArticlePath(RevisionToRender);
			return Redirect(RenderedArticle.CategoryPageCount == 1
				? Path
				: $"{Path}?categorypage={RenderedArticle.CategoryPageCount.ToString(CultureInfo.InvariantCulture)}");
		}

		BrowserTitle = string.IsNullOrEmpty(RenderedArticle.TitleSuffix)
			? PlainTextTitle
			: $"{PlainTextTitle} • {RenderedArticle.TitleSuffix}";
		IssueGrid = RenderedArticle.IssueGrid;
        ArticleRevisionHtml = RenderedArticle.Html;
        Categories = RenderedArticle.Categories;
        HeaderImage = RenderedArticle.HeaderImage;
        HeaderImageSrcSet = RenderedArticle.HeaderImageSrcSet;
        HeaderImageFocus = RenderedArticle.HeaderImageFocus;
        HeaderImageAltText = RenderedArticle.HeaderImageAltText ?? string.Empty;
        MetaDescription = RenderedArticle.MetaDescription ?? string.Empty;
		if ((AllowSearchEngineIndexingOfPage || ForCitation) && RevisionToRender.Type == ArticleType.Article
			&& SiteResolverService.GetSite(SiteId) is { } Site)
		{
			if (RenderedArticle.Publication is { } Publication)
			{
				Head = await PublicationHeadBuilder.BuildAsync(RevisionToRender, RenderedArticle, Publication, Site, Request, CancellationToken);
				MetaDescription = Head.Description ?? string.Empty;
				if (SiteId == MagazediaIdentity.SiteId)
				{
					CitationRevisionPath = ArticleUrlHelper.BuildRevisionPath(RevisionToRender,
						ArticleHistoryModel.FormatRevisionTimestamp(RevisionToRender.DateCreated));
					CitationFacts = Publication;
				}
				string ShareTitle = Head.Title;
				string ShareDescription = Head.Description ?? SharePreview.SiteDescription(Site);
				if (RenderedArticle.HasIssueDownload)
				{
					// The issue name comes first and the cover topics last, so a search result that cuts the title short
					// still shows which issue it is and that it can be downloaded.
					string DownloadTitle = RenderedArticle.IssueDownloadFormats.Count > 0
						? SharedResource.Format("{0} • Download {1}", PlainTextTitle, string.Join(", ", RenderedArticle.IssueDownloadFormats))
						: SharedResource.Format("{0} • Download", PlainTextTitle);
					BrowserTitle = string.IsNullOrEmpty(RenderedArticle.TitleSuffix)
						? DownloadTitle
						: $"{DownloadTitle} • {RenderedArticle.TitleSuffix}";
					ShareTitle = BrowserTitle;
					MetaDescription = string.IsNullOrWhiteSpace(ShareDescription)
						? SharedResource.Text("Download this issue.")
						: SharedResource.Format("Download this issue. {0}", ShareDescription);
					ShareDescription = MetaDescription;
				}
				SetShareCard(new SharePreview(Head.CanonicalUrl, ShareTitle, ShareDescription,
					Head.SiteName, Head.Image, "article"));
			}
			else
			{
				SetShareCard(await PublicationHeadBuilder.BuildArticlePreviewAsync(RevisionToRender, RenderedArticle, Site, Request, CancellationToken));
				if (string.IsNullOrWhiteSpace(MetaDescription))
					MetaDescription = RenderedArticle.ShareLead ?? string.Empty;
			}
			if (SiteId == 1)
				LanguageAlternates = await PublicationHeadBuilder.GetAlternatesAsync(RevisionToRender, Site, Request, CancellationToken);
		}
		else if (AllowSearchEngineIndexingOfPage && ShareCard is null)
		{
			string CanonicalPath = ArticleUrlHelper.BuildArticlePath(RevisionToRender);
			if (RevisionToRender.Type == ArticleType.Category && CategoryPage > 1)
			{
				CanonicalPath = $"{CanonicalPath}?categorypage={CategoryPage.ToString(CultureInfo.InvariantCulture)}";
			}

			CanonicalUrl = $"{Request.Scheme}://{Request.Host}{CanonicalPath}";
			if (RevisionToRender.Type == ArticleType.Category && SiteResolverService.GetSite(SiteId) is { } CategorySite)
			{
				(SharePreview Preview, CategoryJsonLd) = await PublicationHeadBuilder.BuildCategoryAsync(
					RevisionToRender, RenderedArticle, CanonicalUrl, CategorySite, Request, CancellationToken);
				SetShareCard(Preview);
			}
		}
        EyebrowLabel = RenderedArticle.EyebrowLabel;
        Eyebrow = RenderedArticle.Eyebrow;
        SubtitleText = RenderedArticle.SubtitleText;
        FileSourceText = RenderedArticle.FileSourceText;
        FileSourceUrl = RenderedArticle.FileSourceUrl;
        IsFileSourceApprovedDomain = RenderedArticle.IsFileSourceApprovedDomain;

        BookmarkControl = new(CurrentArticlePath, IsSignedIn: false, []);
        if (CurrentRevision is { } CurrentArticle && User.Identity?.IsAuthenticated == true)
        {
            User? CurrentUserForBookmark = await UserManager.GetUserAsync(User);
            if (CurrentUserForBookmark is not null)
            {
                IReadOnlyList<BookmarkListMembership> Lists = await BookmarkService.GetListMembershipsAsync(CurrentArticle.CanonicalArticleId, CurrentUserForBookmark.Id, CancellationToken);
                BookmarkControl = new(CurrentArticlePath, IsSignedIn: true, Lists, BookmarkControlModel.BuildBookmarksPath(CurrentUserForBookmark.UserName),
                    ArticleTitle: CurrentArticle.Title);
            }
        }

        // Fetch file metadata and revision history if this is a file article with an associated file
        if (RevisionToRender.Type == ArticleType.File && RevisionToRender.CanonicalFileId.HasValue)
        {
            List<FileRevision> AllFileRevisions = await Context.FileRevisions
                .AsNoTracking()
                .Where(F => F.CanonicalFileId == RevisionToRender.CanonicalFileId.Value && F.DateDeleted == null)
                .OrderByDescending(F => F.DateCreated)
                .ThenByDescending(F => F.Id)
                .ToListAsync(CancellationToken);

            FileRevision? TargetFile = IsPriorRevision
                ? AllFileRevisions.FirstOrDefault(F => F.DateCreated <= RevisionToRender.DateCreated) ?? AllFileRevisions.LastOrDefault()
                : AllFileRevisions.FirstOrDefault(F => F.IsCurrent == true) ?? AllFileRevisions.FirstOrDefault();

            List<Guid> UploaderUserIds = [.. AllFileRevisions.Select(F => F.CreatedByUserId).Distinct()];
            Dictionary<Guid, string> UploaderNames = await Context.Users
                .AsNoTracking()
                .Where(U => UploaderUserIds.Contains(U.Id) && U.UserName != null)
                .ToDictionaryAsync(U => U.Id, U => U.UserName!, CancellationToken);

            FileRevisionHistory = [.. AllFileRevisions.Select(F => new FileRevisionHistoryItem(
                F.Id,
                F.CanonicalFileId,
                F.Filename,
                ImageUrlHelper.BuildImageUrl(SiteId, F.CanonicalFileId, F.Id, F.Filename),
                F.MimeType,
                FormatCodecName(F.MimeType, F.Filename),
                F.FileSizeBytes,
                F.ImageWidthPixels,
                F.ImageHeightPixels,
                F.IsCurrent == true,
                F.DateCreated,
                F.CreatedByUserId,
                UploaderNames.GetValueOrDefault(F.CreatedByUserId),
                F.RevisionReason,
                F.Type))];
            FilePreview = FileRevisionHistory.FirstOrDefault(F => F.Id == TargetFile?.Id);
        }

        return Page();
    }

	/// <summary>Holds the source facts used to write the issue export.</summary>
	private PublicationFacts? CitationFacts;

	/// <summary>Downloads an issue or wiki RIS record for the specified revision, defaulting to the current one.</summary>
	/// <param name="Kind">The item to cite, either issue or page.</param>
	/// <param name="CancellationToken">Cancels resolution and rendering of the article.</param>
	/// <returns>A RIS attachment, a redirect retaining the requested citation type, or a missing-item response.</returns>
	public async Task<IActionResult> OnGetCitationAsync(string Kind, CancellationToken CancellationToken)
	{
		if (SiteId != MagazediaIdentity.SiteId || Kind is not ("issue" or "page") || UrlSlug.StartsWith('@'))
			return NotFound();

		IActionResult Result = await LoadAsync(ForCitation: true, CancellationToken);
		if (Result is RedirectResult Target)
		{
			Target.Url = QueryHelpers.AddQueryString(Target.Url, new Dictionary<string, string?>
			{
				["handler"] = "citation",
				["kind"] = Kind
			});
			return Target;
		}
		if (Result is not Microsoft.AspNetCore.Mvc.RazorPages.PageResult) return Result;
		if (Head is not { } Metadata || CitationFacts is not { } Facts || DisplayedRevision is not { } Article
			|| CitationRevisionPath is not { } RevisionPath || (Kind == "issue" && !Facts.IsIssue))
		{
			return NotFound();
		}

		PublicationCitation Citation;
		if (Kind == "issue")
		{
			Citation = PublicationCitation.ForIssue(Metadata, Facts);
		}
		else
		{
			string Permalink = new Uri(new Uri(Metadata.CanonicalUrl), RevisionPath).AbsoluteUri;
			Citation = PublicationCitation.ForPage(Metadata, Article, Permalink);
		}

		Response.Headers["X-Robots-Tag"] = "noindex";
		return File(Encoding.UTF8.GetBytes(Citation.Ris), "application/x-research-info-systems", $"magazedia-{Kind}.ris");
	}

    /// <summary>
    /// Saves the article to, or removes it from, the default list and returns the refreshed control.
    /// </summary>
    /// <param name="Saved">
    /// The state the user asked for, rendered into the button's URL as the opposite of what the page showed. Sending the
    /// intent rather than a toggle makes repeated or concurrent clicks settle on one state.
    /// </param>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>Razor partials for Datastar requests; other callers are rejected without changing a bookmark.</returns>
    public async Task<IActionResult> OnPostSetBookmarkAsync([FromQuery] bool Saved, CancellationToken CancellationToken)
    {
        (IActionResult? Rejection, User? CurrentUser, ArticleRevision? Current) = await ResolveBookmarkRequestAsync(CancellationToken);
        if (Rejection is not null || CurrentUser is null || Current is null)
        {
            return Rejection ?? NotFound();
        }

        await BookmarkService.SetBookmarkAsync(Current.CanonicalArticleId, CurrentUser.Id, SiteId, Saved, CancellationToken);

        return await BookmarkStateResultAsync(CurrentUser, Current, CancellationToken, SavedList: Saved ? l => l.IsDefault : null);
    }

    /// <summary>
    /// Saves the article to, or removes it from, one of the user's bookmark lists from the split button's menu.
    /// </summary>
    /// <param name="BookmarkListId">The list to change, taken from the query string; it must belong to the current user.</param>
    /// <param name="Saved">The state the user asked for; see <see cref="OnPostSetBookmarkAsync"/>.</param>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>
    /// Razor partials that refresh the button and menu in place, leaving the open menu open; a status message when the list
    /// is not the user's. Non-Datastar callers are rejected without changing a bookmark.
    /// </returns>
    public async Task<IActionResult> OnPostSetBookmarkListAsync([FromQuery] int BookmarkListId, [FromQuery] bool Saved, CancellationToken CancellationToken)
    {
        (IActionResult? Rejection, User? CurrentUser, ArticleRevision? Current) = await ResolveBookmarkRequestAsync(CancellationToken);
        if (Rejection is not null || CurrentUser is null || Current is null)
        {
            return Rejection ?? NotFound();
        }

        bool Applied = await BookmarkService.SetBookmarkInListAsync(BookmarkListId, Current.CanonicalArticleId, CurrentUser.Id, SiteId, Saved, CancellationToken);
        if (!Applied)
        {
            return Partial("_BookmarkStatus", SharedResource.Text("That list no longer exists. Reload to see your lists."));
        }

        return await BookmarkStateResultAsync(CurrentUser, Current, CancellationToken);
    }

    /// <summary>
    /// Creates a bookmark list from the menu's "New list" field, with the current article already in it.
    /// </summary>
    /// <param name="BookmarkListName">The name typed into the field, posted with the bookmark form.</param>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>
    /// Razor partials that refresh the menu (showing the new list ticked) and reset the field; a status message, leaving
    /// the typed name in place, when the name is blank or too long or the user is at the list limit.
    /// </returns>
    public async Task<IActionResult> OnPostCreateBookmarkListAsync([FromForm] string? BookmarkListName, CancellationToken CancellationToken)
    {
        (IActionResult? Rejection, User? CurrentUser, ArticleRevision? Current) = await ResolveBookmarkRequestAsync(CancellationToken);
        if (Rejection is not null || CurrentUser is null || Current is null)
        {
            return Rejection ?? NotFound();
        }

        string Name = (BookmarkListName ?? string.Empty).Trim();
        if (Name.Length == 0)
        {
            return Partial("_BookmarkStatus", SharedResource.Text("Enter a name for the list."));
        }
        if (Name.Length > BookmarkService.MaxListNameLength)
        {
            return Partial("_BookmarkStatus", SharedResource.Format("List names can be up to {0} characters.", BookmarkService.MaxListNameLength));
        }

        BookmarkListCreateResult Result = await BookmarkService.CreateListWithBookmarkAsync(Name, Current.CanonicalArticleId, CurrentUser.Id, SiteId, CancellationToken);
        if (Result is BookmarkListCreateResult.LimitReached)
        {
            return Partial("_BookmarkStatus", SharedResource.Format("You can have up to {0} lists.", BookmarkService.MaxListsPerUser));
        }

        return await BookmarkStateResultAsync(CurrentUser, Current, CancellationToken);
    }

    /// <summary>
    /// Saves or clears the note on one of the user's memberships of this article, from the note dialog.
    /// </summary>
    /// <param name="BookmarkId">The membership to annotate, posted by the dialog; it must belong to the current user.</param>
    /// <param name="Notes">Markdown source; blank clears the note.</param>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>
    /// Razor partials that refresh the menu with the new note and clear the status line; a status message when the
    /// note is too long or the bookmark was removed meanwhile. Non-Datastar callers are rejected without changing a note.
    /// </returns>
    public async Task<IActionResult> OnPostSetBookmarkNoteAsync([FromForm] int BookmarkId, [FromForm] string? Notes, CancellationToken CancellationToken)
    {
        (IActionResult? Rejection, User? CurrentUser, ArticleRevision? Current) = await ResolveBookmarkRequestAsync(CancellationToken);
        if (Rejection is not null || CurrentUser is null || Current is null)
        {
            return Rejection ?? NotFound();
        }
        if ((Notes?.Length ?? 0) > Bookmark.MaxNotesLength)
        {
            return Partial("_BookmarkStatus", SharedResource.Format("Notes can be up to {0:N0} characters.", Bookmark.MaxNotesLength));
        }

        IReadOnlyList<BookmarkListMembership> Before = await BookmarkService.GetListMembershipsAsync(Current.CanonicalArticleId, CurrentUser.Id, CancellationToken);
        BookmarkListMembership? Target = Before.FirstOrDefault(l => l.BookmarkId == BookmarkId);
        bool Saved = Target is not null && await BookmarkService.SetBookmarkNotesAsync(BookmarkId, Notes, CurrentUser.Id, CancellationToken);
        // A saved note needs no confirmation: bookmark-notes.js reopens the menu, where it shows under its list.
        string Message = Saved ? string.Empty
            : SharedResource.Text("That bookmark was removed, so the note was not saved. Reload to see your lists.");

        return await BookmarkStateResultAsync(CurrentUser, Current, CancellationToken, Message);
    }

    /// <summary>
    /// Validates a bookmark POST and loads the acting user and the current revision of the requested article.
    /// </summary>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>
    /// A rejection result (bad request, sign-in prompt, or not found) with no user or article, or no rejection with both
    /// the signed-in user and the article's current revision.
    /// </returns>
    private async Task<(IActionResult? Rejection, User? CurrentUser, ArticleRevision? Current)> ResolveBookmarkRequestAsync(CancellationToken CancellationToken)
    {
        if (Request.Headers["Datastar-Request"] != "true")
        {
            return (BadRequest("Bookmark updates require an enhanced request."), null, null);
        }
        if (!(User.Identity?.IsAuthenticated ?? false))
        {
            return (Partial("_BookmarkStatus", SharedResource.Text("Sign in to bookmark articles.")), null, null);
        }

        if (SiteId < 1 || string.IsNullOrWhiteSpace(UrlSlug))
        {
            return (BadRequest("Invalid parameters."), null, null);
        }

        User? CurrentUser = await UserManager.GetUserAsync(User);
        if (CurrentUser is null)
        {
            return (Partial("_BookmarkStatus", SharedResource.Text("Sign in to bookmark articles.")), null, null);
        }

        string LookupUrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
        ArticleRevisionsBySlugSpec CurrentSpec = new(LookupUrlSlug, IsCurrent: true);
        ArticleRevision? Current = await Context.EditionArticles
            .AsNoTracking()
            .WithSpecification(CurrentSpec)
            .FirstOrDefaultAsync(CancellationToken);

        return Current is null ? (NotFound(), null, null) : (null, CurrentUser, Current);
    }

    /// <summary>
    /// Re-reads the user's list memberships after a toggle and renders the parts of the control that change.
    /// </summary>
    /// <param name="CurrentUser">The signed-in user.</param>
    /// <param name="Current">The article's current revision.</param>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <param name="StatusMessage">A confirmation for the status line; empty clears it.</param>
    /// <param name="SavedList">Picks the list the article was just added to, for the "Add a note" prompt; null when nothing was added.</param>
    /// <returns>The state partial, whose top-level elements Datastar patches by id.</returns>
    private async Task<IActionResult> BookmarkStateResultAsync(User CurrentUser, ArticleRevision Current, CancellationToken CancellationToken,
        string StatusMessage = "", Func<BookmarkListMembership, bool>? SavedList = null)
    {
        IReadOnlyList<BookmarkListMembership> Lists = await BookmarkService.GetListMembershipsAsync(Current.CanonicalArticleId, CurrentUser.Id, CancellationToken);
        int? SavedListId = SavedList is null ? null : Lists.FirstOrDefault(SavedList)?.BookmarkListId;

        return Partial("_BookmarkState", new BookmarkControlModel(ArticleUrlHelper.BuildArticlePath(Current), IsSignedIn: true, Lists,
            BookmarkControlModel.BuildBookmarksPath(CurrentUser.UserName), StatusMessage, SavedListId));
    }

    /// <summary>
    /// Finds the article a slug used to belong to before it was renamed, so the old address can redirect.
    /// Takes the newest non-current revision stored under the slug and returns its article's current revision.
    /// Soft-deleted articles are excluded by the query filter, and the caller only asks after no current
    /// article holds the slug, so a page that later takes over the slug always wins.
    /// </summary>
    /// <param name="UrlSlug">The normalized slug that has no current article.</param>
    /// <param name="CancellationToken">A cancellation token.</param>
    /// <returns>The renamed article's current revision, or <see langword="null"/> when the slug was never renamed away.</returns>
    private async Task<ArticleRevision?> FindRenamedArticleAsync(string UrlSlug, CancellationToken CancellationToken)
    {
        ArticleRevisionsBySlugSpec FormerSpec = new(UrlSlug, IsCurrent: false);
        ArticleRevision? Former = await Context.EditionArticles
            .AsNoTracking()
            .WithSpecification(FormerSpec)
            .FirstOrDefaultAsync(CancellationToken);

        if (Former is null) return null;

        ArticleRevision? Current = await Context.ArticleRevisions
            .AsNoTracking()
            .Where(r => r.CanonicalArticleId == Former.CanonicalArticleId && r.IsCurrent)
            .FirstOrDefaultAsync(CancellationToken);

        return Current is not null && !Current.UrlSlug.Equals(UrlSlug, StringComparison.OrdinalIgnoreCase) ? Current : null;
    }

    /// <summary>
    /// Derives a friendly image codec or format name from the MIME type and filename.
    /// </summary>
    /// <param name="MimeType">The MIME type of the file.</param>
    /// <param name="Filename">The filename of the file.</param>
    /// <returns>A friendly format name (e.g. JPEG, PNG, WebP, AVIF).</returns>
    public static string FormatCodecName(string? MimeType, string? Filename)
    {
        string CleanMime = MimeType?.Trim().ToLowerInvariant() ?? string.Empty;
        return CleanMime switch
        {
            "image/jpeg" => "JPEG",
            "image/png" => "PNG",
            "image/webp" => "WebP",
            "image/avif" => "AVIF",
            "image/gif" => "GIF",
            "image/heic" => "HEIC",
            "image/heif" => "HEIF",
            "image/svg+xml" => "SVG",
            _ => Path.GetExtension(Filename ?? string.Empty).TrimStart('.').ToUpperInvariant() switch
            {
                "JPG" or "JPEG" => "JPEG",
                "PNG" => "PNG",
                "WEBP" => "WebP",
                "AVIF" => "AVIF",
                "GIF" => "GIF",
                "HEIC" => "HEIC",
                "HEIF" => "HEIF",
                "SVG" => "SVG",
                var Ext when !string.IsNullOrWhiteSpace(Ext) => Ext,
                _ => string.IsNullOrWhiteSpace(MimeType) ? "Unknown" : MimeType
            }
        };
    }

    /// <summary>
    /// Reads and consumes any pending redirect-origin flash state in <see cref="Microsoft.AspNetCore.Mvc.RazorPages.PageModel.TempData"/>
    /// and exposes it when the displayed revision is its intended destination.
    /// </summary>
    /// <param name="Displayed">The revision currently being rendered.</param>
    private void ConsumeRedirectNotice(ArticleRevision Displayed)
    {
        if (TempData is null || !TempData.ContainsKey(RedirectedToSlugTempDataKey))
        {
            return;
        }

        string? ExpectedTargetSlug = TempData[RedirectedToSlugTempDataKey] as string;
        string? FromTitle = TempData[RedirectedFromTitleTempDataKey] as string;

        if (!string.IsNullOrWhiteSpace(Revision)
            || Displayed.Type == ArticleType.Redirect
            || string.IsNullOrWhiteSpace(ExpectedTargetSlug)
            || string.IsNullOrWhiteSpace(FromTitle)
            || !ExpectedTargetSlug.Equals(Displayed.UrlSlug, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        RedirectedFromTitle = FromTitle;
    }

}

/// <summary>
/// Represents a file revision entry shown in the file history list.
/// </summary>
/// <param name="Id">The unique file revision identifier.</param>
/// <param name="CanonicalFileId">The canonical file identifier.</param>
/// <param name="Filename">The uploader's original filename, used to select the media preview and image display sizes.</param>
/// <param name="FileUrl">The public original URL for this specific revision.</param>
/// <param name="MimeType">The MIME type.</param>
/// <param name="Codec">The friendly media codec or format name.</param>
/// <param name="FileSizeBytes">The file size in bytes.</param>
/// <param name="ImageWidthPixels">The image width in pixels, if known.</param>
/// <param name="ImageHeightPixels">The image height in pixels, if known.</param>
/// <param name="IsCurrent">Whether this is the current active revision.</param>
/// <param name="DateCreated">The creation date and time.</param>
/// <param name="CreatedByUserId">The identifier of the user who created this revision.</param>
/// <param name="CreatedByUserName">The username of the user who created this revision, if known.</param>
/// <param name="RevisionReason">The optional reason or upload comment.</param>
/// <param name="Type">The stored media type used to decide how to display the revision.</param>
public sealed record FileRevisionHistoryItem(
    int Id,
    Guid CanonicalFileId,
    string Filename,
    string FileUrl,
    string MimeType,
    string Codec,
    long FileSizeBytes,
    int? ImageWidthPixels,
    int? ImageHeightPixels,
    bool IsCurrent,
    DateTimeOffset DateCreated,
    Guid CreatedByUserId,
    string? CreatedByUserName,
    string? RevisionReason,
    FileType Type)
{
	/// <summary>Gets whether the revision is an MP4 displayed with the native video player.</summary>
	public bool IsVideo => Type == FileType.Video && VideoFileHelper.IsMp4(Filename);

	/// <summary>Gets the generated poster URL for an MP4 revision that can play in the File preview.</summary>
	public string? PosterUrl => IsVideo ? FileUrl + VideoFileHelper.PosterSuffix : null;
}

