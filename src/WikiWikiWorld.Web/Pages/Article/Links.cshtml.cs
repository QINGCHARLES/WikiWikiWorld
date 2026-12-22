using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Web.Services;
using WikiWikiWorld.Web.Helpers;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>One page that links to the current article.</summary>
/// <param name="Title">The linking page's title.</param>
/// <param name="UrlSlug">The linking page's slug, without a namespace prefix.</param>
/// <param name="Type">The linking page's type, which decides its address.</param>
public sealed record ArticleBacklink(string Title, string UrlSlug, ArticleType Type);

/// <summary>
/// Page model for viewing backlinks to an article.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class LinksModel(
    WikiWikiWorldDbContext Context,
    SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
    /// <summary>
    /// Gets or sets the requested article slug.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string UrlSlug { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the current article revision.
    /// </summary>
    public ArticleRevision? CurrentArticle { get; set; }

    /// <summary>
    /// Gets the pages that link here, newest edit first.
    /// </summary>
    public IReadOnlyList<ArticleBacklink> Backlinks { get; private set; } = [];

    /// <summary>
    /// Gets the rendered HTML for the article's display title.
    /// </summary>
    public string DisplayTitleHtml { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the header's fit-to-width custom properties from <see cref="DisplayTitleHelper.BuildFitStyle"/>,
    /// or <see langword="null"/> when the title has no text words.
    /// </summary>
    public string? DisplayTitleFitStyle { get; private set; }

    /// <summary>
    /// Gets the canonical article path for the current article.
    /// </summary>
    public string CanonicalArticlePath => CurrentArticle is null ? string.Empty : ArticleUrlHelper.BuildArticlePath(CurrentArticle);

    /// <summary>
    /// Handles the GET request to view backlinks for an article.
    /// </summary>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>The page or a redirect when the request is not canonical.</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
    {
        if (SiteId < 1 || string.IsNullOrWhiteSpace(Culture) || string.IsNullOrWhiteSpace(UrlSlug))
        {
            return BadRequest("Invalid parameters.");
        }

        // Backlink lists are navigation aids with little standalone content, so keep them out of search results.
        AllowSearchEngineIndexingOfPage = false;

        string RequestedUrlSlug = UrlSlug;
        string LookupUrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
        UrlSlug = LookupUrlSlug;

        // 1. Get the current article to ensure it exists and to display its title
        ArticleRevisionsBySlugSpec CurrentSpec = new(LookupUrlSlug, IsCurrent: true);
        CurrentArticle = await Context.EditionArticles.AsQueryable().WithSpecification(CurrentSpec).FirstOrDefaultAsync(CancellationToken);

        if (CurrentArticle is null)
        {
            return NotFound();
        }

        if (ArticleUrlHelper.RequiresCanonicalRedirect(RequestedUrlSlug, CurrentArticle.Type))
        {
            return RedirectPermanent(ArticleUrlHelper.BuildRelativePath(CurrentArticle, "links"));
        }

        DisplayTitleHtml = await DisplayTitleHelper.RenderHtmlAsync(
            CurrentArticle.DisplayTitle,
            CurrentArticle.Title,
            Context,
            SiteId,
            Culture,
            CancellationToken);
        DisplayTitleFitStyle = DisplayTitleHelper.BuildFitStyle(CurrentArticle.DisplayTitle, CurrentArticle.Title);

        // Links are stored when each page is saved, so this never searches article text. A file is also linked by its
        // file: address and by logo tokens in display titles.
        string Target = ArticleReferenceExtractor.NormalizeTarget(CurrentArticle.UrlSlug);
        ArticleReferenceKind[] Kinds = CurrentArticle.Type == ArticleType.File
            ? [ArticleReferenceKind.SourceLink, ArticleReferenceKind.SourceFileLink, ArticleReferenceKind.DisplayTitleLogo]
            : [ArticleReferenceKind.SourceLink];

        var Rows = await Context.ArticleReferences
            .Where(Reference => Reference.TargetSlug == Target && Kinds.Contains(Reference.Kind))
            .Join(Context.ArticleRevisions.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.DateDeleted == null),
                Reference => Reference.ArticleRevisionId, r => r.Id,
                (Reference, r) => new { r.Id, r.Title, r.UrlSlug, r.Type, r.DateCreated })
            .Distinct()
            .OrderByDescending(Row => Row.DateCreated).ThenByDescending(Row => Row.Id)
            .ToListAsync(CancellationToken);
        Backlinks = [.. Rows.Select(static Row => new ArticleBacklink(Row.Title, Row.UrlSlug, Row.Type))];

        return Page();
    }
}
