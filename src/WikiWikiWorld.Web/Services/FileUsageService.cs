using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>The ways an article can use a File article, in the order the usage page lists them.</summary>
public enum FileUseKind
{
	/// <summary>A <c>{{HeaderImage file:…}}</c> banner.</summary>
	HeaderImage,

	/// <summary>A <c>CoverImage=</c> item in a <c>{{CoverCarousel}}</c>.</summary>
	CoverCarousel,

	/// <summary>An explicit <c>CoverImage=</c> on a <c>{{CoverGrid}}</c> tile.</summary>
	CoverGrid,

	/// <summary>A block or inline <c>{{Image file:…}}</c>.</summary>
	Image,

	/// <summary>A <c>{{Video file:…}}</c> player.</summary>
	Video,

	/// <summary>The sprite sheet behind an <c>{{IssuePages}}</c> block.</summary>
	IssuePages,

	/// <summary>A logo token in the article's display title.</summary>
	DisplayTitleLogo,

	/// <summary>A <c>{{Redirect file:…}}</c> that sends readers to the file.</summary>
	Redirect,

	/// <summary>An ordinary Markdown link to <c>file:…</c>.</summary>
	Link
}

/// <summary>One current article that uses a File article, with every way it does so.</summary>
/// <param name="Title">The article's title.</param>
/// <param name="Path">The article's canonical path.</param>
/// <param name="Kinds">The distinct ways the article uses the file, in <see cref="FileUseKind"/> order; never empty.</param>
public sealed record FileUsage(string Title, string Path, IReadOnlyList<FileUseKind> Kinds);

/// <summary>
/// Finds the current articles in one site and language that embed, show or link to a File article.
/// </summary>
/// <remarks>
/// <para>Candidates are narrowed in SQL to articles whose text or display title contains the file's slug, then each is
/// parsed with the full article pipeline, so code examples and look-alike text are not counted and every directive is
/// read by the same parser that renders it. The substring step assumes references are written in slug form, as every
/// live reference was when this was written (2026-12-13); a reference typed with capitals or spaces that the renderer
/// would still normalise is missed.</para>
/// <para>Only direct references are listed. A cover grid tile or home-grid card that shows an issue's cover because the
/// issue's own carousel names it is a use of the issue, not of the file, and is not reported here.</para>
/// </remarks>
/// <param name="Context">The request's database context.</param>
/// <param name="PipelineFactory">Supplies the full article pipeline used for parsing.</param>
public sealed class FileUsageService(WikiWikiWorldDbContext Context, IMarkdownPipelineFactory PipelineFactory)
{
	/// <summary>Lists the articles that use a File article.</summary>
	/// <param name="SiteId">The site whose articles are searched.</param>
	/// <param name="Culture">The language edition whose articles are searched.</param>
	/// <param name="FileSlug">The File article's slug, with or without its <c>file:</c> prefix.</param>
	/// <param name="CancellationToken">Stops the search when the request is abandoned.</param>
	/// <returns>The using articles ordered by title, or an empty list when nothing uses the file.</returns>
	public async Task<IReadOnlyList<FileUsage>> FindAsync(int SiteId, string Culture, string FileSlug,
		CancellationToken CancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(Culture);
		ArgumentException.ThrowIfNullOrWhiteSpace(FileSlug);
		string Slug = ArticleUrlHelper.NormalizeLookupSlug(FileSlug.Trim());

		var Candidates = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.DateDeleted == null
				&& (r.Text.Contains(Slug) || (r.DisplayTitle != null && r.DisplayTitle.Contains(Slug))))
			.Select(r => new { r.Title, r.UrlSlug, r.Type, r.Text, r.DisplayTitle })
			.ToListAsync(CancellationToken);

		MarkdownPipeline Pipeline = PipelineFactory.GetPipeline();
		List<FileUsage> Usages = [];
		foreach (var Candidate in Candidates)
		{
			// The file's own page mentions its slug but is not a use of it.
			if (Candidate.Type == ArticleType.File && Candidate.UrlSlug.Equals(Slug, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			SortedSet<FileUseKind> Kinds = FindKinds(Markdown.Parse(Candidate.Text, Pipeline), Slug);
			if (DisplayTitleHelper.ReferencesFileSlug(Candidate.DisplayTitle, Slug))
			{
				Kinds.Add(FileUseKind.DisplayTitleLogo);
			}
			if (Kinds.Count > 0)
			{
				Usages.Add(new(Candidate.Title, ArticleUrlHelper.BuildArticlePath(Candidate.UrlSlug, Candidate.Type), [.. Kinds]));
			}
		}

		return [.. Usages.OrderBy(static Usage => Usage.Title, StringComparer.CurrentCultureIgnoreCase)];
	}

	/// <summary>
	/// Reads every file reference in a parsed article and keeps the kinds that name <paramref name="Slug"/>, normalising
	/// each reference exactly as its renderer does.
	/// </summary>
	/// <param name="Document">The article parsed with the full pipeline and not enriched.</param>
	/// <param name="Slug">The bare File article slug.</param>
	/// <returns>The kinds of use found; empty when the article does not use the file.</returns>
	private static SortedSet<FileUseKind> FindKinds(MarkdownDocument Document, string Slug)
	{
		SortedSet<FileUseKind> Kinds = [];

		if (Document.Descendants<HeaderImageBlock>().Any(Block => Matches(StripAndSlugify(Block.UrlSlug), Slug)))
		{
			Kinds.Add(FileUseKind.HeaderImage);
		}

		if (Document.Descendants<CoverCarouselBlock>().Any(Block =>
			CoverCarouselExtension.ParseEntries(Block.RawContent.ToString()).Any(Entry => Matches(Entry.Slug, Slug))))
		{
			Kinds.Add(FileUseKind.CoverCarousel);
		}

		if (Document.Descendants<CoverGridBlock>().Any(Block =>
			CoverGridExtension.ReferencedCoverSlugs(Block).Any(Cover => Matches(Cover, Slug))))
		{
			Kinds.Add(FileUseKind.CoverGrid);
		}

		IEnumerable<IImageDirectiveNode> Images = Document.Descendants<ImageBlock>().Cast<IImageDirectiveNode>()
			.Concat(Document.Descendants<ImageInline>());
		if (Images.Any(Node => !string.IsNullOrWhiteSpace(Node.UrlSlug)
			&& Matches(ArticleUrlHelper.NormalizeLookupSlug(Node.UrlSlug.Trim()), Slug)))
		{
			Kinds.Add(FileUseKind.Image);
		}

		if (VideoExtension.ReferencedFileSlugs(Document).Any(Video => Matches(Video, Slug)))
		{
			Kinds.Add(FileUseKind.Video);
		}

		if (Document.Descendants<IssuePagesBlock>().Any(Block =>
			IssuePagesSyntax.Parse(Block.RawContent.ToString()).Slug is { } Sprite && Matches(Sprite, Slug)))
		{
			Kinds.Add(FileUseKind.IssuePages);
		}

		if (Document.Descendants<RedirectBlock>().Any(Block => Block.IsValid
			&& ArticleUrlHelper.HasFileNamespacePrefix(Block.RawTarget.Trim().TrimStart('/'))
			&& Matches(Block.TargetSlug, Slug)))
		{
			Kinds.Add(FileUseKind.Redirect);
		}

		if (Document.Descendants<LinkInline>().Any(Link => LinksToFile(Link.Url, Slug)))
		{
			Kinds.Add(FileUseKind.Link);
		}

		return Kinds;
	}

	/// <summary>
	/// Normalises a reference the way <c>{{HeaderImage}}</c> does: drop an optional <c>file:</c> prefix, then slugify.
	/// </summary>
	/// <param name="Reference">The authored reference.</param>
	/// <returns>The slug the renderer would look up.</returns>
	private static string StripAndSlugify(string Reference)
	{
		string Value = Reference.Trim();
		if (Value.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
		{
			Value = Value["file:".Length..];
		}
		return SlugHelper.GenerateSlug(Value);
	}

	/// <summary>Decides whether a Markdown link goes to the File article, ignoring a leading slash, query and fragment.</summary>
	/// <param name="Url">The link destination, if any.</param>
	/// <param name="Slug">The bare File article slug.</param>
	/// <returns><see langword="true"/> for <c>file:slug</c> or <c>/file:slug</c> with an optional query or fragment.</returns>
	private static bool LinksToFile(string? Url, string Slug)
	{
		if (string.IsNullOrWhiteSpace(Url)) return false;
		string Path = Url.Trim().TrimStart('/');
		int End = Path.IndexOfAny(['?', '#']);
		if (End >= 0) Path = Path[..End];
		return ArticleUrlHelper.HasFileNamespacePrefix(Path) && Matches(ArticleUrlHelper.NormalizeLookupSlug(Path), Slug);
	}

	/// <summary>Compares slugs the way article lookups do, ignoring case.</summary>
	/// <param name="Reference">The normalised reference.</param>
	/// <param name="Slug">The bare File article slug.</param>
	/// <returns><see langword="true"/> when both name the same article.</returns>
	private static bool Matches(string? Reference, string Slug) =>
		Reference is not null && Reference.Equals(Slug, StringComparison.OrdinalIgnoreCase);
}
