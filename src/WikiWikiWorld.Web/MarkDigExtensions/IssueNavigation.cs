using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Renders editor-selected links between issues, including across a publication name change.</summary>
internal sealed partial class IssueNavigationExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline) => Pipeline.BlockParsers.AddIfNotAlready<IssueNavigationParser>();

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer Html && !Html.ObjectRenderers.Any(Item => Item is IssueNavigationRenderer))
		{
			Html.ObjectRenderers.Add(new IssueNavigationRenderer());
		}
	}

	/// <summary>Resolves the authored neighbors and their first cover references in the source article's edition.</summary>
	/// <param name="Document">The source article's parsed Markdown.</param>
	/// <param name="Pipeline">The article pipeline used to recognize issue metadata and cover references in target Markdown.</param>
	/// <param name="Context">The database context used for read-only lookups.</param>
	/// <param name="Revision">The article containing the directive, used to reject self-links even after a rename.</param>
	/// <param name="SiteId">The source site's identifier.</param>
	/// <param name="Culture">The source edition's culture.</param>
	/// <param name="CancellationToken">Cancels database work if the caller stops waiting.</param>
	/// <returns>A task that completes when the first navigation block has the links it can render.</returns>
	internal static async Task EnrichAsync(MarkdownDocument Document, MarkdownPipeline Pipeline, WikiWikiWorldDbContext Context,
		ArticleRevision Revision, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		IssueNavigationBlock? Block = Document.OfType<IssueNavigationBlock>().FirstOrDefault();
		if (Block is null || Revision.Type != ArticleType.Article || !IsIssue(Document)) return;

		Dictionary<string, CoverArticleLookup.Article> Articles = await FindArticlesAsync(Block, Context, SiteId, Culture, CancellationToken);

		Dictionary<Guid, string?> IssueCovers = [];
		foreach (CoverArticleLookup.Article Article in Articles.Values.DistinctBy(Article => Article.Id))
		{
			if (Article.Id == Revision.CanonicalArticleId || ParseIssue(Article, Pipeline) is not { } Target) continue;

			CoverCarouselBlock? Carousel = Target.OfType<CoverCarouselBlock>().FirstOrDefault();
			string? CoverSlug = Carousel is null ? null
				: CoverCarouselExtension.ParseEntries(Carousel.RawContent.ToString()).FirstOrDefault()?.Slug;
			IssueCovers.Add(Article.Id, CoverSlug);
		}

		HashSet<string> CoverSlugs = [with(StringComparer.OrdinalIgnoreCase), .. IssueCovers.Values.OfType<string>()];
		Dictionary<string, CoverArticleLookup.Cover> Covers =
			await CoverArticleLookup.FindCoversAsync(Context, SiteId, Culture, CoverSlugs, CancellationToken);
		Block.Previous = Resolve(Block.PreviousSlug);
		Block.Next = Resolve(Block.NextSlug);
		if (Block.Previous is not null && Block.Previous.Path.Equals(Block.Next?.Path, StringComparison.Ordinal))
			Block.Next = null;

		// A verified issue still gets a link when its primary cover is unavailable.
		IssueNavigationLink? Resolve(string? Slug)
		{
			if (Slug is null || !Articles.TryGetValue(Slug, out CoverArticleLookup.Article? Article) ||
				!IssueCovers.TryGetValue(Article.Id, out string? CoverSlug))
			{
				return null;
			}
			CoverArticleLookup.Image? Image = CoverSlug is null ? null : Covers.GetValueOrDefault(CoverSlug)?.Image;
			return new IssueNavigationLink(ArticleUrlHelper.BuildArticlePath(Article.Slug, Article.Type), Article.Title, Image);
		}
	}

	/// <summary>Resolves no more than two authored references using the same lookup for rendering and save warnings.</summary>
	/// <param name="Block">The first navigation block in the article.</param>
	/// <param name="Context">The database context for article revisions.</param>
	/// <param name="SiteId">The source site's identifier.</param>
	/// <param name="Culture">The source article's language edition.</param>
	/// <param name="CancellationToken">Cancels database work if the caller stops waiting.</param>
	/// <returns>Active articles by authored slug, including articles found through former slugs.</returns>
	private static Task<Dictionary<string, CoverArticleLookup.Article>> FindArticlesAsync(IssueNavigationBlock Block,
		WikiWikiWorldDbContext Context, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		HashSet<string> Slugs = new(StringComparer.OrdinalIgnoreCase);
		if (Block.PreviousSlug is { } PreviousSlug) Slugs.Add(PreviousSlug);
		if (Block.NextSlug is { } NextSlug) Slugs.Add(NextSlug);
		return CoverArticleLookup.FindArticlesAsync(Context, SiteId, Culture, Slugs, CancellationToken);
	}

	/// <summary>Parses a target so only ordinary articles with usable slugs and issue metadata can be linked.</summary>
	/// <param name="Article">The resolved target's current revision.</param>
	/// <param name="Pipeline">The article pipeline used to recognize issue metadata.</param>
	/// <returns>The parsed issue article or null for an unusable target.</returns>
	private static MarkdownDocument? ParseIssue(CoverArticleLookup.Article Article, MarkdownPipeline Pipeline)
	{
		if (Article.Type != ArticleType.Article || !IssueNavigationParser.IsIssueSlug(Article.Slug)) return null;
		MarkdownDocument Target = Markdown.Parse(Article.Text, Pipeline);
		return IsIssue(Target) ? Target : null;
	}

	/// <summary>Recognizes issue metadata at article level, including legacy stubs with only an issue infobox.</summary>
	/// <param name="Document">The parsed article, which may contain other directives in examples or quotes.</param>
	/// <returns>Whether the article identifies its subject as an issue.</returns>
	private static bool IsIssue(MarkdownDocument Document)
	{
		EyebrowBlock? Eyebrow = Document.OfType<EyebrowBlock>().FirstOrDefault(Block => !Block.IsMalformed);
		InfoboxBlock? PublicationBox = Document.OfType<InfoboxBlock>().FirstOrDefault(Box => Box.ClosingPosition >= 0 &&
			(string.Equals(Box.TypeName, "Publication", StringComparison.OrdinalIgnoreCase) ||
			 string.Equals(Box.TypeName, "PublicationIssue", StringComparison.OrdinalIgnoreCase)));
		if (Eyebrow is not null && !EyebrowExtension.IsPublicationIssue(Eyebrow.Type)) return false;
		return PublicationBox is not null
			? string.Equals(PublicationBox.TypeName, "PublicationIssue", StringComparison.OrdinalIgnoreCase)
			: Eyebrow is not null;
	}
}

/// <summary>A resolved issue link with the canonical article title and optional front cover.</summary>
/// <param name="Path">The current root-relative article URL.</param>
/// <param name="Title">The full article title, including publication name.</param>
/// <param name="Cover">The front cover details, if available.</param>
internal sealed record IssueNavigationLink(string Path, string Title, CoverArticleLookup.Image? Cover);

/// <summary>Holds the editor's selections and the links prepared for rendering.</summary>
/// <param name="Parser">The parser that recognized this directive.</param>
internal sealed class IssueNavigationBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>Gets or sets the preceding issue reference to resolve.</summary>
	internal string? PreviousSlug { get; set; }

	/// <summary>Gets or sets the following issue reference to resolve.</summary>
	internal string? NextSlug { get; set; }

	/// <summary>Gets syntax problems observed while parsing this directive's properties.</summary>
	internal List<string> Problems { get; } = [];

	/// <summary>Gets or sets the verified preceding issue link.</summary>
	internal IssueNavigationLink? Previous { get; set; }

	/// <summary>Gets or sets the verified following issue link.</summary>
	internal IssueNavigationLink? Next { get; set; }
}

/// <summary>Reads a standalone, single-line issue navigation directive at document level.</summary>
internal sealed class IssueNavigationParser : BlockParser
{
	/// <summary>The exact directive name, shared with the save warning for literal uses.</summary>
	internal const string Marker = "{{IssueNavigation";

	/// <summary>Limits parser dispatch to an opening brace.</summary>
	public IssueNavigationParser() => OpeningCharacters = ['{'];

	/// <summary>Opens a standalone directive at document level, including directly after a list.</summary>
	/// <param name="Processor">The Markdown parser state for the current line.</param>
	/// <returns>The state indicating whether the directive consumed the line.</returns>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		StringSlice Line = Processor.Line;
		if (Processor.IsCodeIndent || !Line.Match(Marker)) return BlockState.None;

		// Markdig keeps ended list containers on its stack until a new block claims the line.
		ContainerBlock? Container = Processor.CurrentContainer;
		while (Container is { IsOpen: false } and (ListItemBlock or ListBlock))
		{
			Container = Container.Parent;
		}
		if (Container is not MarkdownDocument) return BlockState.None;

		string Tail = Line.ToString()[Marker.Length..];
		int End = DirectiveSyntax.FindClosingDelimiter(Tail, 0);
		if (End < 0 || (End > 0 && !char.IsWhiteSpace(Tail[0])) || !string.IsNullOrWhiteSpace(Tail[(End + 2)..]))
			return BlockState.None;

		IssueNavigationBlock Block = new(this) { Line = Processor.LineIndex, Column = Processor.Column };
		ReadProperties(Tail[..End], Block);
		Processor.NewBlocks.Push(Block);
		Processor.Line.Start = Line.End + 1;
		return BlockState.BreakDiscard;
	}

	/// <summary>Reads the two named properties, retaining a usable direction when another is invalid.</summary>
	/// <param name="Payload">The text between the directive name and its closing braces.</param>
	/// <param name="Block">The block that receives the usable slugs and syntax messages.</param>
	private static void ReadProperties(string Payload, IssueNavigationBlock Block)
	{
		if (string.IsNullOrWhiteSpace(Payload))
		{
			Block.Problems.Add("Specify Previous=, Next=, or both.");
			return;
		}

		HashSet<string> Seen = new(StringComparer.OrdinalIgnoreCase);
		foreach (string Property in DirectiveSyntax.SplitProperties(Payload))
		{
			int EqualsIndex = Property.IndexOf('=');
			string Key = EqualsIndex < 0 ? "" : Property[..EqualsIndex].Trim();
			bool IsPrevious = Key.Equals("Previous", StringComparison.OrdinalIgnoreCase);
			if (!IsPrevious && !Key.Equals("Next", StringComparison.OrdinalIgnoreCase))
			{
				Block.Problems.Add("Use Previous= and Next= as the property names, with |#| between them.");
				continue;
			}
			string Slug = Property[(EqualsIndex + 1)..].Trim();
			string? ValidSlug = Slug;
			if (!Seen.Add(Key))
			{
				Block.Problems.Add($"Specify {Key}= only once.");
				ValidSlug = null;
			}
			else if (!IsIssueSlug(Slug))
			{
				Block.Problems.Add($"Use a bare issue article slug for {Key}=.");
				ValidSlug = null;
			}
			if (IsPrevious) Block.PreviousSlug = ValidSlug;
			else Block.NextSlug = ValidSlug;
		}
	}

	/// <summary>Checks that the value is a usable article slug in one path segment.</summary>
	/// <param name="Slug">The supplied or resolved slug, which can include Unicode.</param>
	/// <returns>Whether the slug is safe to use in a root-relative issue link.</returns>
	internal static bool IsIssueSlug(string Slug) =>
		!string.IsNullOrWhiteSpace(Slug) && Slug is not ("." or "..") && !Slug.AsSpan().ContainsAny("/\\{}|=") &&
		!ArticleUrlHelper.ContainsUrlBreakingCharacter(Slug) && !Slug.Any(char.IsControl);
}

/// <summary>Writes a labeled navigation landmark with up to two native links.</summary>
internal sealed class IssueNavigationRenderer : HtmlObjectRenderer<IssueNavigationBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, IssueNavigationBlock Block)
	{
		if (Block.Previous is null && Block.Next is null) return;

		Renderer.EnsureLine();
		Renderer.Write("<nav class=\"issue-navigation\" id=\"issue-navigation\" aria-labelledby=\"issue-navigation-heading\">")
			.Write("<h2 id=\"issue-navigation-heading\">").WriteEscape(SharedResource.Text("Continue in this series")).Write("</h2>")
			.Write("<div class=\"issue-neighbors\">");
		if (Block.Previous is { } Previous) WriteLink(Renderer, Previous, IsNext: false);
		if (Block.Next is { } Next) WriteLink(Renderer, Next, IsNext: true);
		Renderer.WriteLine("</div></nav>");
	}

	/// <summary>Writes a single mat with its direction, full title and optional cover.</summary>
	/// <param name="Renderer">The article's HTML writer.</param>
	/// <param name="Link">The resolved article link and cover.</param>
	/// <param name="IsNext">Whether this link navigates forward in the issue sequence.</param>
	private static void WriteLink(HtmlRenderer Renderer, IssueNavigationLink Link, bool IsNext)
	{
		Renderer.Write("<a rel=\"").Write(IsNext ? "next" : "prev").Write("\" href=\"").WriteEscapeUrl(Link.Path).Write("\">");
		if (!IsNext && Link.Cover is { } PreviousCover) WriteCover(Renderer, PreviousCover);
		Renderer.Write("<span class=\"issue-copy\"><span class=\"issue-direction\">");
		if (!IsNext) Renderer.Write("<span aria-hidden=\"true\">←</span> ");
		Renderer.WriteEscape(SharedResource.Text(IsNext ? "Next issue" : "Previous issue"));
		if (IsNext) Renderer.Write(" <span aria-hidden=\"true\">→</span>");
		Renderer.Write("</span><span class=\"issue-title\">").WriteEscape(Link.Title).Write("</span></span>");
		if (IsNext && Link.Cover is { } NextCover) WriteCover(Renderer, NextCover);
		Renderer.Write("</a>");
	}

	/// <summary>Writes decorative cover artwork with its responsive sources and recorded dimensions.</summary>
	/// <param name="Renderer">The article's HTML writer.</param>
	/// <param name="Cover">The resolved local cover file.</param>
	private static void WriteCover(HtmlRenderer Renderer, CoverArticleLookup.Image Cover)
	{
		Renderer.Write("<span class=\"issue-cover\"><img src=\"").WriteEscapeUrl(Cover.Url)
			.Write("\" alt=\"\" loading=\"lazy\" decoding=\"async\"");
		if (Cover.SrcSet is not null)
		{
			Renderer.Write(" srcset=\"").WriteEscape(Cover.SrcSet).Write("\" sizes=\"auto, 9rem\"");
		}
		if (Cover is { WidthPixels: > 0, HeightPixels: > 0 })
		{
			Renderer.Write(" width=\"").Write(Cover.WidthPixels.Value.ToString(CultureInfo.InvariantCulture))
				.Write("\" height=\"").Write(Cover.HeightPixels.Value.ToString(CultureInfo.InvariantCulture)).Write("\"");
		}
		Renderer.Write("></span>");
	}
}
