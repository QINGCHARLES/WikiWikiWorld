using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Lists the articles that use a File article: as a header, cover, embedded image or video, issue page sheet,
/// display-title logo, redirect target or link. Served at <c>/file:{slug}/uses</c>.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="FileUsage">Finds the articles that use the file.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
[EnableRateLimiting(AuthRateLimiting.TextSearchPolicy)]
public sealed class UsesModel(
	WikiWikiWorldDbContext Context,
	FileUsageService FileUsage,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the requested File article slug, with or without its <c>file:</c> prefix.</summary>
	[BindProperty(SupportsGet = true)]
	public string UrlSlug { get; set; } = string.Empty;

	/// <summary>Gets the File article's current revision once found.</summary>
	public ArticleRevision? CurrentArticle { get; private set; }

	/// <summary>Gets the articles that use the file, ordered by title.</summary>
	public IReadOnlyList<FileUsage> Usages { get; private set; } = [];

	/// <summary>Gets the rendered HTML for the File article's display title.</summary>
	public string DisplayTitleHtml { get; private set; } = string.Empty;

	/// <summary>
	/// Gets the header's fit-to-width custom properties from <see cref="DisplayTitleHelper.BuildFitStyle"/>,
	/// or <see langword="null"/> when the title has no text words.
	/// </summary>
	public string? DisplayTitleFitStyle { get; private set; }

	/// <summary>Gets the File article's canonical path, for the return link.</summary>
	public string CanonicalArticlePath => CurrentArticle is null ? string.Empty : ArticleUrlHelper.BuildArticlePath(CurrentArticle);

	/// <summary>Handles the GET request for the usage list.</summary>
	/// <param name="CancellationToken">Stops the search when the request is abandoned.</param>
	/// <returns>
	/// The page; a permanent redirect when the address lacks the canonical <c>file:</c> prefix; 404 when the article does
	/// not exist or is not a File article.
	/// </returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		if (SiteId < 1 || string.IsNullOrWhiteSpace(Culture) || string.IsNullOrWhiteSpace(UrlSlug))
		{
			return BadRequest("Invalid parameters.");
		}

		// Like the backlinks page, this is a navigation aid that should not compete with the article in search results.
		AllowSearchEngineIndexingOfPage = false;

		string RequestedUrlSlug = UrlSlug;
		string LookupUrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
		UrlSlug = LookupUrlSlug;

		ArticleRevisionsBySlugSpec CurrentSpec = new(LookupUrlSlug, IsCurrent: true);
		CurrentArticle = await Context.EditionArticles.AsQueryable().WithSpecification(CurrentSpec).FirstOrDefaultAsync(CancellationToken);
		if (CurrentArticle is null || CurrentArticle.Type != ArticleType.File)
		{
			return NotFound();
		}

		if (ArticleUrlHelper.RequiresCanonicalRedirect(RequestedUrlSlug, CurrentArticle.Type))
		{
			return RedirectPermanent(ArticleUrlHelper.BuildRelativePath(CurrentArticle, "uses"));
		}

		DisplayTitleHtml = await DisplayTitleHelper.RenderHtmlAsync(
			CurrentArticle.DisplayTitle,
			CurrentArticle.Title,
			Context,
			SiteId,
			Culture,
			CancellationToken);
		DisplayTitleFitStyle = DisplayTitleHelper.BuildFitStyle(CurrentArticle.DisplayTitle, CurrentArticle.Title);

		Usages = await FileUsage.FindAsync(SiteId, Culture, LookupUrlSlug, CancellationToken);
		return Page();
	}
}
