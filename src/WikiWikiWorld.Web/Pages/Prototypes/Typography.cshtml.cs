using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Pages.Prototypes;

/// <summary>
/// Shows a real article in the previous body typography and in the one article pages now use, so the two can be judged by eye.
/// Stored article text and the site's own styles are left alone.
/// </summary>
/// <param name="Context">Loads the sample article.</param>
/// <param name="SiteResolverService">Supplies the shared layout's site and language.</param>
/// <param name="ArticleRenderer">Renders the sample exactly as its article page does.</param>
/// <param name="Environment">Keeps the comparison off public sites.</param>
public sealed class TypographyModel(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService,
	IArticleRenderer ArticleRenderer,
	IWebHostEnvironment Environment) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the slug of the article to show; any current article in the edition works.</summary>
	[BindProperty(SupportsGet = true)]
	public string Slug { get; set; } = "the-new-yorker";

	/// <summary>Gets the article's plain-text title.</summary>
	public string PlainTextTitle { get; private set; } = string.Empty;

	/// <summary>Gets the rendered article body.</summary>
	public string ArticleHtml { get; private set; } = string.Empty;

	/// <summary>Renders the sample article for comparison.</summary>
	/// <param name="CancellationToken">Cancels the lookup and rendering if the browser leaves.</param>
	/// <returns>The English Magazedia comparison in Development; a 404 elsewhere or for an unknown article.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		// Quotes are only curled in English, so other editions are left out.
		if (!Environment.IsDevelopment() || SiteId != 1 || Culture != "en")
			return NotFound();

		AllowSearchEngineIndexingOfPage = false;
		ArticleRevision? Article = await Context.ArticleRevisions
			.AsNoTracking()
			.FirstOrDefaultAsync(
				a => a.SiteId == SiteId && a.Culture == Culture && a.IsCurrent &&
					a.Type == ArticleType.Article && a.UrlSlug == Slug,
				CancellationToken);
		if (Article is null)
			return NotFound();

		RenderedArticle Rendered = await ArticleRenderer.RenderAsync(Article, SiteId, Culture, string.Empty, CancellationToken);
		PlainTextTitle = Article.Title;
		ArticleHtml = Rendered.Html;
		return Page();
	}
}
