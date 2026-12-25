using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// A single cover entry parsed from a <see cref="CoverCarouselBlock"/>.
/// </summary>
/// <param name="Slug">The normalized article slug of the cover file.</param>
/// <param name="AltText">Optional author-supplied alt text. When <see langword="null"/>, the renderer falls back to the article title.</param>
/// <param name="Caption">Optional author-supplied caption rendered beneath the cover image.</param>
public sealed record CoverCarouselEntry(string Slug, string? AltText, string? Caption);

/// <summary>
/// A resolved cover image ready for rendering.
/// </summary>
/// <param name="ImageUrl">The resolved file URL.</param>
/// <param name="AltText">The alt text to write into the <c>&lt;img&gt;</c> tag.</param>
/// <param name="Caption">Optional caption rendered beneath the cover image.</param>
/// <param name="FileArticlePath">The path of the cover's file article, which the rendered cover links to; null when the cover did not resolve.</param>
/// <param name="SrcSet">The <c>srcset</c> of smaller display sizes plus the original, or null when the cover has none.</param>
/// <param name="WidthPixels">The original's recorded width, or null when unknown.</param>
/// <param name="HeightPixels">The original's recorded height, or null when unknown.</param>
public sealed record CoverCarouselImage(string ImageUrl, string AltText, string? Caption, string? FileArticlePath = null, string? SrcSet = null,
	int? WidthPixels = null, int? HeightPixels = null);

/// <summary>
/// A block element representing a standalone cover carousel.
/// Each cover is one item, separated from the next by the item separator <c>|~|</c>.
/// Within an item, properties (<c>CoverImage=</c>, <c>AltText=</c>, <c>Caption=</c>)
/// are separated by the property separator <c>|#|</c>.
/// </summary>
/// <param name="Parser">The block parser.</param>
public sealed class CoverCarouselBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>
	/// Gets the raw content of the carousel block (collected between <c>{{CoverCarousel</c> and <c>}}</c>).
	/// </summary>
	public StringBuilder RawContent { get; } = new();

	/// <summary>
	/// Gets the ordered list of cover entries parsed from the block.
	/// </summary>
	public List<CoverCarouselEntry> Entries { get; } = [];

	/// <summary>
	/// Gets or sets the cached list of resolved cover images to display.
	/// </summary>
	public List<CoverCarouselImage> CachedCoverImages { get; set; } = [];
}

/// <summary>
/// Parses the <c>{{CoverCarousel ...}}</c> block syntax. Accepts either a single-line
/// form or a multi-line form terminated by <c>}}</c>.
/// </summary>
public sealed class CoverCarouselBlockParser : BlockParser
{
	/// <summary>The opening directive name, also used to skip reference checks on articles without carousels.</summary>
	internal const string MarkerStart = "{{CoverCarousel";
	private const string MarkerEnd = "}}";

	/// <summary>
	/// Initializes a new instance of the <see cref="CoverCarouselBlockParser"/> class.
	/// </summary>
	public CoverCarouselBlockParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		StringSlice Slice = Processor.Line;
		if (Processor.IsCodeIndent || !Slice.Match(MarkerStart))
		{
			return BlockState.None;
		}

		int Start = Slice.Start + MarkerStart.Length;
		if (Start <= Slice.End && !char.IsWhiteSpace(Slice.Text[Start]) &&
			!Slice.Text.AsSpan(Start).StartsWith(MarkerEnd, StringComparison.Ordinal))
		{
			return BlockState.None;
		}

		CoverCarouselBlock CarouselBlock = new(this)
		{
			Line = Processor.LineIndex,
			Column = Processor.Column
		};

		Slice.Start = Start;
		string Remaining = Slice.ToString();
		if (!string.IsNullOrWhiteSpace(Remaining))
		{
			int EndPos = Remaining.IndexOf(MarkerEnd, StringComparison.Ordinal);
			if (EndPos != -1)
			{
				CarouselBlock.RawContent.AppendLine(Remaining[..EndPos]);
				Processor.NewBlocks.Push(CarouselBlock);
				return BlockState.BreakDiscard;
			}
			CarouselBlock.RawContent.AppendLine(Remaining);
		}

		Processor.NewBlocks.Push(CarouselBlock);
		return BlockState.ContinueDiscard;
	}

	/// <inheritdoc/>
	public override BlockState TryContinue(BlockProcessor Processor, Block CurrentBlock)
	{
		StringSlice Slice = Processor.Line;
		string Line = Slice.ToString();
		int EndPos = Line.IndexOf(MarkerEnd, StringComparison.Ordinal);
		CoverCarouselBlock CarouselBlock = CurrentBlock as CoverCarouselBlock ?? throw new InvalidOperationException("Block is not a CoverCarouselBlock.");

		if (EndPos != -1)
		{
			CarouselBlock.RawContent.AppendLine(Line[..EndPos]);
			return BlockState.BreakDiscard;
		}
		CarouselBlock.RawContent.AppendLine(Line);
		return BlockState.ContinueDiscard;
	}
}

/// <summary>
/// Renders the <see cref="CoverCarouselBlock"/> as an <c>&lt;aside&gt;</c> containing
/// the cover image(s) and a page-position dots row.
/// </summary>
public sealed class CoverCarouselBlockRenderer : HtmlObjectRenderer<CoverCarouselBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, CoverCarouselBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		if (Block.CachedCoverImages.Count == 0)
		{
			return;
		}

		if (Block.CachedCoverImages.Count == 1)
		{
			CoverCarouselImage Cover = Block.CachedCoverImages[0];
			Renderer.Write("<aside class=\"cover-carousel single\">");
			Renderer.Write("<figure>");
			WriteCover(Renderer, Cover);
			WriteCaption(Renderer, Cover.Caption);
			Renderer.Write("</figure>");
			Renderer.Write("</aside>");
			return;
		}

		RenderCarousel(Renderer, Block.CachedCoverImages);
	}

	/// <summary>
	/// Writes one cover image, wrapped in a link to its file article when the cover resolved, so a click or tap opens
	/// the file page. The link holds only the image: the carousel's arrow and dot buttons stay separate controls.
	/// </summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Cover">The resolved cover.</param>
	private static void WriteCover(HtmlRenderer Renderer, CoverCarouselImage Cover)
	{
		if (Cover.FileArticlePath is not null)
			Renderer.Write("<a href=\"").WriteEscapeUrl(Cover.FileArticlePath).Write("\">");
		Renderer.Write("<img src=\"")
			.WriteEscapeUrl(Cover.ImageUrl)
			.Write("\"");
		if (Cover.SrcSet is not null)
		{
			// Covers fill an aside card at most 22rem wide, or the whole column on narrow screens.
			Renderer.Write(" srcset=\"").WriteEscape(Cover.SrcSet).Write("\" sizes=\"(max-width: 24rem) 100vw, 22rem\"");
		}
		if (Cover is { WidthPixels: > 0, HeightPixels: > 0 })
		{
			// The stylesheet sets the shown size; these give the browser the shape, so the page does not jump on load.
			Renderer.Write(" width=\"").Write(Cover.WidthPixels.Value.ToString(CultureInfo.InvariantCulture))
				.Write("\" height=\"").Write(Cover.HeightPixels.Value.ToString(CultureInfo.InvariantCulture)).Write("\"");
		}
		Renderer.Write(" alt=\"")
			.WriteEscape(Cover.AltText)
			.Write("\">");
		if (Cover.FileArticlePath is not null)
			Renderer.Write("</a>");
	}

	/// <summary>
	/// Writes an HTML-escaped caption beneath a cover when one is supplied.
	/// </summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Caption">The optional plain-text caption.</param>
	private static void WriteCaption(HtmlRenderer Renderer, string? Caption)
	{
		if (string.IsNullOrWhiteSpace(Caption))
		{
			return;
		}

		Renderer.Write("<figcaption class=\"cover-caption\">")
			.WriteEscape(Caption)
			.Write("</figcaption>");
	}

	/// <summary>
	/// Renders an image carousel using CSS Scroll Snap with chevrons inside CSS-drawn glass buttons,
	/// optional per-slide captions, and a row of page-position dots below.
	/// </summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Images">The list of images with URL, alt text, and optional captions.</param>
	private static void RenderCarousel(HtmlRenderer Renderer, List<CoverCarouselImage> Images)
	{
		int ImageCount = Images.Count;

		Renderer.Write("<aside class=\"cover-carousel carousel\">");
		Renderer.Write("<div class=\"slides\">");

		for (int i = 0; i < ImageCount; i++)
		{
			CoverCarouselImage Img = Images[i];

			Renderer.Write("<figure class=\"slide\">");
			Renderer.Write("<div class=\"slide-media\">");
			WriteCover(Renderer, Img);

			if (i > 0)
			{
				Renderer.Write("<button type=\"button\" class=\"nav prev\" aria-label=\"").WriteEscape(SharedResource.Text("Previous image")).Write("\" data-dir=\"-1\">");
				Renderer.Write("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M13 15l-3 -3l3 -3\" /></svg>");
				Renderer.Write("</button>");
			}

			if (i < ImageCount - 1)
			{
				Renderer.Write("<button type=\"button\" class=\"nav next\" aria-label=\"").WriteEscape(SharedResource.Text("Next image")).Write("\" data-dir=\"1\">");
				Renderer.Write("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M11 9l3 3l-3 3\" /></svg>");
				Renderer.Write("</button>");
			}

			Renderer.Write("</div>");
			WriteCaption(Renderer, Img.Caption);
			Renderer.Write("</figure>");
		}

		Renderer.Write("</div>");

		Renderer.Write("<div class=\"dots\">");
		for (int i = 0; i < ImageCount; i++)
		{
			string ActiveClass = i == 0 ? " active" : "";
			Renderer.Write($"<button type=\"button\" class=\"dot{ActiveClass}\" data-index=\"{i}\" aria-label=\"").WriteEscape(SharedResource.Format("Go to image {0}", i + 1)).Write("\"></button>");
		}
		Renderer.Write("</div>");

		Renderer.Write("</aside>");
	}
}

/// <summary>
/// A Markdig extension that adds support for standalone cover carousels via <c>{{CoverCarousel ...}}</c>.
/// Uses <c>CoverImage=slug</c> entries separated by <c>|~|</c>
/// to keep cover images separate from publication facts.
/// </summary>
public sealed partial class CoverCarouselExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.BlockParsers.Contains<CoverCarouselBlockParser>())
		{
			Pipeline.BlockParsers.Insert(0, new CoverCarouselBlockParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer HtmlRenderer &&
			!HtmlRenderer.ObjectRenderers.Any(R => R is CoverCarouselBlockRenderer))
		{
			HtmlRenderer.ObjectRenderers.Add(new CoverCarouselBlockRenderer());
		}
	}

	/// <summary>
	/// Parses a carousel's raw content into its cover entries, in order. Items are separated by <c>|~|</c> and
	/// properties by <c>|#|</c>; an item without a usable <c>CoverImage</c> is skipped, and a <c>file:</c> prefix on the
	/// slug is dropped.
	/// </summary>
	/// <param name="Raw">The text collected between <c>{{CoverCarousel</c> and <c>}}</c>.</param>
	/// <returns>One entry per cover with a slug; empty when there are none.</returns>
	public static List<CoverCarouselEntry> ParseEntries(string Raw)
	{
		List<CoverCarouselEntry> Entries = [];
		foreach (string Item in Raw.Split("|~|", StringSplitOptions.RemoveEmptyEntries))
		{
			string? Slug = null;
			string? AltText = null;
			string? Caption = null;

			foreach (string Property in DirectiveSyntax.SplitProperties(Item))
			{
				string Trimmed = Property.Trim();
				if (string.IsNullOrEmpty(Trimmed)) continue;

				int EqPos = Trimmed.IndexOf('=');
				if (EqPos <= 0) continue;

				string Key = Trimmed[..EqPos].Trim();
				string Value = Trimmed[(EqPos + 1)..].Trim();

				if (Key.Equals("CoverImage", StringComparison.OrdinalIgnoreCase))
				{
					string RawSlug = Value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? Value["file:".Length..] : Value;
					string NormalizedSlug = SlugHelper.NormalizeReference(RawSlug);
					if (!string.IsNullOrEmpty(NormalizedSlug)) Slug = NormalizedSlug;
				}
				else if (Key.Equals("AltText", StringComparison.OrdinalIgnoreCase))
				{
					if (Value.Length > 0) AltText = Value;
				}
				else if (Key.Equals("Caption", StringComparison.OrdinalIgnoreCase))
				{
					if (Value.Length > 0) Caption = Value;
				}
			}

			if (Slug is not null) Entries.Add(new CoverCarouselEntry(Slug, AltText, Caption));
		}
		return Entries;
	}

	/// <summary>The property names <see cref="ParseEntries"/> reads; any other is ignored when the carousel renders.</summary>
	private static readonly string[] KnownProperties = ["CoverImage", "AltText", "Caption"];

	/// <summary>Matches a <c>CoverImage=</c> key at the start of a line or after a <c>|#|</c>.</summary>
	[GeneratedRegex(@"(?:^|\|#\|)[ \t]*CoverImage[ \t]*=", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
	private static partial Regex CoverImageKeyRegex();

	/// <summary>
	/// Lists save warnings for the document's cover carousels: a separator other than <c>|~|</c> and <c>|#|</c> (such as
	/// <c>|@|</c>), or an item holding more than one <c>CoverImage=</c>, either of which merges covers into one item that
	/// shows one image with another cover's caption and no arrows; a property name the carousel does not read (such as
	/// <c>Cover=</c> for <c>CoverImage=</c>), which is silently ignored and can leave the carousel without its cover; and a
	/// cover with no <c>AltText</c>, which leaves screen readers and search engines only the file's title in place of a
	/// description of what the cover shows.
	/// </summary>
	/// <param name="Document">The parsed article.</param>
	/// <returns>One message per stray separator, merged item, unrecognised property and cover without alt text, with the
	/// carousel's line number; empty when there are none.</returns>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);
		List<string> Warnings = [];
		foreach (CoverCarouselBlock Block in Document.Descendants<CoverCarouselBlock>())
		{
			string Raw = Block.RawContent.ToString();
			foreach (string Separator in DirectiveSyntax.FindStraySeparators(Raw))
			{
				Warnings.Add($"Line {Block.Line + 1}: {{{{CoverCarousel}}}} uses {Separator}, which is not a separator, so the covers "
					+ "around it merge into one. Put a line holding only |~| between covers, and |#| between one cover's properties.");
			}

			foreach (string Item in Raw.Split("|~|", StringSplitOptions.RemoveEmptyEntries))
			{
				int CoverImageCount = CoverImageKeyRegex().Count(Item);
				if (CoverImageCount > 1)
				{
					Warnings.Add($"Line {Block.Line + 1}: {CoverImageCount} covers in {{{{CoverCarousel}}}} have no |~| between them, so they "
						+ "show as one image with another cover's caption and no arrows. A line break does not separate covers: put a "
						+ "line holding only |~| before each CoverImage= after the first.");
				}

				foreach (string Property in DirectiveSyntax.SplitProperties(Item))
				{
					int EqPos = Property.IndexOf('=');
					if (EqPos <= 0) continue;
					string Key = Property[..EqPos].Trim();
					if (Key.Length == 0 || KnownProperties.Contains(Key, StringComparer.OrdinalIgnoreCase)) continue;
					Warnings.Add($"Line {Block.Line + 1}: {{{{CoverCarousel}}}} does not recognise {Key}=, so it is ignored. "
						+ "Each cover needs CoverImage=file:<slug>, with AltText=… and an optional Caption=….");
				}
			}

			foreach (CoverCarouselEntry Entry in ParseEntries(Raw))
			{
				if (Entry.AltText is null)
				{
					Warnings.Add($"Line {Block.Line + 1}: the cover file:{Entry.Slug} in {{{{CoverCarousel}}}} has no AltText. "
						+ "Add AltText=… describing what the cover shows (issue prompt, section 8).");
				}
			}
		}
		return Warnings;
	}

	/// <summary>Checks whether each authored cover can resolve to a current image in the saved article's edition.</summary>
	/// <param name="Text">The saved Markdown.</param>
	/// <param name="Context">The database context for article and image revisions.</param>
	/// <param name="Pipeline">The article pipeline, which keeps code examples out of the check.</param>
	/// <param name="SiteId">The source article's site.</param>
	/// <param name="Culture">The source article's language edition.</param>
	/// <param name="CancellationToken">Cancels the image lookup if the caller stops waiting.</param>
	/// <returns>One warning per unresolved slug in each carousel, or an empty list when every cover has an image.</returns>
	internal static async Task<IReadOnlyList<string>> FindUnresolvedReferencesAsync(string? Text, WikiWikiWorldDbContext Context,
		MarkdownPipeline Pipeline, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		if (Text is null || !Text.Contains(CoverCarouselBlockParser.MarkerStart, StringComparison.Ordinal)) return [];

		MarkdownDocument Document = Markdown.Parse(Text, Pipeline);
		(int Line, string Slug)[] References = [.. Document.Descendants<CoverCarouselBlock>()
			.SelectMany(Block => ParseEntries(Block.RawContent.ToString()).Select(Entry => (Block.Line, Entry.Slug)))
			.Distinct()];
		if (References.Length == 0) return [];

		HashSet<string> Slugs = [with(StringComparer.OrdinalIgnoreCase), .. References.Select(Reference => Reference.Slug)];
		List<string> Resolved = await CoverArticleLookup.CurrentFileArticles(Context, SiteId, Culture)
			.Where(Article => Slugs.Contains(Article.UrlSlug) && Context.FileRevisions.Any(File =>
				File.CanonicalFileId == Article.CanonicalFileId && File.IsCurrent == true &&
				File.DateDeleted == null && File.Type == FileType.Image2D))
			.Select(Article => Article.UrlSlug)
			.ToListAsync(CancellationToken);
		HashSet<string> ResolvedSlugs = [with(StringComparer.OrdinalIgnoreCase), .. Resolved];
		return [.. References.Where(Reference => !ResolvedSlugs.Contains(Reference.Slug))
			.Select(Reference => $"Line {Reference.Line + 1}: the cover file:{Reference.Slug} in {{{{CoverCarousel}}}} has no current image in this site and language. Check the File article's slug or upload its cover.")];
	}

	/// <summary>
	/// Asynchronously fetches cover images for all <see cref="CoverCarouselBlock"/> instances in the document.
	/// </summary>
	/// <param name="Document">The markdown document.</param>
	/// <param name="Context">The database context.</param>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context, int SiteId, string Culture, CancellationToken CancellationToken = default)
	{
		List<CoverCarouselBlock> CarouselBlocks = [.. Document.Descendants<CoverCarouselBlock>()];

		if (CarouselBlocks.Count == 0) return;

		List<string> AllCoverSlugs = [];

		foreach (CoverCarouselBlock Block in CarouselBlocks)
		{
			foreach (CoverCarouselEntry Entry in ParseEntries(Block.RawContent.ToString()))
			{
				Block.Entries.Add(Entry);
				AllCoverSlugs.Add(Entry.Slug);
			}
		}

		if (AllCoverSlugs.Count == 0) return;

		List<string> DistinctCoverSlugs = [.. AllCoverSlugs.Distinct(StringComparer.OrdinalIgnoreCase)];

		var Articles = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && DistinctCoverSlugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null)
			.Select(x => new { x.UrlSlug, x.Title, x.CanonicalFileId })
			.ToListAsync(CancellationToken);

		Dictionary<string, (string Title, Guid? CanonicalFileId)> ArticleLookup = Articles.ToDictionary(
			a => a.UrlSlug,
			a => (a.Title, a.CanonicalFileId),
			StringComparer.OrdinalIgnoreCase);

		List<Guid> FileIds = [.. Articles
			.Where(a => a.CanonicalFileId.HasValue)
			.Select(a => a.CanonicalFileId!.Value)
			.Distinct()];

		var Files = await Context.FileRevisions
			.AsNoTracking()
			.Where(f => FileIds.Contains(f.CanonicalFileId) && f.IsCurrent == true)
			.Select(f => new { f.CanonicalFileId, f.Id, f.Filename, f.ImageWidthPixels, f.ImageHeightPixels })
			.ToListAsync(CancellationToken);

		Dictionary<Guid, (int Id, string Filename, int? WidthPixels, int? HeightPixels)> FileLookup = Files.ToDictionary(
			f => f.CanonicalFileId,
			f => (f.Id, f.Filename, f.ImageWidthPixels, f.ImageHeightPixels));

		foreach (CoverCarouselBlock Block in CarouselBlocks)
		{
			foreach (CoverCarouselEntry Entry in Block.Entries)
			{
				if (ArticleLookup.TryGetValue(Entry.Slug, out (string Title, Guid? CanonicalFileId) Article) &&
					Article.CanonicalFileId.HasValue &&
					FileLookup.TryGetValue(Article.CanonicalFileId.Value, out (int Id, string Filename, int? WidthPixels, int? HeightPixels) File))
				{
					string ImageUrl = ImageUrlHelper.BuildImageUrl(SiteId, Article.CanonicalFileId.Value, File.Id, File.Filename);
					string AltText = Entry.AltText ?? Article.Title ?? SharedResource.Text("Cover");
					Block.CachedCoverImages.Add(new CoverCarouselImage(ImageUrl, AltText, Entry.Caption,
						ArticleUrlHelper.BuildArticlePath(Entry.Slug, ArticleType.File),
						ImageUrlHelper.BuildSrcSet(SiteId, Article.CanonicalFileId.Value, File.Id, File.Filename, File.WidthPixels),
						File.WidthPixels, File.HeightPixels));
				}
				else
				{
					string AltText = Entry.AltText ?? SharedResource.Text("Missing Image");
					Block.CachedCoverImages.Add(new CoverCarouselImage($"/sitefiles/{SiteId}/missing-image.png", AltText, Entry.Caption));
				}
			}
		}
	}
}
