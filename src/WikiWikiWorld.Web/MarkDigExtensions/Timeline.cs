using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// A single timeline entry parsed from a <see cref="TimelineBlock"/>.
/// </summary>
/// <param name="Title">The required event title/heading; <c>*italic*</c> and <c>**bold**</c> spans are rendered, other Markdown stays literal.</param>
/// <param name="Date">The optional date, year, or timeframe string.</param>
/// <param name="Description">The optional narrative description text with Markdown support.</param>
public sealed record TimelineEntry(string Title, string? Date, string? Description);

/// <summary>
/// A block element representing a vertical timeline with milestone events.
/// Each event is separated from the next by the item separator <c>|~|</c>.
/// Within an event, properties (<c>Title=</c>, <c>Date=</c>, <c>Description=</c>)
/// are separated by the property separator <c>|#|</c>.
/// </summary>
/// <param name="Parser">The block parser.</param>
public class TimelineBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>
	/// Gets the raw content of the timeline block (collected between <c>{{Timeline</c> and <c>}}</c>).
	/// </summary>
	public StringBuilder RawContent { get; } = new();

	/// <summary>
	/// Gets the ordered list of timeline entries parsed from the block.
	/// </summary>
	public List<TimelineEntry> Entries { get; } = [];

	/// <summary>
	/// Gets or sets how many inner directives (such as <c>{{YouTubeLink …}}</c>) are open at the end of the last line
	/// read, so their closing braces are not mistaken for the timeline's own.
	/// </summary>
	internal int NestingDepth { get; set; }
}

/// <summary>
/// Parses the <c>{{Timeline ...}}</c> block syntax. Accepts either a single-line
/// form or a multi-line form terminated by <c>}}</c>.
/// </summary>
public class TimelineBlockParser : BlockParser
{
	private const string MarkerStart = "{{Timeline";

	/// <summary>
	/// Initializes a new instance of the <see cref="TimelineBlockParser"/> class.
	/// </summary>
	public TimelineBlockParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		ArgumentNullException.ThrowIfNull(Processor);

		StringSlice Slice = Processor.Line;
		if (!Slice.Match(MarkerStart))
		{
			return BlockState.None;
		}

		TimelineBlock Block = new(this)
		{
			Line = Processor.LineIndex,
			Column = Processor.Column
		};

		Slice.Start += MarkerStart.Length;
		string Remaining = Slice.ToString();
		if (!string.IsNullOrWhiteSpace(Remaining))
		{
			int Depth = 0;
			int EndPos = DirectiveSyntax.FindClosingDelimiter(Remaining, 0, ref Depth);
			Block.NestingDepth = Depth;
			if (EndPos != -1)
			{
				Block.RawContent.AppendLine(Remaining[..EndPos]);
				Processor.NewBlocks.Push(Block);
				return BlockState.Break;
			}

			Block.RawContent.AppendLine(Remaining);
		}

		Processor.NewBlocks.Push(Block);
		return BlockState.Continue;
	}

	/// <inheritdoc/>
	public override BlockState TryContinue(BlockProcessor Processor, Block CurrentBlock)
	{
		ArgumentNullException.ThrowIfNull(Processor);
		ArgumentNullException.ThrowIfNull(CurrentBlock);

		StringSlice Slice = Processor.Line;
		string Line = Slice.ToString();
		TimelineBlock Block = CurrentBlock as TimelineBlock ?? throw new InvalidOperationException("Block is not a TimelineBlock.");
		int Depth = Block.NestingDepth;
		int EndPos = DirectiveSyntax.FindClosingDelimiter(Line, 0, ref Depth);
		Block.NestingDepth = Depth;

		if (EndPos != -1)
		{
			Block.RawContent.AppendLine(Line[..EndPos]);
			return BlockState.Break;
		}

		Block.RawContent.AppendLine(Line);
		return BlockState.Continue;
	}
}

/// <summary>
/// Renders a <see cref="TimelineBlock"/> as an ordered list (<c>&lt;ol class="timeline"&gt;</c>)
/// with vertical dotted connector spine and circular hollow node markers.
/// </summary>
public class TimelineBlockRenderer : HtmlObjectRenderer<TimelineBlock>
{
	private static readonly Lazy<MarkdownPipeline> DescriptionPipeline = new(() =>
		new MarkdownPipelineBuilder()
			.UseAutoLinks()
			.Use(new MarkdownSafetyExtension())
			.Use(new BareWwwTextExtension())
			.Use(new YouTubeLinkExtension())
			.Use(new InstagramLinkExtension())
			.UseEmphasisExtras()
			.UsePipeTables()
			.DisableHtml()
			.Build());

	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, TimelineBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		if (Block.Entries.Count == 0)
		{
			List<TimelineEntry> ParsedEntries = ParseEntries(Block.RawContent.ToString());
			Block.Entries.AddRange(ParsedEntries);
		}

		if (Block.Entries.Count == 0)
		{
			return;
		}

		Renderer.Write("<ol class=\"timeline\">");

		foreach (TimelineEntry Entry in Block.Entries)
		{
			Renderer.Write("<li class=\"timeline-item\">");
			Renderer.Write("<div class=\"timeline-marker\" aria-hidden=\"true\"></div>");
			Renderer.Write("<div class=\"timeline-content\">");
			Renderer.Write($"<h3 class=\"timeline-title\">{InlineEmphasis.ToHtml(Entry.Title)}</h3>");

			if (!string.IsNullOrWhiteSpace(Entry.Date))
			{
				Renderer.Write($"<div class=\"timeline-date\">{WebUtility.HtmlEncode(Entry.Date)}</div>");
			}

			if (!string.IsNullOrWhiteSpace(Entry.Description))
			{
				string RenderedDescription = Markdown.ToHtml(Entry.Description, DescriptionPipeline.Value).Trim();
				Renderer.Write($"<div class=\"timeline-body\">{RenderedDescription}</div>");
			}

			Renderer.Write("</div>");
			Renderer.Write("</li>");
		}

		Renderer.Write("</ol>");
	}

	/// <summary>
	/// Parses the raw timeline tag payload into a list of <see cref="TimelineEntry"/> instances.
	/// </summary>
	/// <param name="Raw">The raw text within the timeline tag.</param>
	/// <returns>A list of parsed timeline entries.</returns>
	public static List<TimelineEntry> ParseEntries(string Raw)
	{
		if (string.IsNullOrWhiteSpace(Raw))
		{
			return [];
		}

		const string ItemSeparator = "|~|";

		List<TimelineEntry> Entries = [];
		string[] Items = Raw.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries);

		foreach (string Item in Items)
		{
			string? Title = null;
			string? Date = null;
			string? Description = null;

			// Split only at outer separators, so a nested directive such as {{YouTubeLink … |#| Label=…}} stays whole.
			foreach (string Property in DirectiveSyntax.SplitProperties(Item))
			{
				string Trimmed = Property.Trim();
				if (string.IsNullOrEmpty(Trimmed))
				{
					continue;
				}

				int EqPos = Trimmed.IndexOf('=');
				if (EqPos <= 0)
				{
					continue;
				}

				string Key = Trimmed[..EqPos].Trim();
				string Value = Trimmed[(EqPos + 1)..].Trim();

				if (Key.Equals("Title", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Heading", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Header", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Name", StringComparison.OrdinalIgnoreCase))
				{
					if (Value.Length > 0)
					{
						Title = Value;
					}
				}
				else if (Key.Equals("Date", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Time", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Period", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Year", StringComparison.OrdinalIgnoreCase))
				{
					if (Value.Length > 0)
					{
						Date = Value;
					}
				}
				else if (Key.Equals("Description", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Body", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Content", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Text", StringComparison.OrdinalIgnoreCase) ||
					Key.Equals("Desc", StringComparison.OrdinalIgnoreCase))
				{
					if (Value.Length > 0)
					{
						Description = Value;
					}
				}
			}

			if (!string.IsNullOrWhiteSpace(Title))
			{
				Entries.Add(new TimelineEntry(Title, Date, Description));
			}
		}

		return Entries;
	}
}

/// <summary>
/// A Markdig extension that adds support for vertical timeline blocks via <c>{{Timeline ...}}</c>.
/// </summary>
public partial class TimelineExtension : IMarkdownExtension
{
	/// <summary>Matches an event title key (<c>Title=</c>, <c>Heading=</c>, <c>Header=</c> or <c>Name=</c>) at the start of
	/// a line or after a <c>|#|</c>.</summary>
	[GeneratedRegex(@"(?:^|\|#\|)[ \t]*(?:Title|Heading|Header|Name)[ \t]*=", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
	private static partial Regex TitleKeyRegex();

	/// <summary>
	/// Lists save warnings for the document's timelines: a separator other than <c>|~|</c> and <c>|#|</c> (such as
	/// <c>|@|</c>), or an event holding more than one title. Either merges events into one, which renders as a single event
	/// carrying the last title, date and description, so the others disappear from the page.
	/// </summary>
	/// <param name="Document">The parsed article.</param>
	/// <returns>One message per stray separator and per merged event, with the timeline's line number; empty when there
	/// are none.</returns>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);
		List<string> Warnings = [];
		foreach (TimelineBlock Block in Document.Descendants<TimelineBlock>())
		{
			string Raw = Block.RawContent.ToString();
			foreach (string Separator in DirectiveSyntax.FindStraySeparators(Raw))
			{
				Warnings.Add($"Line {Block.Line + 1}: {{{{Timeline}}}} uses {Separator}, which is not a separator, so the events "
					+ "around it merge into one. Put a line holding only |~| between events, and |#| between one event's properties.");
			}

			foreach (string Item in Raw.Split("|~|", StringSplitOptions.RemoveEmptyEntries))
			{
				int TitleCount = TitleKeyRegex().Count(Item);
				if (TitleCount > 1)
				{
					Warnings.Add($"Line {Block.Line + 1}: {TitleCount} events in {{{{Timeline}}}} have no |~| between them, so only "
						+ "the last one shows. A line break does not separate events: put a line holding only |~| between them.");
				}
			}
		}
		return Warnings;
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);

		if (!Pipeline.BlockParsers.Contains<TimelineBlockParser>())
		{
			Pipeline.BlockParsers.Insert(0, new TimelineBlockParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);
		ArgumentNullException.ThrowIfNull(Renderer);

		if (Renderer is HtmlRenderer HtmlRenderer &&
			!HtmlRenderer.ObjectRenderers.Any(R => R is TimelineBlockRenderer))
		{
			HtmlRenderer.ObjectRenderers.Add(new TimelineBlockRenderer());
		}
	}
}
