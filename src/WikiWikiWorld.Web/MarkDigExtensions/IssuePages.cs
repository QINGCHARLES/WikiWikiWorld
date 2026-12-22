using System.Globalization;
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

/// <summary>Where one page of an issue sits in its sprite sheet.</summary>
/// <param name="X">The page's left edge within its row, in pixels.</param>
/// <param name="Row">The zero-based row; the page's top edge is <c>Row × HeightPixels</c>.</param>
/// <param name="WidthPixels">The page's width in the sheet, in pixels.</param>
public readonly record struct IssueSpritePage(int X, int Row, int WidthPixels);

/// <summary>Which side(s) of a fold-out mat unfold from its closed center spread.</summary>
public enum IssueFoldoutEdge
{
	/// <summary>The right three panels unfold to the right of the facing even page.</summary>
	Right,

	/// <summary>The left three panels pull out to the left of the facing odd page.</summary>
	Left,

	/// <summary>Both outer pairs of a six-page mat pull out from either side of the center spread.</summary>
	Both
}

/// <summary>
/// The layout of an issue's page sprite sheet, read from an <c>{{IssueThumbnailsData}}</c> directive that the
/// PdfToSprite tool writes beside the AVIF sheet it makes.
/// </summary>
/// <param name="Hash">The SHA-256 of the PDF the sheet was made from, as hex.</param>
/// <param name="HeightPixels">The height of every row, and so of every page, in pixels.</param>
/// <param name="RowWidthsPixels">The used width of each row, in pixels.</param>
/// <param name="Pages">Every page, in page order.</param>
public sealed record IssueSpriteMap(string Hash, int HeightPixels, IReadOnlyList<int> RowWidthsPixels, IReadOnlyList<IssueSpritePage> Pages)
{
	/// <summary>First PDF page of each fold-out mat mapped to which side(s) unfold, one-based.</summary>
	public IReadOnlyDictionary<int, IssueFoldoutEdge> Foldouts { get; init; } = new Dictionary<int, IssueFoldoutEdge>();

	/// <summary>Gets the sheet's width in pixels: its widest row.</summary>
	public int SheetWidthPixels => RowWidthsPixels.Max();

	/// <summary>Gets the sheet's height in pixels: the row count times the row height.</summary>
	public int SheetHeightPixels => RowWidthsPixels.Count * HeightPixels;
}

/// <summary>Why an <c>{{IssueThumbnailsData}}</c> directive cannot be used.</summary>
/// <param name="Message">A plain-English explanation for the author.</param>
public sealed record IssueSpriteProblem(string Message);

/// <summary>The result of reading an <c>{{IssueThumbnailsData}}</c> payload: its layout, or why it is unusable.</summary>
public union IssueSpriteParseResult(IssueSpriteMap, IssueSpriteProblem);

/// <summary>
/// Reads the <c>{{IssueThumbnailsData Hash=… |#| HeightPixels=… |#| RowWidths=… |#| Positions=…}}</c> directive that
/// a sprite sheet's File article carries.
/// </summary>
/// <remarks>
/// <c>Positions</c> lists the left edge of every page but the first, in page order; a <c>0</c> starts a new row.
/// A page's width is the next page's position in the same row, or the row's width minus its position for the last
/// page of a row.
/// </remarks>
public static class IssueThumbnailsData
{
	/// <summary>The directive's opening marker.</summary>
	public const string Marker = "{{IssueThumbnailsData";

	/// <summary>The widest sheet AV1 level 6 allows, and so the widest row accepted, in pixels.</summary>
	private const int MaxSheetWidthPixels = 16384;

	/// <summary>The tallest sheet AV1 level 6 allows, in pixels.</summary>
	private const int MaxSheetHeightPixels = 8704;

	/// <summary>The properties the directive takes.</summary>
	private static readonly string[] KnownProperties = ["Hash", "HeightPixels", "RowWidths", "Positions", "Foldouts"];

	/// <summary>
	/// Finds the first <c>{{IssueThumbnailsData}}</c> directive in an article's Markdown and reads it.
	/// </summary>
	/// <param name="Text">The File article's Markdown.</param>
	/// <param name="Result">The layout or the problem with it; unset when the text has no such directive.</param>
	/// <returns>Whether the text has the directive.</returns>
	public static bool TryFind(string Text, out IssueSpriteParseResult Result)
	{
		ArgumentNullException.ThrowIfNull(Text);
		for (int Start = Text.IndexOf(Marker, StringComparison.Ordinal); Start >= 0;
			Start = Text.IndexOf(Marker, Start + 1, StringComparison.Ordinal))
		{
			int PayloadStart = Start + Marker.Length;
			if (PayloadStart < Text.Length && !char.IsWhiteSpace(Text[PayloadStart])) continue;
			int End = DirectiveSyntax.FindClosingDelimiter(Text, PayloadStart);
			Result = End < 0 ? new IssueSpriteProblem("{{IssueThumbnailsData is not closed with }}.") : Parse(Text[PayloadStart..End]);
			return true;
		}
		Result = default;
		return false;
	}

	/// <summary>
	/// Reads a directive payload and checks that it describes a whole, consistent sheet: every property present and
	/// numeric, one row change per extra row, positions rising within each row, and every page at least a pixel wide.
	/// </summary>
	/// <param name="Payload">The text between the opening marker and the closing braces.</param>
	/// <returns>The layout, or the first problem found.</returns>
	public static IssueSpriteParseResult Parse(string Payload)
	{
		ArgumentNullException.ThrowIfNull(Payload);
		string? Hash = null;
		string? HeightText = null;
		string? RowWidthsText = null;
		string? PositionsText = null;
		string? FoldoutsText = null;
		foreach (string Property in DirectiveSyntax.SplitProperties(Payload))
		{
			if (string.IsNullOrWhiteSpace(Property)) continue;
			int EqualsIndex = Property.IndexOf('=');
			if (EqualsIndex <= 0) return new IssueSpriteProblem($"\"{Property.Trim()}\" is not a Name=value property.");
			string Key = Property[..EqualsIndex].Trim();
			string Value = Property[(EqualsIndex + 1)..].Trim();
			switch (Key.ToUpperInvariant())
			{
				case "HASH": Hash = Value; break;
				case "HEIGHTPIXELS": HeightText = Value; break;
				case "ROWWIDTHS": RowWidthsText = Value; break;
				case "FOLDOUTS":
					if (FoldoutsText is not null) return new IssueSpriteProblem("Use one Foldouts= list per sheet.");
					FoldoutsText = Value;
					break;
				case "POSITIONS": PositionsText = Value; break;
				default:
					return new IssueSpriteProblem($"{Key}= is not a property it takes ({string.Join(", ", KnownProperties)}).");
			}
		}

		if (Hash is null || Hash.Length != 64 || !Hash.All(char.IsAsciiHexDigit))
		{
			return new IssueSpriteProblem("Hash= must be the PDF's 64-character SHA-256.");
		}
		if (!TryParseNumber(HeightText, out int HeightPixels) || HeightPixels is <= 0 or > MaxSheetHeightPixels)
		{
			return new IssueSpriteProblem($"HeightPixels= must be a whole number from 1 to {MaxSheetHeightPixels}.");
		}
		if (RowWidthsText is null || !TryParseList(RowWidthsText, out List<int> RowWidths) || RowWidths.Count == 0 ||
			RowWidths.Any(Width => Width is <= 0 or > MaxSheetWidthPixels))
		{
			return new IssueSpriteProblem($"RowWidths= must list each row's width, from 1 to {MaxSheetWidthPixels} pixels, separated by commas.");
		}
		if (RowWidths.Count * HeightPixels > MaxSheetHeightPixels)
		{
			return new IssueSpriteProblem($"{RowWidths.Count} rows of {HeightPixels} pixels are taller than the {MaxSheetHeightPixels}-pixel limit.");
		}
		if (PositionsText is null || !TryParseList(PositionsText, out List<int> Positions))
		{
			return new IssueSpriteProblem("Positions= must list the position of every page after the first, separated by commas.");
		}

		List<(int X, int Row)> Starts = [with(capacity: Positions.Count + 1), (0, 0)];
		foreach (int X in Positions)
		{
			(int PreviousX, int PreviousRow) = Starts[^1];
			if (X == 0)
			{
				if (PreviousRow + 1 >= RowWidths.Count)
				{
					return new IssueSpriteProblem($"Positions= starts more rows than the {RowWidths.Count} that RowWidths= lists.");
				}
				Starts.Add((0, PreviousRow + 1));
			}
			else if (X <= PreviousX)
			{
				return new IssueSpriteProblem($"Page {Starts.Count + 1}'s position, {X}, is not to the right of the page before it.");
			}
			else
			{
				Starts.Add((X, PreviousRow));
			}
		}
		if (Starts[^1].Row != RowWidths.Count - 1)
		{
			return new IssueSpriteProblem($"Positions= fills {Starts[^1].Row + 1} rows, but RowWidths= lists {RowWidths.Count}.");
		}

		List<IssueSpritePage> Pages = [with(capacity: Starts.Count)];
		for (int i = 0; i < Starts.Count; i++)
		{
			(int X, int Row) = Starts[i];
			int RightEdge = i + 1 < Starts.Count && Starts[i + 1].Row == Row ? Starts[i + 1].X : RowWidths[Row];
			if (RightEdge <= X)
			{
				return new IssueSpriteProblem($"Page {i + 1} starts at {X}, at or past the end of its {RowWidths[Row]}-pixel row.");
			}
			Pages.Add(new IssueSpritePage(X, Row, RightEdge - X));
		}
		Dictionary<int, IssueFoldoutEdge> Foldouts = [];
		if (FoldoutsText is not null)
		{
			List<int> Ranges = [];
			foreach (string Range in FoldoutsText.Split(','))
			{
				if (Range.Trim().Split(['-', '–']) is not [string Start, string End] ||
					!TryParseNumber(Start.Trim(), out int First) || !TryParseNumber(End.Trim(), out int Last) ||
					First < 2 || Last >= Pages.Count || Last - First != 2)
				{
					return new IssueSpriteProblem("Foldouts= needs three-panel ranges inside the covers, such as 67-69,70-72 or 70-72,73-75.");
				}
				Ranges.Add(First);
			}
			Ranges.Sort();
			int PreviousEnd = 1;
			for (int i = 0; i < Ranges.Count; i++)
			{
				int First = Ranges[i];
				int MatStart;
				int MatEnd;
				IssueFoldoutEdge Edge;
				if (First % 2 == 0 && i + 1 < Ranges.Count && Ranges[i + 1] == First + 3)
				{
					// Adjacent even and odd ranges share a closed two-page center spread (e.g., 70-72 and 73-75).
					MatStart = First;
					MatEnd = First + 5;
					Edge = IssueFoldoutEdge.Both;
					i++;
				}
				else if (First % 2 == 0)
				{
					// Even starts pull out to the left of the facing odd page.
					MatStart = First;
					MatEnd = First + 3;
					Edge = IssueFoldoutEdge.Left;
				}
				else
				{
					// Odd starts unfold to the right of the facing even page.
					MatStart = First - 1;
					MatEnd = First + 2;
					Edge = IssueFoldoutEdge.Right;
				}
				if (MatEnd >= Pages.Count || MatStart <= PreviousEnd)
				{
					return new IssueSpriteProblem($"The fold-out at page {First} needs unshared inside pages including its facing page.");
				}
				Foldouts.Add(MatStart, Edge);
				PreviousEnd = MatEnd;
			}
		}
		return new IssueSpriteMap(Hash.ToUpperInvariant(), HeightPixels, RowWidths, Pages) { Foldouts = Foldouts };
	}

	/// <summary>Reads a non-negative whole number written in ASCII digits.</summary>
	/// <param name="Text">The text to read, or <see langword="null"/>.</param>
	/// <param name="Value">The number, or 0 when the text is not one.</param>
	/// <returns>Whether the text was a whole number.</returns>
	private static bool TryParseNumber(string? Text, out int Value) =>
		int.TryParse(Text, NumberStyles.None, CultureInfo.InvariantCulture, out Value);

	/// <summary>Reads a comma-separated list of non-negative whole numbers. An empty text is an empty list.</summary>
	/// <param name="Text">The list as written.</param>
	/// <param name="Values">The numbers in order; empty when the text is empty or not a list of numbers.</param>
	/// <returns>Whether every entry was a whole number.</returns>
	private static bool TryParseList(string Text, out List<int> Values)
	{
		Values = [];
		if (Text.Length == 0) return true;
		foreach (string Entry in Text.Split(','))
		{
			if (!TryParseNumber(Entry.Trim(), out int Value))
			{
				Values = [];
				return false;
			}
			Values.Add(Value);
		}
		return true;
	}
}

/// <summary>An author's caption for one mat of an <c>{{IssuePages}}</c> block, such as <c>2-3 |#| Caption=…</c>.</summary>
/// <param name="LineOffset">The caption's line within the block, counted from 0 at the <c>{{IssuePages</c> line.</param>
/// <param name="FirstPage">The first page it names, numbered from 1 in PDF order.</param>
/// <param name="LastPage">The last page it names; the same as <paramref name="FirstPage"/> for a single page.</param>
/// <param name="Caption">The caption, as written.</param>
public sealed record IssuePageCaption(int LineOffset, int FirstPage, int LastPage, string Caption);

/// <summary>A line of an <c>{{IssuePages}}</c> block that cannot be used, with the reason.</summary>
/// <param name="LineOffset">The line within the block, counted from 0 at the <c>{{IssuePages</c> line.</param>
/// <param name="Message">A plain-English explanation for the author.</param>
public sealed record IssuePagesLineProblem(int LineOffset, string Message);

/// <summary>What an <c>{{IssuePages}}</c> block says: the sprite's File article and the authors' mat captions.</summary>
/// <param name="Slug">The normalised File article slug, or <see langword="null"/> when none is given.</param>
/// <param name="Captions">The usable captions, in written order.</param>
/// <param name="Problems">The lines that cannot be used.</param>
public sealed record IssuePagesSource(string? Slug, IReadOnlyList<IssuePageCaption> Captions, IReadOnlyList<IssuePagesLineProblem> Problems);

/// <summary>
/// Reads an <c>{{IssuePages}}</c> payload: the File article on the first line, then one caption line per mat,
/// written as the page or facing pair it describes followed by <c>|#| Caption=…</c>.
/// </summary>
public static partial class IssuePagesSyntax
{
	/// <summary>
	/// The longest caption, in characters, that fits on one line of a spread's mat at the largest page size
	/// (measured with mixed-case English, shown in capitals). Longer captions end in an ellipsis, and saving warns.
	/// </summary>
	public const int MaxCaptionLength = 33;

	/// <summary>The longest front-cover caption that fits on its single-page mat at the largest page size.</summary>
	public const int MaxCoverCaptionLength = 17;

	/// <summary>Gets the longest caption that fits on the mat a caption names without being cut short.</summary>
	/// <param name="Caption">The caption.</param>
	/// <returns><see cref="MaxCoverCaptionLength"/> for the front cover, otherwise <see cref="MaxCaptionLength"/>.
	/// The back cover's number is not known until the sprite is read, so it gets the spread's allowance.</returns>
	public static int MaxLengthFor(IssuePageCaption Caption)
	{
		ArgumentNullException.ThrowIfNull(Caption);
		return Caption.FirstPage == 1 ? MaxCoverCaptionLength : MaxCaptionLength;
	}

	/// <summary>
	/// Splits a payload into its File article and its caption lines, checking each caption line on its own: a page
	/// number or facing pair (an even page and the next, such as <c>2-3</c>), a non-empty <c>Caption=</c>, no other
	/// property, and no page already captioned. Whether a page exists, and which mat it is on, depends on the
	/// sprite, so that is checked when the article is shown.
	/// </summary>
	/// <param name="Payload">The text between <c>{{IssuePages</c> and the closing braces.</param>
	/// <returns>The slug, the usable captions and the problem lines.</returns>
	public static IssuePagesSource Parse(string Payload)
	{
		ArgumentNullException.ThrowIfNull(Payload);
		string[] Lines = Payload.Split('\n');
		string? Slug = null;
		bool SlugRead = false;
		List<IssuePageCaption> Captions = [];
		List<IssuePagesLineProblem> Problems = [];
		HashSet<int> CaptionedPages = [];
		for (int LineOffset = 0; LineOffset < Lines.Length; LineOffset++)
		{
			string Line = Lines[LineOffset].Trim();
			if (Line.Length == 0) continue;
			if (!SlugRead)
			{
				SlugRead = true;
				string Value = Line.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? Line["file:".Length..] : Line;
				string Normalised = SlugHelper.NormalizeReference(Value.Trim());
				Slug = Normalised.Length == 0 ? null : Normalised;
				continue;
			}

			List<string> Properties = [.. DirectiveSyntax.SplitProperties(Line).Select(static x => x.Trim())];
			if (PageReferenceRegex().Match(Properties[0]) is not { Success: true } Reference ||
				!int.TryParse(Reference.Groups["first"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int FirstPage) || FirstPage == 0)
			{
				Problems.Add(new(LineOffset, $"\"{Properties[0]}\" is not a page number or a facing pair such as 2-3."));
				continue;
			}
			int LastPage = FirstPage;
			if (Reference.Groups["last"].Success &&
				(!int.TryParse(Reference.Groups["last"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out LastPage) ||
				 LastPage != FirstPage + 1 || FirstPage % 2 != 0))
			{
				Problems.Add(new(LineOffset, $"{Properties[0]} is not a facing pair. Pages pair as 2-3, 4-5 and so on."));
				continue;
			}

			string? Caption = null;
			string? Unknown = null;
			foreach (string Property in Properties.Skip(1))
			{
				int EqualsIndex = Property.IndexOf('=');
				string Key = EqualsIndex > 0 ? Property[..EqualsIndex].Trim() : Property;
				if (EqualsIndex > 0 && Key.Equals("Caption", StringComparison.OrdinalIgnoreCase))
				{
					Caption = Property[(EqualsIndex + 1)..].Trim();
				}
				else
				{
					Unknown ??= Key;
				}
			}
			if (Unknown is not null)
			{
				Problems.Add(new(LineOffset, $"{Unknown} is not something a mat takes; write {Properties[0]} |#| Caption=…"));
				continue;
			}
			if (string.IsNullOrEmpty(Caption))
			{
				Problems.Add(new(LineOffset, $"page {Properties[0]} has no Caption=…, so its mat keeps its page label."));
				continue;
			}
			if (CaptionedPages.Contains(FirstPage) || CaptionedPages.Contains(LastPage))
			{
				Problems.Add(new(LineOffset, $"page {Properties[0]} already has a caption on an earlier line."));
				continue;
			}
			CaptionedPages.Add(FirstPage);
			CaptionedPages.Add(LastPage);
			Captions.Add(new(LineOffset, FirstPage, LastPage, Caption));
		}
		return new(Slug, Captions, Problems);
	}

	/// <summary>A page reference: a page number, or two joined by a hyphen or en dash.</summary>
	[GeneratedRegex(@"^(?<first>[0-9]+)(?:\s*[-–]\s*(?<last>[0-9]+))?$")]
	private static partial Regex PageReferenceRegex();
}

/// <summary>
/// A directive block whose payload is kept as written, for <see cref="IssueThumbnailsDataBlock"/> and
/// <see cref="IssuePagesBlock"/>.
/// </summary>
/// <param name="Parser">The block parser that created this block.</param>
public abstract class IssueDirectiveBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>Gets the payload between the directive's name and its closing braces, across lines.</summary>
	public StringBuilder RawContent { get; } = new();
}

/// <summary>
/// The <c>{{IssueThumbnailsData …}}</c> layout record in a sprite sheet's File article. It shows nothing; issue
/// articles read it through <see cref="IssuePagesExtension.EnrichAsync"/>.
/// </summary>
/// <param name="Parser">The block parser that created this block.</param>
public sealed class IssueThumbnailsDataBlock(BlockParser Parser) : IssueDirectiveBlock(Parser);

/// <summary>
/// An <c>{{IssuePages file:slug}}</c> block, which shows an issue's pages from a sprite sheet, with optional caption
/// lines (<c>2-3 |#| Caption=…</c>) that replace mats' page labels.
/// </summary>
/// <param name="Parser">The block parser that created this block.</param>
public sealed class IssuePagesBlock(BlockParser Parser) : IssueDirectiveBlock(Parser)
{
	/// <summary>Gets or sets the sheet's layout once enrichment has found and checked it.</summary>
	public IssueSpriteMap? Map { get; set; }

	/// <summary>Gets or sets the address of the original sheet image once enrichment has found it.</summary>
	public string? SpriteUrl { get; set; }

	/// <summary>Gets or sets why the pages cannot be shown, written into the page as an HTML comment.</summary>
	public string? Problem { get; set; }

	/// <summary>Gets or sets what the block says, read during enrichment: its File article and mat captions.</summary>
	public IssuePagesSource? Source { get; set; }
}

/// <summary>
/// Parses <c>{{IssuePages …}}</c> and <c>{{IssueThumbnailsData …}}</c>, on one line or across several.
/// </summary>
public sealed class IssuePagesBlockParser : BlockParser
{
	/// <summary>The <c>{{IssuePages}}</c> opening marker.</summary>
	public const string PagesMarker = "{{IssuePages";

	private const string MarkerEnd = "}}";

	/// <summary>Initializes a new instance of the <see cref="IssuePagesBlockParser"/> class.</summary>
	public IssuePagesBlockParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		StringSlice Slice = Processor.Line;
		if (Processor.IsCodeIndent) return BlockState.None;

		IssueDirectiveBlock Block;
		int Start;
		if (Slice.Match(PagesMarker))
		{
			Block = new IssuePagesBlock(this);
			Start = Slice.Start + PagesMarker.Length;
		}
		else if (Slice.Match(IssueThumbnailsData.Marker))
		{
			Block = new IssueThumbnailsDataBlock(this);
			Start = Slice.Start + IssueThumbnailsData.Marker.Length;
		}
		else
		{
			return BlockState.None;
		}

		// {{IssuePagesFoo}} is another directive's name, not this one.
		if (Start <= Slice.End && !char.IsWhiteSpace(Slice.Text[Start]) &&
			!Slice.Text.AsSpan(Start).StartsWith(MarkerEnd, StringComparison.Ordinal))
		{
			return BlockState.None;
		}

		Block.Line = Processor.LineIndex;
		Block.Column = Processor.Column;
		Processor.NewBlocks.Push(Block);

		string Remaining = Slice.Text[Start..(Slice.End + 1)];
		int EndPos = Remaining.IndexOf(MarkerEnd, StringComparison.Ordinal);
		if (EndPos >= 0)
		{
			Block.RawContent.Append(Remaining[..EndPos]);
			return BlockState.BreakDiscard;
		}
		Block.RawContent.AppendLine(Remaining);
		return BlockState.ContinueDiscard;
	}

	/// <inheritdoc/>
	public override BlockState TryContinue(BlockProcessor Processor, Block CurrentBlock)
	{
		IssueDirectiveBlock Block = CurrentBlock as IssueDirectiveBlock
			?? throw new InvalidOperationException("Block is not an issue directive block.");
		string Line = Processor.Line.ToString();
		int EndPos = Line.IndexOf(MarkerEnd, StringComparison.Ordinal);
		if (EndPos >= 0)
		{
			Block.RawContent.Append(Line[..EndPos]);
			return BlockState.BreakDiscard;
		}
		Block.RawContent.AppendLine(Line);
		return BlockState.ContinueDiscard;
	}
}

/// <summary>Writes nothing for an <see cref="IssueThumbnailsDataBlock"/>: it is data for issue articles.</summary>
public sealed class IssueThumbnailsDataRenderer : HtmlObjectRenderer<IssueThumbnailsDataBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, IssueThumbnailsDataBlock Block)
	{
	}
}

/// <summary>
/// Renders an <see cref="IssuePagesBlock"/> as the issue laid out on mats: the front cover alone, the inside pages
/// as facing pairs or four-page fold-out mats with a fold shaded over the spine, and the back cover alone. A long issue
/// is folded: the stylesheet shows a row and a half of mats, fading the half row out, under a "Show all" button that
/// opens the rest for good.
/// </summary>
/// <remarks>
/// Every page is a window onto the one sprite image: the sheet is drawn at a scale where one sheet pixel row is
/// the window's height, and shifted so the page's rectangle fills the window. The renderer writes only whole pixel
/// numbers as custom properties (<c>--x</c>, <c>--w</c>, <c>--row</c> on each page; <c>--sheet-w</c>,
/// <c>--rows</c>, <c>--h</c> on the block) and <c>components/issue-pages.css</c> does the arithmetic.
/// </remarks>
public sealed class IssuePagesRenderer : HtmlObjectRenderer<IssuePagesBlock>
{
	/// <summary>
	/// An issue laid out on more mats than this is folded to a row and a half behind a "Show all" button: about two
	/// rows at the widest layout, so the button always hides something worth opening.
	/// </summary>
	public const int FoldAfterMats = 10;

	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, IssuePagesBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		if (Block.Map is not { } Map || Block.SpriteUrl is not { } SpriteUrl)
		{
			// Comments cannot hold "--", and the problem text quotes nothing but numbers and a normalised slug.
			string Problem = (Block.Problem ?? "the pages were not loaded.").Replace("--", "- -", StringComparison.Ordinal);
			Renderer.Write("<!-- IssuePages: ").WriteEscape(Problem).Write(" -->");
			return;
		}

		List<int[]> Mats = GroupIntoMats(Map);
		(Dictionary<int, string> MatCaptions, List<string> Notes) = PlaceCaptions(Block, Mats, Map.Pages.Count);
		Renderer.Write(string.Create(CultureInfo.InvariantCulture,
			$"<div class=\"issue-pages\" style=\"--sheet-w:{Map.SheetWidthPixels};--rows:{Map.RowWidthsPixels.Count};--h:{Map.HeightPixels}\">"));
		RenderMats(Renderer, Map, SpriteUrl, Mats, MatCaptions);
		if (Mats.Count > FoldAfterMats)
		{
			// An empty disclosure, used only for its open state: while it is closed the stylesheet clips the mats
			// above it, and once it is open the stylesheet hides it, so the issue stays open.
			Renderer.Write("<details><summary class=\"button show-more\"><span>")
				.WriteEscape(SharedResource.Plural("IssuePages.ShowAllPages", Map.Pages.Count))
				.Write("</span><svg aria-hidden=\"true\"><use href=\"/icons.svg#ChevronDown\"></use></svg></summary></details>");
		}
		Renderer.Write("</div>");
		if (Notes.Count > 0)
		{
			// The notes quote only numbers, so they cannot hold "--" or end the comment.
			Renderer.Write("<!-- IssuePages: ").WriteEscape(string.Join(" ", Notes)).Write(" -->");
		}
	}

	/// <summary>
	/// Puts each of the block's captions on the mat that holds its pages. A caption is left out, with a note for the
	/// page source, when its pages are past the end of the issue, are not on one mat (such as <c>4-5</c> when page 5
	/// is the back cover), or share a mat with an earlier caption (such as <c>2</c> and <c>3</c>).
	/// </summary>
	/// <param name="Block">The block, with its <see cref="IssuePagesBlock.Source"/> read during enrichment.</param>
	/// <param name="Mats">The page indexes on each mat.</param>
	/// <param name="PageCount">How many pages the issue has.</param>
	/// <returns>Each captioned mat's index and caption, and a note for each caption left out.</returns>
	private static (Dictionary<int, string> Captions, List<string> Notes) PlaceCaptions(IssuePagesBlock Block, List<int[]> Mats, int PageCount)
	{
		Dictionary<int, string> Placed = [];
		List<string> Notes = [];
		if (Block.Source is not { Captions.Count: > 0 } Source) return (Placed, Notes);

		int[] MatOfPage = new int[PageCount];
		for (int MatIndex = 0; MatIndex < Mats.Count; MatIndex++)
		{
			foreach (int PageIndex in Mats[MatIndex]) MatOfPage[PageIndex] = MatIndex;
		}

		foreach (IssuePageCaption Caption in Source.Captions)
		{
			int LineNumber = Block.Line + Caption.LineOffset + 1;
			if (Caption.LastPage > PageCount)
			{
				Notes.Add(string.Create(CultureInfo.InvariantCulture,
					$"Line {LineNumber}: page {Caption.LastPage} is past the issue's last page, {PageCount}."));
				continue;
			}
			int MatIndex = MatOfPage[Caption.FirstPage - 1];
			if (MatOfPage[Caption.LastPage - 1] != MatIndex)
			{
				Notes.Add(string.Create(CultureInfo.InvariantCulture,
					$"Line {LineNumber}: pages {Caption.FirstPage}-{Caption.LastPage} are not on one mat."));
				continue;
			}
			if (!Placed.TryAdd(MatIndex, Caption.Caption))
			{
				Notes.Add(string.Create(CultureInfo.InvariantCulture,
					$"Line {LineNumber}: page {Caption.FirstPage} is on a mat that an earlier line already captions."));
			}
		}
		return (Placed, Notes);
	}

	/// <summary>
	/// Groups zero-based page indexes the way a magazine opens: the front cover alone, then facing pairs (2–3, 4–5,
	/// …), with each fold-out joining two or three pairs, and the back cover alone. An odd inside page left over before the back cover gets a mat of its own.
	/// </summary>
	/// <param name="Map">The sheet whose fold-outs each consume two or three consecutive pairs.</param>
	/// <returns>The page indexes on each mat, in order.</returns>
	private static List<int[]> GroupIntoMats(IssueSpriteMap Map)
	{
		int PageCount = Map.Pages.Count;
		List<int[]> Mats = [[0]];
		int LastInside = PageCount >= 2 ? PageCount - 2 : 0;
		for (int Page = 1; Page <= LastInside; Page += 2)
		{
			if (Map.Foldouts.TryGetValue(Page + 1, out IssueFoldoutEdge Edge))
			{
				if (Edge == IssueFoldoutEdge.Both)
				{
					Mats.Add([Page, Page + 1, Page + 2, Page + 3, Page + 4, Page + 5]);
					Page += 4;
				}
				else
				{
					Mats.Add([Page, Page + 1, Page + 2, Page + 3]);
					Page += 2;
				}
				continue;
			}
			Mats.Add(Page + 1 <= LastInside ? [Page, Page + 1] : [Page]);
		}
		if (PageCount >= 2) Mats.Add([PageCount - 1]);
		return Mats;
	}

	/// <summary>
	/// Writes the captioned mats in a wrapping row and adds decorative sprite windows over the facing pages.
	/// </summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Map">The sheet's layout.</param>
	/// <param name="SpriteUrl">The sheet image's address.</param>
	/// <param name="Mats">The page indexes on each mat, in order from the front cover.</param>
	/// <param name="MatCaptions">The authors' captions by mat index, each shown in place of its mat's page label.</param>
	private static void RenderMats(HtmlRenderer Renderer, IssueSpriteMap Map, string SpriteUrl, List<int[]> Mats,
		IReadOnlyDictionary<int, string> MatCaptions)
	{
		int LastPage = Map.Pages.Count - 1;
		Renderer.Write("<div class=\"issue-pages-row\">");
		for (int MatIndex = 0; MatIndex < Mats.Count; MatIndex++)
		{
			int[] Mat = Mats[MatIndex];
			string Label;
			Renderer.Write("<figure class=\"issue-page-mat\">");
			if (Mat.Length == 6)
			{
				Label = SharedResource.Format("Pages {0}–{1}", Mat[0] + 1, Mat[^1] + 1);
				string LeftLabel = SharedResource.Format("Pages {0}–{1}", Mat[0] + 1, Mat[2] + 1);
				string RightLabel = SharedResource.Format("Pages {0}–{1}", Mat[3] + 1, Mat[^1] + 1);
				Renderer.Write("<button hidden type=\"button\" class=\"issue-foldout-toggle\" data-side=\"left\" aria-expanded=\"false\" aria-label=\"")
					.WriteEscape(SharedResource.Format("Fold-out: {0}", LeftLabel)).Write("\">")
					.Write("""<svg aria-hidden="true" viewBox="0 0 24 24"><path d="M5 6l6 6-6 6m8-12 6 6-6 6"/></svg></button>""");
				Renderer.Write("<button hidden type=\"button\" class=\"issue-foldout-toggle\" data-side=\"right\" aria-expanded=\"false\" aria-label=\"")
					.WriteEscape(SharedResource.Format("Fold-out: {0}", RightLabel)).Write("\">")
					.Write("""<svg aria-hidden="true" viewBox="0 0 24 24"><path d="M5 6l6 6-6 6m8-12 6 6-6 6"/></svg></button>""");
				int ClosedWidthPixels = Map.Pages[Mat[2]].WidthPixels + Map.Pages[Mat[3]].WidthPixels;
				int OpenWidthPixels = Mat.Sum(x => Map.Pages[x].WidthPixels);
				Renderer.Write(string.Create(CultureInfo.InvariantCulture,
					$"<div class=\"issue-foldout\" data-edge=\"both\" style=\"--closed-w:{ClosedWidthPixels};--open-w:{OpenWidthPixels}\">"));
				foreach (int Index in Mat)
				{
					RenderPage(Renderer, Map.Pages[Index], SpriteUrl, PageLabel(Index, LastPage));
				}
			}
			else if (Mat.Length == 4)
			{
				Label = SharedResource.Format("Pages {0}–{1}", Mat[0] + 1, Mat[^1] + 1);
				bool OpensLeft = Map.Foldouts[Mat[0] + 1] == IssueFoldoutEdge.Left;
				Renderer.Write("<button hidden type=\"button\" class=\"issue-foldout-toggle\" aria-expanded=\"false\" aria-label=\"")
					.WriteEscape(SharedResource.Format("Fold-out: {0}", Label)).Write("\">")
					.Write("""<svg aria-hidden="true" viewBox="0 0 24 24"><path d="M5 6l6 6-6 6m8-12 6 6-6 6"/></svg></button>""");
				int ClosedWidthPixels = Map.Pages[Mat[OpensLeft ? 3 : 0]].WidthPixels + Map.Pages[Mat[OpensLeft ? 2 : 1]].WidthPixels;
				int OpenWidthPixels = Mat.Sum(x => Map.Pages[x].WidthPixels);
				Renderer.Write(string.Create(CultureInfo.InvariantCulture,
					$"<div class=\"issue-foldout\" data-edge=\"{(OpensLeft ? "left" : "right")}\" style=\"--closed-w:{ClosedWidthPixels};--open-w:{OpenWidthPixels}\">"));
				foreach (int Index in Mat)
				{
					RenderPage(Renderer, Map.Pages[Index], SpriteUrl, PageLabel(Index, LastPage));
				}
			}
			else if (Mat is [int Left, int Right])
			{
				Renderer.Write(string.Create(CultureInfo.InvariantCulture,
					$"<div class=\"issue-page-spread\" style=\"--left-w:{Map.Pages[Left].WidthPixels};--right-w:{Map.Pages[Right].WidthPixels}\">"));
				RenderPage(Renderer, Map.Pages[Left], SpriteUrl, PageLabel(Left, LastPage));
				RenderPage(Renderer, Map.Pages[Right], SpriteUrl, PageLabel(Right, LastPage));
				Renderer.Write("""
					<div class="issue-spread-effects" aria-hidden="true">
						<span class="issue-spread-shadow-top"></span>
						<span class="issue-spread-edge-left"></span>
						<span class="issue-spread-edge-right"></span>
						<span class="issue-spread-shadow-bottom"></span>
						<span class="issue-spread-folio"></span>
					</div>
					""");
				Label = SharedResource.Format("Pages {0}–{1}", Left + 1, Right + 1);
			}
			else
			{
				Label = PageLabel(Mat[0], LastPage);
				Renderer.Write("<div class=\"issue-page-single\">");
				RenderPage(Renderer, Map.Pages[Mat[0]], SpriteUrl, Label);
			}

			// An author's caption replaces the page label. It is cut to one line by the stylesheet, so its full text
			// is also the tooltip; the pages' alternative text still names them.
			Renderer.Write("</div><figcaption><span");
			if (MatCaptions.TryGetValue(MatIndex, out string? Caption))
			{
				Renderer.Write(" title=\"").WriteEscape(Caption).Write("\">").WriteEscape(Caption);
			}
			else
			{
				Renderer.Write(">").WriteEscape(Label);
			}
			Renderer.Write("</span></figcaption></figure>");
		}
		Renderer.Write("</div>");
	}

	/// <summary>Writes one page: a window sized to the page, holding the whole sheet shifted to show that page.</summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Page">The page's place in the sheet.</param>
	/// <param name="SpriteUrl">The sheet image's address.</param>
	/// <param name="AltText">The page's name, such as <c>Page 4</c> or <c>Front cover</c>.</param>
	private static void RenderPage(HtmlRenderer Renderer, IssueSpritePage Page, string SpriteUrl, string AltText)
	{
		Renderer.Write(string.Create(CultureInfo.InvariantCulture,
				$"<div class=\"issue-page\" style=\"--x:{Page.X};--w:{Page.WidthPixels};--row:{Page.Row}\"><img src=\""))
			.WriteEscapeUrl(SpriteUrl)
			.Write("\" loading=\"lazy\" decoding=\"async\" alt=\"")
			.WriteEscape(AltText)
			.Write("\" /></div>");
	}

	/// <summary>Names a page for its caption and alternative text.</summary>
	/// <param name="PageIndex">The zero-based page index.</param>
	/// <param name="LastPage">The zero-based index of the issue's last page.</param>
	/// <returns><c>Front cover</c>, <c>Back cover</c>, or <c>Page N</c>, in the current language.</returns>
	private static string PageLabel(int PageIndex, int LastPage) => PageIndex switch
	{
		0 => SharedResource.Text("Front cover"),
		_ when PageIndex == LastPage => SharedResource.Text("Back cover"),
		_ => SharedResource.Format("Page {0}", PageIndex + 1)
	};
}

/// <summary>
/// A Markdig extension for <c>{{IssuePages file:slug}}</c>, which shows an issue's pages from the sprite sheet whose
/// File article carries an <c>{{IssueThumbnailsData}}</c> layout, and for that layout directive itself.
/// </summary>
public sealed class IssuePagesExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.BlockParsers.Contains<IssuePagesBlockParser>())
		{
			Pipeline.BlockParsers.Insert(0, new IssuePagesBlockParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is not HtmlRenderer HtmlRenderer) return;
		if (!HtmlRenderer.ObjectRenderers.Contains<IssuePagesRenderer>())
		{
			HtmlRenderer.ObjectRenderers.Add(new IssuePagesRenderer());
		}
		if (!HtmlRenderer.ObjectRenderers.Contains<IssueThumbnailsDataRenderer>())
		{
			HtmlRenderer.ObjectRenderers.Add(new IssueThumbnailsDataRenderer());
		}
	}

	/// <summary>
	/// Finds each <c>{{IssuePages}}</c> block's sprite: its File article, the layout in that article's text, and the
	/// current image, and checks that the image is exactly the size the layout describes.
	/// </summary>
	/// <remarks>
	/// A block that cannot be shown gets a <see cref="IssuePagesBlock.Problem"/> instead, which renders as an HTML
	/// comment: readers see nothing, and the reason is in the page source. A sheet whose size does not match its
	/// layout is refused rather than shown with every page shifted.
	/// </remarks>
	/// <param name="Document">The parsed issue article.</param>
	/// <param name="Context">The database context.</param>
	/// <param name="SiteId">The current site.</param>
	/// <param name="Culture">The current culture code.</param>
	/// <param name="CancellationToken">A token to cancel the queries.</param>
	/// <returns>A task that completes when every block is ready to render.</returns>
	public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context, int SiteId, string Culture, CancellationToken CancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(Document);
		ArgumentNullException.ThrowIfNull(Context);

		List<(IssuePagesBlock Block, string? Slug)> Blocks = [];
		foreach (IssuePagesBlock Block in Document.Descendants<IssuePagesBlock>())
		{
			Block.Source = IssuePagesSyntax.Parse(Block.RawContent.ToString());
			Blocks.Add((Block, Block.Source.Slug));
		}
		if (Blocks.Count == 0) return;

		HashSet<string> Slugs = [with(StringComparer.OrdinalIgnoreCase), .. Blocks.Where(x => x.Slug is not null).Select(x => x.Slug!)];
		var FileArticles = await Context.ArticleRevisions.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && x.Type == ArticleType.File &&
				Slugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null && x.CanonicalFileId.HasValue)
			.Select(x => new { x.UrlSlug, x.Text, CanonicalFileId = x.CanonicalFileId!.Value })
			.ToListAsync(CancellationToken);
		var ArticleLookup = FileArticles.ToDictionary(x => x.UrlSlug, StringComparer.OrdinalIgnoreCase);

		HashSet<Guid> FileIds = [.. FileArticles.Select(x => x.CanonicalFileId)];
		var Files = await Context.FileRevisions.AsNoTracking()
			.Where(x => FileIds.Contains(x.CanonicalFileId) && x.IsCurrent == true)
			.Select(x => new { x.CanonicalFileId, x.Id, x.Filename, x.ImageWidthPixels, x.ImageHeightPixels })
			.ToListAsync(CancellationToken);
		var FileLookup = Files.ToDictionary(x => x.CanonicalFileId);

		foreach ((IssuePagesBlock Block, string? Slug) in Blocks)
		{
			Block.Map = null;
			Block.SpriteUrl = null;
			if (Slug is null)
			{
				Block.Problem = "no file:<slug> is given.";
				continue;
			}
			if (!ArticleLookup.TryGetValue(Slug, out var Article))
			{
				Block.Problem = $"file:{Slug} is not a current File article.";
				continue;
			}
			if (!FileLookup.TryGetValue(Article.CanonicalFileId, out var File))
			{
				Block.Problem = $"file:{Slug} has no current image.";
				continue;
			}

			if (!IssueThumbnailsData.TryFind(Article.Text, out IssueSpriteParseResult Parsed))
			{
				Block.Problem = $"file:{Slug} has no {{{{IssueThumbnailsData}}}} line.";
				continue;
			}
			switch (Parsed)
			{
				case IssueSpriteProblem Problem:
					Block.Problem = $"file:{Slug} has an unusable {{{{IssueThumbnailsData}}}} line: {Problem.Message}";
					break;
				case IssueSpriteMap Map when File.ImageWidthPixels != Map.SheetWidthPixels || File.ImageHeightPixels != Map.SheetHeightPixels:
					Block.Problem = $"file:{Slug} is {File.ImageWidthPixels?.ToString(CultureInfo.InvariantCulture) ?? "?"} x "
						+ $"{File.ImageHeightPixels?.ToString(CultureInfo.InvariantCulture) ?? "?"} pixels, but its {{{{IssueThumbnailsData}}}} line "
						+ $"describes {Map.SheetWidthPixels} x {Map.SheetHeightPixels}.";
					break;
				case IssueSpriteMap Map:
					Block.Map = Map;
					Block.SpriteUrl = ImageUrlHelper.BuildImageUrl(SiteId, File.CanonicalFileId, File.Id, File.Filename);
					Block.Problem = null;
					break;
				case null:
					Block.Problem = $"file:{Slug} has no {{{{IssueThumbnailsData}}}} line.";
					break;
			}
		}
	}

	/// <summary>
	/// Lists save warnings for <c>{{IssuePages}}</c> blocks with no file and for <c>{{IssueThumbnailsData}}</c> lines
	/// that cannot be read. Whether the named file exists is checked when the article is shown, not here.
	/// </summary>
	/// <param name="Document">The parsed article.</param>
	/// <returns>One message per problem, in document order.</returns>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);
		List<string> Warnings = [];
		foreach (IssueDirectiveBlock Block in Document.Descendants<IssueDirectiveBlock>())
		{
			switch (Block)
			{
				case IssuePagesBlock:
					IssuePagesSource Source = IssuePagesSyntax.Parse(Block.RawContent.ToString());
					if (Source.Slug is null)
					{
						Warnings.Add($"Line {Block.Line + 1}: {{{{IssuePages}}}} needs the sprite sheet's File article, as {{{{IssuePages file:<slug>}}}}.");
					}
					foreach (IssuePagesLineProblem Problem in Source.Problems)
					{
						Warnings.Add($"Line {Block.Line + Problem.LineOffset + 1}: this {{{{IssuePages}}}} caption line is ignored: {Problem.Message}");
					}
					foreach (IssuePageCaption Caption in Source.Captions.Where(static x => new StringInfo(x.Caption).LengthInTextElements > IssuePagesSyntax.MaxLengthFor(x)))
					{
						Warnings.Add($"Line {Block.Line + Caption.LineOffset + 1}: the caption for page {Caption.FirstPage}"
							+ (Caption.LastPage == Caption.FirstPage ? "" : $"-{Caption.LastPage}")
							+ $" is longer than the {IssuePagesSyntax.MaxLengthFor(Caption)} characters its mat has room for, so it is cut short.");
					}
					break;
				case IssueThumbnailsDataBlock when IssueThumbnailsData.Parse(Block.RawContent.ToString()) is IssueSpriteProblem Problem:
					Warnings.Add($"Line {Block.Line + 1}: this {{{{IssueThumbnailsData}}}} line cannot be used, so issue pages from this file "
						+ $"will not show. {Problem.Message} Paste the line PdfToSprite wrote for this image again.");
					break;
			}
		}
		return Warnings;
	}
}
