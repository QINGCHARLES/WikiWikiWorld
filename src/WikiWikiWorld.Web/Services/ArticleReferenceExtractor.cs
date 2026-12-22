using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Reads every page and file an article points at, for the stored references behind "What links here" and
/// "What uses this file".
/// </summary>
public static partial class ArticleReferenceExtractor
{
	/// <summary>Converts a slug to the form stored in <see cref="ArticleReference.TargetSlug"/>.</summary>
	/// <param name="Slug">A slug with or without its <c>file:</c> prefix.</param>
	/// <returns>The bare slug in invariant lowercase.</returns>
	public static string NormalizeTarget(string Slug) => ArticleUrlHelper.NormalizeLookupSlug(Slug.Trim()).ToLowerInvariant();

	/// <summary>Lists the distinct references in one article, normalizing each one as its renderer does.</summary>
	/// <param name="Text">The article's Markdown source.</param>
	/// <param name="DisplayTitle">The article's display title, whose logo tokens name files.</param>
	/// <param name="Pipeline">The full article pipeline, so directives are read by the parser that renders them.</param>
	/// <returns>Each target slug and kind once, in no particular order.</returns>
	public static HashSet<(string TargetSlug, ArticleReferenceKind Kind)> Extract(string Text, string? DisplayTitle, MarkdownPipeline Pipeline)
	{
		MarkdownDocument Document = Markdown.Parse(Text, Pipeline);
		HashSet<(string TargetSlug, ArticleReferenceKind Kind)> References = [];

		void Add(IEnumerable<string?> Slugs, ArticleReferenceKind Kind)
		{
			foreach (string? Slug in Slugs)
			{
				if (!string.IsNullOrWhiteSpace(Slug) && NormalizeTarget(Slug) is { Length: > 0 } Target)
					References.Add((Target, Kind));
			}
		}

		Add(Document.Descendants<HeaderImageBlock>().Select(static Block => StripAndSlugify(Block.UrlSlug)), ArticleReferenceKind.HeaderImage);
		Add(Document.Descendants<CoverCarouselBlock>()
			.SelectMany(static Block => CoverCarouselExtension.ParseEntries(Block.RawContent.ToString()))
			.Select(static Entry => Entry.Slug), ArticleReferenceKind.CoverCarousel);
		Add(Document.Descendants<CoverGridBlock>().SelectMany(CoverGridExtension.ReferencedCoverSlugs), ArticleReferenceKind.CoverGrid);
		Add(ImageExtension.ReferencedFileSlugs(Document), ArticleReferenceKind.Image);
		Add(VideoExtension.ReferencedFileSlugs(Document), ArticleReferenceKind.Video);
		Add(Document.Descendants<IssuePagesBlock>().Select(static Block => IssuePagesSyntax.Parse(Block.RawContent.ToString()).Slug), ArticleReferenceKind.IssuePages);
		Add(DisplayTitleHelper.ReferencedFileSlugs(DisplayTitle), ArticleReferenceKind.DisplayTitleLogo);
		Add(Document.Descendants<RedirectBlock>()
			.Where(static Block => Block.IsValid && ArticleUrlHelper.HasFileNamespacePrefix(Block.RawTarget.Trim().TrimStart('/')))
			.Select(static Block => Block.TargetSlug), ArticleReferenceKind.Redirect);
		Add(Document.Descendants<LinkInline>().Select(static Link => GetPath(Link.Url)).Where(ArticleUrlHelper.HasFileNamespacePrefix), ArticleReferenceKind.FileLink);

		foreach (Match Link in SourceLinkRegex().Matches(Text))
		{
			string? Path = GetPath(Link.Groups["target"].Value);
			if (Path is null || Path.Contains("://", StringComparison.Ordinal) || Path.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) continue;
			Add([Path], ArticleUrlHelper.HasFileNamespacePrefix(Path) ? ArticleReferenceKind.SourceFileLink : ArticleReferenceKind.SourceLink);
		}

		return References;
	}

	/// <summary>Reduces a link destination to the page it names, dropping leading slashes, the query and the fragment.</summary>
	/// <param name="Url">The authored link destination, if any.</param>
	/// <returns>The slug with any <c>file:</c> prefix, or <see langword="null"/> when the link names no page.</returns>
	private static string? GetPath(string? Url)
	{
		if (string.IsNullOrWhiteSpace(Url)) return null;
		string Path = Url.Trim().TrimStart('/');
		int End = Path.IndexOfAny(['?', '#']);
		if (End >= 0) Path = Path[..End];
		return Path.Length == 0 ? null : Path;
	}

	/// <summary>
	/// Normalizes a reference the way <c>{{HeaderImage}}</c> does: drop an optional <c>file:</c> prefix, then slugify.
	/// </summary>
	/// <param name="Reference">The authored reference.</param>
	/// <returns>The slug the renderer would look up.</returns>
	private static string StripAndSlugify(string Reference)
	{
		string Value = Reference.Trim();
		if (Value.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) Value = Value["file:".Length..];
		return SlugHelper.NormalizeReference(Value);
	}

	/// <summary>
	/// Matches the destination of a <c>](target)</c> or <c>](target "title")</c> link anywhere in raw text. Slugs contain
	/// no spaces or parentheses, so an external address with parentheses may be missed, which does not matter here.
	/// </summary>
	/// <returns>The generated expression, with the destination in the <c>target</c> group.</returns>
	[GeneratedRegex(@"\]\(\s*(?<target>[^()\s]+)(?:\s[^()\r\n]*)?\)", RegexOptions.CultureInvariant)]
	private static partial Regex SourceLinkRegex();
}
