using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Renders article markdown with all wiki directive enrichment and extracted page metadata.
/// </summary>
public interface IArticleRenderer
{
	/// <summary>
	/// Renders an article revision to HTML and extracts metadata from its wiki directives.
	/// </summary>
	/// <param name="Revision">The article revision to render.</param>
	/// <param name="SiteId">The current site identifier.</param>
	/// <param name="Culture">The current culture code.</param>
	/// <param name="EditUrl">The article edit URL used by stub banners.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <param name="CategoryPage">One-based page of indexed category members.</param>
	/// <param name="IncludeHeadingAnchors">Whether top-level <c>h2</c> and generated reference headings emit trailing section anchor links.</param>
	/// <returns>The rendered article content and extracted metadata.</returns>
	Task<RenderedArticle> RenderAsync(
		ArticleRevision Revision,
		int SiteId,
		string Culture,
		string EditUrl,
		CancellationToken CancellationToken, int CategoryPage = 1, bool IncludeHeadingAnchors = true);
}

/// <summary>
/// Contains rendered article HTML and metadata extracted during markdown enrichment.
/// </summary>
public sealed record class RenderedArticle
{
	/// <summary>
	/// Gets the rendered article HTML.
	/// </summary>
	public required string Html { get; init; }

	/// <summary>
	/// Gets the categories extracted from the article markdown.
	/// </summary>
	public required IReadOnlyList<Category> Categories { get; init; }

	/// <summary>
	/// Gets the resolved header image URL, if present.
	/// </summary>
	public string? HeaderImage { get; init; }

	/// <summary>
	/// Gets the header image's <c>srcset</c> of smaller display sizes plus the original, or <see langword="null"/> when
	/// the file has none and the original alone is used.
	/// </summary>
	public string? HeaderImageSrcSet { get; init; }

	/// <summary>
	/// Gets the header image's vertical focus ("top", "center" or "bottom"), or <see langword="null"/> for the default top framing.
	/// </summary>
	public string? HeaderImageFocus { get; init; }

	/// <summary>Gets the description to expose in the hero image's alternative text.</summary>
	public string? HeaderImageAltText { get; init; }

	/// <summary>Gets reusable descriptive text for the header artwork, if the file has it.</summary>
	public string? HeaderImageFileDescription { get; init; }

	/// <summary>Whether an enriched download box offers a link for this issue.</summary>
	public bool HasIssueDownload { get; init; }

	/// <summary>
	/// Gets the different file formats this issue's download boxes offer, such as "PDF" and "ZIP", in page order.
	/// Empty when there is no download, or when no offered file's name has an extension.
	/// </summary>
	public IReadOnlyList<string> IssueDownloadFormats { get; init; } = [];

	/// <summary>Gets publication facts for current-page metadata and exact-revision citation exports.</summary>
	public PublicationFacts? Publication { get; init; }

	/// <summary>Gets the issue grid jump target and distinct article count for a current publication.</summary>
	public (string Anchor, int Count)? IssueGrid { get; init; }

	/// <summary>
	/// Gets the last available member page across the category's lists. Categories without a list have only page one.
	/// </summary>
	public int CategoryPageCount { get; init; } = 1;

	/// <summary>Gets a plain-text excerpt from the visible lead for public link previews.</summary>
	public string? ShareLead { get; init; }

	/// <summary>Gets the resolved first cover for public link previews, when suitable.</summary>
	public CoverCarouselImage? ShareCover { get; init; }

	/// <summary>Gets the first top-level title suffix from the displayed revision.</summary>
	public string? TitleSuffix { get; init; }

	/// <summary>
	/// Gets the resolved meta description, if present.
	/// </summary>
	public string? MetaDescription { get; init; }

	/// <summary>
	/// Gets the resolved eyebrow label, if present.
	/// </summary>
	public string? EyebrowLabel { get; init; }

	/// <summary>
	/// Gets the resolved eyebrow type, or <see langword="null"/> when the article has no valid eyebrow.
	/// </summary>
	public EyebrowType? Eyebrow { get; init; }

	/// <summary>
	/// Gets the resolved subtitle text, if present.
	/// </summary>
	public string? SubtitleText { get; init; }

	/// <summary>
	/// Gets the file source text, if present.
	/// </summary>
	public string? FileSourceText { get; init; }

	/// <summary>
	/// Gets the file source URL, if present.
	/// </summary>
	public string? FileSourceUrl { get; init; }

	/// <summary>
	/// Gets a value indicating whether the file source URL is an approved external domain.
	/// </summary>
	public bool IsFileSourceApprovedDomain { get; init; }
}

/// <summary>
/// Default implementation of <see cref="IArticleRenderer"/> for article markdown.
/// </summary>
public sealed class ArticleRenderer(
	WikiWikiWorldDbContext Context,
	IMarkdownPipelineFactory MarkdownPipelineFactory,
	IOptions<SiteConfiguration> SiteConfiguration,
	InfoboxSchemaCatalog InfoboxSchemas) : IArticleRenderer
{
	/// <inheritdoc/>
	public async Task<RenderedArticle> RenderAsync(
		ArticleRevision Revision,
		int SiteId,
		string Culture,
		string EditUrl,
		CancellationToken CancellationToken, int CategoryPage = 1, bool IncludeHeadingAnchors = true)
	{
		MarkdownPipeline Pipeline = MarkdownPipelineFactory.GetPipeline();
		MarkdownDocument Document = Markdown.Parse(Revision.Text, Pipeline);

		ShortDescriptionExtension.Enrich(Document);
		EyebrowExtension.Enrich(Document);
		SubtitleExtension.Enrich(Document);
		SourceExtension.Enrich(Document);
		InfoboxExtension.Enrich(Document, InfoboxSchemas, SiteId, Culture);
		await CategoryMembersExtension.EnrichAsync(Document, Context, Revision, SiteId, Culture, CategoryPage, CancellationToken);
		await ImageExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		await VideoExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		await HeaderImageExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		await CoverGridExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		await CoverCarouselExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		await IssueNavigationExtension.EnrichAsync(Document, Pipeline, Context, Revision, SiteId, Culture, CancellationToken);
		await IssuePagesExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		await DownloadsBoxExtension.EnrichAsync(Document, Context, SiteId, CancellationToken);
		await RedirectExtension.EnrichAsync(Document, Context, SiteId, Culture, CancellationToken);
		SiteInfo? CurrentSite = SiteConfiguration.Value.Sites.FirstOrDefault(Site => Site.SiteId == SiteId);
		string SiteName = CurrentSite?.SiteName ?? string.Empty;
		StubExtension.Enrich(Document, SiteName, EditUrl);

		IReadOnlyList<Category> Categories = CategoryExtension.GetCategories(Document);

		FootnoteExtension.ReprocessFootnotes(Document, Pipeline);
		CitationExtension.ReprocessCitations(Document);
		PullQuoteExtension.PromoteBlocks(Document);
		BoxSources.Attach(Document);
		if (IncludeHeadingAnchors)
		{
			HeadingAnchorExtension.Enrich(Document);
		}

		string? FileSourceUrl = Document.GetData(SourceExtension.UrlKey) as string;
		bool IsCurrentArticle = Revision.Type == ArticleType.Article && Revision.IsCurrent;
		PublicationFacts? Publication = SiteId == MagazediaIdentity.SiteId && Revision.Type == ArticleType.Article
			? PublicationFacts.Extract(Document) : null;

		List<DownloadUrl> IssueDownloads = IsCurrentArticle && Publication?.IsIssue == true
			? [.. Document.Descendants<DownloadsBoxBlock>().Select(b => b.CachedDownload).OfType<DownloadUrl>()]
			: [];

		(string Anchor, int Count)? IssueGrid = IsCurrentArticle && Publication is { IsIssue: false } && IncludeHeadingAnchors
			? CoverGridExtension.PrepareNavigation(Document) : null;
		return new RenderedArticle
		{
			IssueGrid = IssueGrid,
			CategoryPageCount = Revision.Type == ArticleType.Category
				? Document.Descendants<CategoryMembersBlock>().Select(x => x.PageCount).DefaultIfEmpty(1).Max()
				: 1,
			Html = ArticleTypography.Apply(CleanupAndStyleArticle(RenderHtml(Document, Pipeline)), Culture),
			Categories = Categories,
			HeaderImage = Document.GetData(HeaderImageExtension.DocumentKey) as string,
			HeaderImageSrcSet = Document.GetData(HeaderImageExtension.SrcSetDocumentKey) as string,
			HeaderImageFocus = Document.GetData(HeaderImageExtension.FocusDocumentKey) as string,
			HeaderImageAltText = Document.GetData(HeaderImageExtension.AltTextDocumentKey) as string,
			HeaderImageFileDescription = Document.GetData(HeaderImageExtension.FileDescriptionDocumentKey) as string,
			Publication = Publication,
			HasIssueDownload = IssueDownloads.Count > 0,
			IssueDownloadFormats = [.. IssueDownloads.Select(DownloadsBoxExtension.FileFormat).Where(f => f.Length > 0).Distinct()],
			ShareLead = IsCurrentArticle ? Publication?.Lead ?? PublicationFacts.ExtractLead(Document) : null,
			ShareCover = IsCurrentArticle ? Publication?.Cover ?? PublicationFacts.ExtractCover(Document) : null,
			TitleSuffix = Document.OfType<TitleSuffixBlock>().FirstOrDefault()?.Value,
			MetaDescription = Document.GetData(ShortDescriptionExtension.DocumentKey) as string,
			EyebrowLabel = Document.GetData(EyebrowExtension.DocumentKey) as string,
			Eyebrow = Document.GetData(EyebrowExtension.TypeDocumentKey) as EyebrowType?,
			SubtitleText = Document.GetData(SubtitleExtension.DocumentKey) is string Subtitle
				? ArticleTypography.ApplyToPlainText(Subtitle, Culture)
				: null,
			FileSourceText = Document.GetData(SourceExtension.TextKey) as string,
			FileSourceUrl = FileSourceUrl,
			IsFileSourceApprovedDomain = FileSourceUrl is not null
				&& LinkDomainHelper.IsApprovedDomain(FileSourceUrl, MarkdownPipelineFactory.TrustedDomains)
		};
	}

	/// <summary>
	/// Renders a parsed markdown document to HTML.
	/// </summary>
	/// <param name="Document">The parsed markdown document.</param>
	/// <param name="Pipeline">The markdown pipeline used to parse the document.</param>
	/// <returns>The rendered HTML.</returns>
	private static string RenderHtml(MarkdownDocument Document, MarkdownPipeline Pipeline)
	{
		StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Pipeline.Setup(Renderer);
		Renderer.Render(Document);
		Writer.Flush();

		return Writer.ToString();
	}

	/// <summary>
	/// Cleans up and styles the article HTML content.
	/// </summary>
	/// <param name="Html">The rendered HTML content.</param>
	/// <returns>The cleaned and styled HTML.</returns>
	private static string CleanupAndStyleArticle(string Html)
	{
		Html = Regex.Replace(
			Html,
			@"<p>\s*</p>",
			string.Empty,
			RegexOptions.IgnoreCase);

		int LastParagraphClose = Html.LastIndexOf("</p>", StringComparison.OrdinalIgnoreCase);
		if (LastParagraphClose < 0)
		{
			return Html;
		}

		int SearchStart = LastParagraphClose - 1;
		while (SearchStart >= 0)
		{
			char c = Html[SearchStart];
			if (c == '.')
			{
				return string.Concat(
					Html.AsSpan(0, SearchStart),
					"<span class=\"article-end-mark\">.</span>",
					Html.AsSpan(SearchStart + 1));
			}

			if (char.IsLetterOrDigit(c) || c == '"' || c == '\'' || c == ')' || c == ']')
			{
				break;
			}

			SearchStart--;
		}

		return Html;
	}
}
