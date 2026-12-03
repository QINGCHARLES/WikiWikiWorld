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
/// Renders a <see cref="CoverGridBlock"/> as a responsive grid of cover images and placeholders.
/// </summary>
public sealed class CoverGridRenderer : HtmlObjectRenderer<CoverGridBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, CoverGridBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		if (Block.CachedCoverImages.Count == 0)
		{
			return;
		}

		RenderCoverGrid(Renderer, Block.CachedCoverImages);
	}

	/// <summary>
	/// Renders a figure for each entry, with a link only when enrichment found a destination.
	/// </summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="CoverImages">The ordered tiles with captions and optional media and navigation.</param>
	private static void RenderCoverGrid(HtmlRenderer Renderer, List<(string? ImageUrl, string? SrcSet, string Title, string? LinkPath)> CoverImages)
	{
		Renderer.Write("<div class=\"cover-grid\">");

		foreach ((string? ImageUrl, string? SrcSet, string Title, string? LinkPath) in CoverImages)
		{
			if (LinkPath is not null)
			{
				Renderer.Write("<a href=\"").WriteEscapeUrl(LinkPath).Write("\">");
			}
			Renderer.Write("<figure>");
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
			Renderer.Write("<figcaption>").WriteEscape(Title).Write("</figcaption></figure>");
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
public sealed class CoverGridExtension : IMarkdownExtension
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
	/// <param name="Document">The markdown document to process.</param>
	/// <param name="Context">The database context (for fetching article and file info).</param>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="Culture">The current culture code.</param>
	/// <param name="CancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes when all cover grid tiles are ready to render.</returns>
	public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context, int SiteId, string Culture, CancellationToken CancellationToken = default)
	{
		List<(CoverGridBlock Block, List<CoverGridEntry> Entries)> Grids =
			[.. Document.Descendants<CoverGridBlock>().Select(Block => (Block, ParseEntries(Block.RawContent.ToString())))];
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

		foreach ((CoverGridBlock Block, List<CoverGridEntry> Entries) in Grids)
		{
			Block.CachedCoverImages.Clear();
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
	/// Reads one entry per line, with a positional article slug followed by optional properties.
	/// </summary>
	/// <param name="Source">The cover grid contents without the opening and closing markers.</param>
	/// <returns>Non-empty entries in source order.</returns>
	private static List<CoverGridEntry> ParseEntries(string Source)
	{
		List<CoverGridEntry> Entries = [];
		foreach (string Line in Source.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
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
			}
		}
		return Entries;
	}

	/// <summary>Records the identities and optional caption authored for one grid tile.</summary>
	/// <param name="ArticleSlug">The issue article to link to when present.</param>
	/// <param name="Title">The optional caption to use in place of the linked article's title.</param>
	/// <param name="CoverSlug">The explicit cover file article, when supplied.</param>
	private sealed record CoverGridEntry(string? ArticleSlug, string? Title, string? CoverSlug);
}
