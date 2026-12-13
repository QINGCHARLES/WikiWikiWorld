using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Services;

namespace WikiWikiWorld.Web.Pages.Prototypes;

/// <summary>
/// Development-only prototype harness for exploring magazine issue previous/next navigation variants
/// inside a real rendered issue article.
/// </summary>
/// <param name="Context">The database context used to load the sample issue and neighbor covers.</param>
/// <param name="SiteResolverService">Resolves the active site and culture context.</param>
/// <param name="ArticleRenderer">Renders the sample issue article Markdown into HTML.</param>
/// <param name="HostEnvironment">Checks that the harness is served only in Development.</param>
public sealed class IssueNavModel(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService,
	IArticleRenderer ArticleRenderer,
	IWebHostEnvironment HostEnvironment) : BasePageModel(SiteResolverService)
{
	private const string DefaultArticleSlug = "032c-no-14-winter-2007-2008";
	private const string PreviousIssueSlug = "032c-no-13-summer-2007";
	private const string NextIssueSlug = "032c-no-15-summer-2008";

	/// <summary>
	/// Represents one magazine issue entry rendered by the prototype navigation variants.
	/// </summary>
	/// <param name="Slug">The article URL slug for the issue.</param>
	/// <param name="Publication">The magazine title.</param>
	/// <param name="IssueLabel">The short issue number label (for example, <c>№ 13</c>).</param>
	/// <param name="DateLabel">The issue cover date label (for example, <c>Summer 2007</c>).</param>
	/// <param name="CoverUrl">The resolved cover image URL.</param>
	/// <param name="CoverSrcSet">Optional responsive <c>srcset</c> candidates for the cover image.</param>
	/// <param name="CoverAlt">Accessible alt text describing the cover.</param>
	public sealed record PrototypeIssueCard(
		string Slug,
		string Publication,
		string IssueLabel,
		string DateLabel,
		string CoverUrl,
		string? CoverSrcSet,
		string CoverAlt);

	/// <summary>
	/// Gets or sets the optional edge-case preview mode (<c>both</c>, <c>first</c>, or <c>latest</c>).
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string Edge { get; set; } = "both";

	/// <summary>Gets the plain-text title of the rendered sample issue.</summary>
	public string PlainTextTitle { get; private set; } = string.Empty;

	/// <summary>Gets the rendered display title HTML for the sample issue.</summary>
	public string DisplayTitleHtml { get; private set; } = string.Empty;

	/// <summary>Gets the optional fit-to-width inline style for the display title.</summary>
	public string? DisplayTitleFitStyle { get; private set; }

	/// <summary>Gets the optional eyebrow label for the sample issue.</summary>
	public string? EyebrowLabel { get; private set; }

	/// <summary>Gets the hero header alt text.</summary>
	public string HeaderImageAltText { get; private set; } = string.Empty;

	/// <summary>Gets the rendered HTML body of the sample issue article.</summary>
	public string ArticleRevisionHtml { get; private set; } = string.Empty;

	/// <summary>Gets the normalized edge mode (<c>both</c>, <c>first</c>, or <c>latest</c>).</summary>
	public string NormalizedEdge { get; private set; } = "both";

	/// <summary>Gets the previous issue data, or <see langword="null"/> when previewing the first issue.</summary>
	public PrototypeIssueCard? PreviousIssue { get; private set; }

	/// <summary>Gets the current issue data for shelf-style variants.</summary>
	public PrototypeIssueCard? CurrentIssue { get; private set; }

	/// <summary>Gets the next issue data, or <see langword="null"/> when previewing the latest issue.</summary>
	public PrototypeIssueCard? NextIssue { get; private set; }

	/// <summary>
	/// Loads the sample issue article and resolves real cover URLs for the previous, current, and next issues.
	/// </summary>
	/// <param name="CancellationToken">Request cancellation token.</param>
	/// <returns>The rendered prototype page in Development, or 404 in all other environments.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		if (!HostEnvironment.IsDevelopment())
		{
			return NotFound();
		}

		AllowSearchEngineIndexingOfPage = false;
		NormalizedEdge = Edge?.ToLowerInvariant() switch
		{
			"first" => "first",
			"latest" => "latest",
			_ => "both"
		};

		ArticleRevision? Article = await Context.ArticleRevisions
			.AsNoTracking()
			.FirstOrDefaultAsync(
				Revision => Revision.SiteId == SiteId
					&& Revision.Culture == Culture
					&& Revision.IsCurrent
					&& Revision.Type == ArticleType.Article
					&& Revision.UrlSlug == DefaultArticleSlug,
				CancellationToken);

		if (Article is null)
		{
			return NotFound("Sample issue article not found in local database.");
		}

		PlainTextTitle = Article.Title;
		DisplayTitleHtml = await DisplayTitleHelper.RenderHtmlAsync(
			Article.DisplayTitle,
			Article.Title,
			Context,
			SiteId,
			Culture,
			CancellationToken);
		DisplayTitleFitStyle = DisplayTitleHelper.BuildFitStyle(Article.DisplayTitle, Article.Title);

		RenderedArticle Rendered = await ArticleRenderer.RenderAsync(
			Article,
			SiteId,
			Culture,
			string.Empty,
			CancellationToken);

		ArticleRevisionHtml = Rendered.Html;
		EyebrowLabel = Rendered.EyebrowLabel;
		HeaderImage = Rendered.HeaderImage;
		HeaderImageSrcSet = Rendered.HeaderImageSrcSet;
		HeaderImageFocus = Rendered.HeaderImageFocus;
		HeaderImageAltText = Rendered.HeaderImageAltText ?? string.Empty;

		(string PrevUrl, string? PrevSrcSet) = await ResolveCoverAsync("cover-of-032c-no-13-summer-2007", CancellationToken);
		(string CurrUrl, string? CurrSrcSet) = await ResolveCoverAsync("cover-of-032c-no-14-winter-2007-2008", CancellationToken);
		(string NextUrl, string? NextSrcSet) = await ResolveCoverAsync("cover-of-032c-no-15-summer-2008", CancellationToken);

		PreviousIssue = NormalizedEdge == "first"
			? null
			: new PrototypeIssueCard(
				PreviousIssueSlug,
				"032c",
				"№ 13",
				"Summer 2007",
				PrevUrl,
				PrevSrcSet,
				"Front cover of 032c № 13 (Summer 2007)");

		CurrentIssue = new PrototypeIssueCard(
			DefaultArticleSlug,
			"032c",
			"№ 14",
			"Winter 2007–2008",
			CurrUrl,
			CurrSrcSet,
			"Front cover of 032c № 14 (Winter 2007–2008)");

		NextIssue = NormalizedEdge == "latest"
			? null
			: new PrototypeIssueCard(
				NextIssueSlug,
				"032c",
				"№ 15",
				"Summer 2008",
				NextUrl,
				NextSrcSet,
				"Front cover of 032c № 15 (Summer 2008)");

		return Page();
	}

	/// <summary>
	/// Resolves the served URL and responsive <c>srcset</c> for a cover file article slug.
	/// </summary>
	/// <param name="CoverFileSlug">The file article slug without the <c>file:</c> prefix.</param>
	/// <param name="CancellationToken">Request cancellation token.</param>
	/// <returns>The original image URL and optional <c>srcset</c>.</returns>
	private async Task<(string Url, string? SrcSet)> ResolveCoverAsync(string CoverFileSlug, CancellationToken CancellationToken)
	{
		var FileInfo = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(Article => Article.SiteId == SiteId
				&& Article.Culture == Culture
				&& Article.IsCurrent
				&& Article.Type == ArticleType.File
				&& Article.UrlSlug == CoverFileSlug
				&& Article.CanonicalFileId != null)
			.Join(
				Context.FileRevisions.AsNoTracking().Where(File => File.IsCurrent == true),
				Article => Article.CanonicalFileId!.Value,
				File => File.CanonicalFileId,
				(Article, File) => new
				{
					File.CanonicalFileId,
					File.Id,
					File.Filename,
					File.ImageWidthPixels
				})
			.FirstOrDefaultAsync(CancellationToken);

		if (FileInfo is null)
		{
			return (string.Empty, null);
		}

		string ImageUrl = ImageUrlHelper.BuildImageUrl(SiteId, FileInfo.CanonicalFileId, FileInfo.Id, FileInfo.Filename);
		string? SrcSet = ImageUrlHelper.BuildSrcSet(SiteId, FileInfo.CanonicalFileId, FileInfo.Id, FileInfo.Filename, FileInfo.ImageWidthPixels);
		return (ImageUrl, SrcSet);
	}
}
