using System.Text.RegularExpressions;
using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// A block element representing an ordered grid of issue covers and placeholders.
/// </summary>
/// <param name="Parser">The block parser used to create this block.</param>
public sealed class CoverGridBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>
	/// Gets the source rows with optional article slugs and named properties.
	/// </summary>
	public StringBuilder RawContent { get; } = new();

	/// <summary>
	/// Gets the tiles from enrichment. A missing image URL requests a placeholder and a missing path makes the tile static.
	/// </summary>
	public List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> CachedCoverImages { get; } = [];

	/// <summary>
	/// Gets the authored groups from enrichment, in order: each <c>Group=</c> line's label (null for tiles before the
	/// first one) and how many of <see cref="CachedCoverImages"/> it holds. Empty when the grid has no groups.
	/// </summary>
	public List<(string? Label, int TileCount)> Groups { get; } = [];
}

/// <summary>
/// Parses the <c>{{CoverGrid}}</c> block marker.
/// </summary>
public sealed class CoverGridBlockParser : BlockParser
{
	private const string MarkerStart = "{{CoverGrid";
	private const string MarkerEnd = "}}";

	/// <summary>
	/// Initializes a new instance of the <see cref="CoverGridBlockParser"/> class.
	/// </summary>
	public CoverGridBlockParser() => OpeningCharacters = ['{'];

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

		CoverGridBlock CoverBlock = new(this)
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
				CoverBlock.RawContent.AppendLine(Remaining[..EndPos]);
				Processor.NewBlocks.Push(CoverBlock);
				return BlockState.BreakDiscard;
			}
			CoverBlock.RawContent.AppendLine(Remaining);
		}

		Processor.NewBlocks.Push(CoverBlock);
		return BlockState.ContinueDiscard;
	}

	/// <inheritdoc/>
	public override BlockState TryContinue(BlockProcessor Processor, Block CurrentBlock)
	{
		StringSlice Slice = Processor.Line;
		string Line = Slice.ToString();
		int EndPos = Line.IndexOf(MarkerEnd, StringComparison.Ordinal);
		CoverGridBlock CoverBlock = CurrentBlock as CoverGridBlock ?? throw new InvalidOperationException("Block is not a CoverGridBlock.");

		if (EndPos != -1)
		{
			CoverBlock.RawContent.AppendLine(Line[..EndPos]);
			return BlockState.BreakDiscard;
		}
		CoverBlock.RawContent.AppendLine(Line);
		return BlockState.ContinueDiscard;
	}
}

/// <summary>
/// Renders a <see cref="CoverGridBlock"/> as a responsive grid of cover images and placeholders, split into labeled
/// groups when the source has <c>Group=</c> lines, and folded to a first row per group when the grid is long.
/// </summary>
public sealed class CoverGridRenderer : HtmlObjectRenderer<CoverGridBlock>
{
	/// <summary>A grid with more tiles than this folds each group to a row and a half behind a "Show all" toggle.</summary>
	public const int FoldAfterTiles = 40;

	/// <summary>
	/// The most columns a folded group's preview is drawn for. The stylesheet's container queries in
	/// <c>article.css</c> cover the same number of columns, so the two must change together.
	/// </summary>
	private const int MaxPeekColumns = 8;

	/// <summary>
	/// The rows of tiles a folded group's preview holds: the visible first row and the second row whose top the
	/// stylesheet shows fading out, so the reader can see there are more covers. Keep in step with <c>article.css</c>.
	/// </summary>
	private const int PeekRows = 2;

	/// <summary>The spaced hyphen that separates the publication name from the designation in an issue title.</summary>
	private const string TitlePartSeparator = " - ";

	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, CoverGridBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> Tiles = Block.CachedCoverImages;
		if (Tiles.Count == 0)
		{
			return;
		}

		string? SharedPrefix = FindSharedPublicationPrefix(Tiles);
		List<(string? Label, int TileCount)> Groups = Block.Groups.Sum(x => x.TileCount) == Tiles.Count && Block.Groups.Count > 0
			? Block.Groups
			: [(null, Tiles.Count)];
		bool Fold = Tiles.Count > FoldAfterTiles;
		if (!Fold && Groups is [(null, _)])
		{
			RenderTiles(Renderer, Tiles, SharedPrefix, IsPeek: false);
			return;
		}

		int Start = 0;
		foreach ((string? Label, int TileCount) in Groups)
		{
			List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> GroupTiles = Tiles.GetRange(Start, TileCount);
			Start += TileCount;
			RenderGroup(Renderer, Label, GroupTiles, SharedPrefix, Fold);
		}
	}

	/// <summary>
	/// Renders one group: its label, then either all of its tiles or, when folded, its preview (a first row and the
	/// faded top of a second) and a native disclosure that holds the whole group.
	/// </summary>
	/// <remarks>
	/// A folded group writes its first <see cref="MaxPeekColumns"/> * <see cref="PeekRows"/> tiles twice: once in the
	/// always-visible peek grid, whose extra tiles the stylesheet hides beyond two rows at the current width and whose
	/// second row it clips and fades, and once in the disclosure. The second row's tiles also let the stylesheet hide
	/// the toggle when the whole group already fits in one row. Opening the disclosure hides the peek grid, so no tile
	/// is shown twice, and hides the button too: the group stays open, as an issue's pages do, with no "Show less".
	/// </remarks>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Label">The authored group label, or null for an unlabeled group.</param>
	/// <param name="Tiles">The group's tiles in authored order.</param>
	/// <param name="SharedPrefix">The publication name to drop from every caption, or null to keep captions whole.</param>
	/// <param name="Fold">Whether the grid is long enough to fold.</param>
	private static void RenderGroup(HtmlRenderer Renderer, string? Label, List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> Tiles,
		string? SharedPrefix, bool Fold)
	{
		Renderer.Write("<div class=\"cover-grid-group\">");
		if (Label is not null)
		{
			Renderer.Write("<p class=\"cover-grid-group-label\">").WriteEscape(Label).Write("</p>");
		}

		if (!Fold)
		{
			RenderTiles(Renderer, Tiles, SharedPrefix, IsPeek: false);
		}
		else
		{
			RenderTiles(Renderer, Tiles.GetRange(0, Math.Min(Tiles.Count, MaxPeekColumns * PeekRows)), SharedPrefix, IsPeek: true);
			Renderer.Write("<details><summary class=\"button show-more\"><span>")
				.WriteEscape(SharedResource.Plural("CoverGrid.ShowAllIssues", Tiles.Count))
				.Write("</span><svg aria-hidden=\"true\"><use href=\"/icons.svg#ChevronDown\"></use></svg></summary>");
			RenderTiles(Renderer, Tiles, SharedPrefix, IsPeek: false);
			Renderer.Write("</details>");
		}

		Renderer.Write("</div>");
	}

	/// <summary>
	/// Finds the publication name that every tile's caption starts with, so the grid can show only the issue
	/// designations, such as <c>Autumn 2007</c> for <c>Intelligent Life - Autumn 2007</c>.
	/// </summary>
	/// <remarks>
	/// The name is the caption text before the first spaced hyphen, as in the house issue title
	/// <c>Publication - № N - Date</c>. It is dropped only when the grid has at least two tiles and every caption,
	/// including curated <c>Title=</c> captions and placeholders, starts with the same name followed by a designation.
	/// Image alternative text and tooltips keep the whole title.
	/// </remarks>
	/// <param name="Tiles">Every tile in the grid.</param>
	/// <returns>The shared name without the separator, or null when captions should be shown whole.</returns>
	private static string? FindSharedPublicationPrefix(List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> Tiles)
	{
		if (Tiles.Count < 2)
		{
			return null;
		}

		string? Prefix = null;
		foreach ((_, _, string Title, _) in Tiles)
		{
			int SeparatorIndex = Title.IndexOf(TitlePartSeparator, StringComparison.Ordinal);
			if (SeparatorIndex <= 0 || string.IsNullOrWhiteSpace(Title[(SeparatorIndex + TitlePartSeparator.Length)..]))
			{
				return null;
			}

			string TitlePrefix = Title[..SeparatorIndex];
			if (Prefix is null)
			{
				Prefix = TitlePrefix;
			}
			else if (!Prefix.Equals(TitlePrefix, StringComparison.Ordinal))
			{
				return null;
			}
		}
		return Prefix;
	}

	/// <summary>
	/// Renders a matted cover card for each entry, the home page's design with its caption written on the mat's bottom
	/// margin, and a link only when enrichment found a destination.
	/// </summary>
	/// <remarks>
	/// The caption's parts (the publication, then each issue identifier) are joined with a middle dot, and each issue
	/// identifier is kept on one line by the stylesheet, as on the home page's touch-screen inscription.
	/// </remarks>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="CoverImages">The ordered tiles with captions and optional media and navigation.</param>
	/// <param name="SharedPrefix">The publication name to drop from each visible caption, or null to keep it whole.</param>
	/// <param name="IsPeek">Whether this is a folded group's preview, marked with the <c>cover-grid-peek</c> class for the stylesheet.</param>
	private static void RenderTiles(HtmlRenderer Renderer, List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> CoverImages,
		string? SharedPrefix, bool IsPeek)
	{
		Renderer.Write(IsPeek ? "<div class=\"cover-grid cover-grid-peek\">" : "<div class=\"cover-grid\">");

		foreach ((string? ImageUrl, string? SrcSet, string Title, string? LinkPath) in CoverImages)
		{
			string Caption = SharedPrefix is null ? Title : Title[(SharedPrefix.Length + TitlePartSeparator.Length)..];
			if (LinkPath is not null)
			{
				Renderer.Write("<a href=\"").WriteEscapeUrl(LinkPath).Write("\">");
			}
			Renderer.Write("<figure class=\"cover-item\"><div class=\"cover-frame\">");
			if (ImageUrl is null)
			{
				Renderer.Write("<div class=\"cover-grid-placeholder\">")
					.WriteEscape(SharedResource.Text("Cover unavailable"))
					.Write("</div>");
			}
			else
			{
				Renderer.Write("<img src=\"").WriteEscapeUrl(ImageUrl).Write("\"");
				if (SrcSet is not null)
				{
					Renderer.Write(" srcset=\"").WriteEscape(SrcSet).Write("\" sizes=\"auto, (max-width: 30rem) 50vw, 13rem\"");
				}
				Renderer.Write(" loading=\"lazy\" decoding=\"async\" alt=\"")
					.WriteEscape(Title)
					.Write("\" title=\"")
					.WriteEscape(Title)
					.Write("\" />");
			}
			string[] Parts = Caption.Split(TitlePartSeparator);
			Renderer.Write("</div><figcaption class=\"cover-inscription\"><span>").WriteEscape(Parts[0]);
			foreach (string Part in Parts.AsSpan(1))
			{
				Renderer.Write(" · <span>").WriteEscape(Part).Write("</span>");
			}
			Renderer.Write("</span></figcaption></figure>");
			if (LinkPath is not null)
			{
				Renderer.Write("</a>");
			}
		}

		Renderer.Write("</div>");
	}
}

/// <summary>
/// A Markdig extension that adds support for displaying a grid of article covers.
/// </summary>
public sealed partial class CoverGridExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.BlockParsers.Contains<CoverGridBlockParser>())
		{
			Pipeline.BlockParsers.Insert(0, new CoverGridBlockParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer HtmlRenderer &&
			!HtmlRenderer.ObjectRenderers.Any(R => R is CoverGridRenderer))
		{
			HtmlRenderer.ObjectRenderers.Add(new CoverGridRenderer());
		}
	}

	/// <summary>
	/// Resolves issue and cover references in batches and preserves the authored order of tiles.
	/// </summary>
	/// <remarks>
	/// An issue slug that no current article holds is followed to the article it belonged to before a rename, as the
	/// article page's redirect does, so renaming an issue keeps its tile's caption, cover and link (to the new address).
	/// </remarks>
	/// <param name="Document">The markdown document to process.</param>
	/// <param name="Context">The database context (for fetching article and file info).</param>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="Culture">The current culture code.</param>
	/// <param name="CancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes when all cover grid tiles are ready to render.</returns>
	public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context, int SiteId, string Culture, CancellationToken CancellationToken = default)
	{
		List<(CoverGridBlock Block, List<CoverGridEntry> Entries, List<(string? Label, int TileCount)> Groups)> Grids =
			[.. Document.Descendants<CoverGridBlock>().Select(Block =>
			{
				(List<CoverGridEntry> Entries, List<(string? Label, int TileCount)> Groups) = ParseEntries(Block.RawContent.ToString());
				return (Block, Entries, Groups);
			})];
		List<CoverGridEntry> AllEntries = [.. Grids.SelectMany(Grid => Grid.Entries)];
		if (AllEntries.Count == 0) return;

		HashSet<string> ArticleSlugs = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> CoverSlugs = new(StringComparer.OrdinalIgnoreCase);
		foreach (CoverGridEntry Entry in AllEntries)
		{
			if (Entry.ArticleSlug is not null) ArticleSlugs.Add(Entry.ArticleSlug);
			if (Entry.CoverSlug is not null) CoverSlugs.Add(Entry.CoverSlug);
		}

		var Articles = await Context.ArticleRevisions.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && ArticleSlugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null)
			.Select(x => new { x.UrlSlug, x.Title, x.Text, x.Type })
			.ToListAsync(CancellationToken);
		var ArticleLookup = Articles.ToDictionary(x => x.UrlSlug, StringComparer.OrdinalIgnoreCase);

		// A slug no current article holds may belong to an article renamed since the grid was written: follow it to
		// that article's current revision, as the article page's redirect does, so the tile keeps its cover and link.
		HashSet<string> FormerSlugs = [with(StringComparer.OrdinalIgnoreCase), .. ArticleSlugs.Where(Slug => !ArticleLookup.ContainsKey(Slug))];
		if (FormerSlugs.Count > 0)
		{
			var FormerRevisions = await Context.ArticleRevisions.AsNoTracking()
				.Where(x => x.SiteId == SiteId && x.Culture == Culture && FormerSlugs.Contains(x.UrlSlug) && !x.IsCurrent && x.DateDeleted == null)
				.Select(x => new { x.UrlSlug, x.CanonicalArticleId, x.DateCreated })
				.ToListAsync(CancellationToken);
			Dictionary<string, Guid> FormerArticleIds = FormerRevisions
				.GroupBy(x => x.UrlSlug, StringComparer.OrdinalIgnoreCase)
				.ToDictionary(Group => Group.Key, Group => Group.MaxBy(x => x.DateCreated)!.CanonicalArticleId, StringComparer.OrdinalIgnoreCase);
			HashSet<Guid> RenamedIds = [.. FormerArticleIds.Values];
			var RenamedArticles = await Context.ArticleRevisions.AsNoTracking()
				.Where(x => x.SiteId == SiteId && x.Culture == Culture && RenamedIds.Contains(x.CanonicalArticleId) && x.IsCurrent && x.DateDeleted == null)
				.Select(x => new { x.CanonicalArticleId, Article = new { x.UrlSlug, x.Title, x.Text, x.Type } })
				.ToListAsync(CancellationToken);
			var RenamedLookup = RenamedArticles.ToDictionary(x => x.CanonicalArticleId, x => x.Article);
			foreach ((string FormerSlug, Guid ArticleId) in FormerArticleIds)
			{
				if (!RenamedLookup.TryGetValue(ArticleId, out var Renamed)) continue;
				ArticleLookup[FormerSlug] = Renamed;
				if (!Articles.Any(x => x.UrlSlug.Equals(Renamed.UrlSlug, StringComparison.OrdinalIgnoreCase))) Articles.Add(Renamed);
			}
		}

		Dictionary<string, string> ArticleCoverSlugs = new(StringComparer.OrdinalIgnoreCase);
		foreach (var Article in Articles)
		{
			string CoverSlug = SlugHelper.GenerateSlug(ArticleCoverReference.Extract(Article.Text) ?? "");
			if (CoverSlug.Length == 0) continue;
			ArticleCoverSlugs.Add(Article.UrlSlug, CoverSlug);
			CoverSlugs.Add(CoverSlug);
		}

		var CoverArticles = await Context.ArticleRevisions.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && x.Type == ArticleType.File &&
				CoverSlugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null && x.CanonicalFileId.HasValue)
			.Select(x => new { x.UrlSlug, x.Title, CanonicalFileId = x.CanonicalFileId!.Value })
			.ToListAsync(CancellationToken);
		var CoverLookup = CoverArticles.ToDictionary(x => x.UrlSlug, StringComparer.OrdinalIgnoreCase);
		HashSet<Guid> FileIds = [.. CoverArticles.Select(x => x.CanonicalFileId)];
		var Files = await Context.FileRevisions.AsNoTracking()
			.Where(x => FileIds.Contains(x.CanonicalFileId) && x.IsCurrent == true)
			.Select(x => new { x.CanonicalFileId, x.Id, x.Filename, x.ImageWidthPixels })
			.ToListAsync(CancellationToken);
		var FileLookup = Files.ToDictionary(x => x.CanonicalFileId);

		foreach ((CoverGridBlock Block, List<CoverGridEntry> Entries, List<(string? Label, int TileCount)> Groups) in Grids)
		{
			Block.CachedCoverImages.Clear();
			Block.Groups.Clear();
			Block.Groups.AddRange(Groups);
			foreach (CoverGridEntry Entry in Entries)
			{
				var Article = Entry.ArticleSlug is null ? null : ArticleLookup.GetValueOrDefault(Entry.ArticleSlug);
				string? CoverSlug = Entry.CoverSlug ??
					(Article is null ? null : ArticleCoverSlugs.GetValueOrDefault(Article.UrlSlug));
				var Cover = CoverSlug is null ? null : CoverLookup.GetValueOrDefault(CoverSlug);
				string? LinkPath = Article is null ? null : ArticleUrlHelper.BuildArticlePath(Article.UrlSlug, Article.Type);

				if (Cover is not null && FileLookup.TryGetValue(Cover.CanonicalFileId, out var File))
				{
					string FileUrl = ImageUrlHelper.BuildImageUrl(SiteId, File.CanonicalFileId, File.Id, File.Filename);
					string? SrcSet = ImageUrlHelper.BuildSrcSet(SiteId, File.CanonicalFileId, File.Id, File.Filename, File.ImageWidthPixels);
					string Caption = Entry.Title ?? Article?.Title ?? Cover.Title;
					LinkPath ??= ArticleUrlHelper.BuildArticlePath(Cover.UrlSlug, ArticleType.File);
					Block.CachedCoverImages.Add((FileUrl, SrcSet, Caption, LinkPath));
				}
				else
				{
					string Caption = Entry.Title ?? Article?.Title ?? Cover?.Title ??
						(Entry.ArticleSlug is null ? SharedResource.Text("Missing Image") : SharedResource.Text("Missing Article"));
					Block.CachedCoverImages.Add((null, null, Caption, LinkPath));
				}
			}
		}
	}

	/// <summary>
	/// Reads one entry per line, with a positional article slug followed by optional properties, and the
	/// <c>Group=</c> lines that divide the entries into labeled groups.
	/// </summary>
	/// <param name="Source">The cover grid contents without the opening and closing markers.</param>
	/// <returns>
	/// Non-empty entries in source order, and the groups that hold them: entries before the first <c>Group=</c> line
	/// form an unlabeled group, and a group with no entries is left out. Empty when the grid has no <c>Group=</c> line.
	/// </returns>
	private static (List<CoverGridEntry> Entries, List<(string? Label, int TileCount)> Groups) ParseEntries(string Source)
	{
		List<CoverGridEntry> Entries = [];
		List<(string? Label, int TileCount)> Groups = [(null, 0)];
		foreach (string Line in Source.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (GroupLineRegex().Match(Line) is { Success: true } GroupLine)
			{
				Groups.Add((GroupLine.Groups["label"].Value, 0));
				continue;
			}

			string? ArticleSlug = null;
			string? Title = null;
			string? CoverSlug = null;
			bool IsFirst = true;
			foreach (string Segment in DirectiveSyntax.SplitProperties(Line))
			{
				int EqualsIndex = Segment.IndexOf('=');
				if (EqualsIndex >= 0)
				{
					string Key = Segment[..EqualsIndex].Trim();
					string Value = Segment[(EqualsIndex + 1)..].Trim();
					if (Value.Length > 0 && Key.Equals("Title", StringComparison.OrdinalIgnoreCase))
					{
						Title = Value;
					}
					else if (Key.Equals("CoverImage", StringComparison.OrdinalIgnoreCase))
					{
						if (Value.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
						{
							Value = Value["file:".Length..].Trim();
						}
						string NormalizedSlug = SlugHelper.GenerateSlug(Value);
						if (NormalizedSlug.Length > 0) CoverSlug = NormalizedSlug;
					}
				}
				else if (IsFirst)
				{
					string NormalizedSlug = SlugHelper.GenerateSlug(Segment.Trim());
					if (NormalizedSlug.Length > 0) ArticleSlug = NormalizedSlug;
				}
				IsFirst = false;
			}
			if (ArticleSlug is not null || Title is not null || CoverSlug is not null)
			{
				Entries.Add(new(ArticleSlug, Title, CoverSlug));
				Groups[^1] = (Groups[^1].Label, Groups[^1].TileCount + 1);
			}
		}
		Groups.RemoveAll(x => x.TileCount == 0);
		return (Entries, Groups is [(null, _)] ? [] : Groups);
	}

	/// <summary>A line that starts a group, such as <c>Group=1970s</c>, with nothing else on it.</summary>
	[GeneratedRegex(@"^Group\s*=\s*(?<label>\S.*?)\s*$", RegexOptions.IgnoreCase)]
	private static partial Regex GroupLineRegex();

	/// <summary>Records the identities and optional caption authored for one grid tile.</summary>
	/// <param name="ArticleSlug">The issue article to link to when present.</param>
	/// <param name="Title">The optional caption to use in place of the linked article's title.</param>
	/// <param name="CoverSlug">The explicit cover file article, when supplied.</param>
	private sealed record CoverGridEntry(string? ArticleSlug, string? Title, string? CoverSlug);
}
