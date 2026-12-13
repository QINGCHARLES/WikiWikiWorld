using Markdig;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using System.Text;
using System.Net;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Retains issue contents source so invalid input can be displayed without losing entries.</summary>
/// <param name="Parser">The parser collecting this directive.</param>
public sealed class IssueContentsBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>Gets the complete authored directive, including delimiters.</summary>
	public StringBuilder Source { get; } = new();

	/// <summary>Gets or sets whether a closing delimiter has been encountered.</summary>
	public bool IsClosed { get; set; }
}

/// <summary>Collects standalone issue contents directives in single-line or multiline form.</summary>
public sealed class IssueContentsParser : BlockParser
{
	internal const string Marker = "{{IssueContents";

	/// <summary>Registers the opening brace as the block trigger.</summary>
	public IssueContentsParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		string Line = Processor.Line.ToString();
		if (Processor.IsCodeIndent || !Line.StartsWith(Marker, StringComparison.Ordinal) ||
			(Line.Length > Marker.Length && !char.IsWhiteSpace(Line[Marker.Length]) &&
			 !Line.AsSpan(Marker.Length).StartsWith("}}", StringComparison.Ordinal)))
			return BlockState.None;
		IssueContentsBlock Block = new(this) { Line = Processor.LineIndex, Column = Processor.Column };
		Processor.NewBlocks.Push(Block);
		return AppendLine(Block, Line);
	}

	/// <inheritdoc/>
	public override BlockState TryContinue(BlockProcessor Processor, Block Block)
		=> AppendLine((IssueContentsBlock)Block, Processor.Line.ToString());

	/// <summary>Collects a line and consumes the closing line without emitting a spare paragraph.</summary>
	/// <param name="Block">The directive being collected.</param>
	/// <param name="Line">The current source line.</param>
	/// <returns>The continuation state for Markdig.</returns>
	private static BlockState AppendLine(IssueContentsBlock Block, string Line)
	{
		Block.Source.AppendLine(Line);
		Block.IsClosed = Line.Contains("}}", StringComparison.Ordinal);
		return Block.IsClosed ? BlockState.BreakDiscard : BlockState.Continue;
	}
}

/// <summary>Stores the printed information for one entry, without inferring links or page positions.</summary>
/// <param name="Title">The required entry title.</param>
/// <param name="Kind">Optional printed genre or department tag, such as "fiction" or "interview", shown as a small label above the title.</param>
/// <param name="Description">Optional descriptive copy.</param>
/// <param name="Credit">Optional contributor attribution.</param>
/// <param name="Pages">Optional printed page label or range.</param>
/// <param name="Translation">Optional author-supplied translation of the printed entry into the article's language, kept apart from the transcription.</param>
internal sealed record class IssueContentsEntry(string Title, string? Kind, string? Description, string? Credit, string? Pages, string? Translation);

/// <summary>Preserves an authored section and its entries in source order.</summary>
/// <param name="Title">The section heading, or null for an ungrouped list.</param>
/// <param name="Featured">Whether the section spans the available columns.</param>
/// <param name="Translation">Optional translation of the printed section heading into the article's language.</param>
internal sealed record class IssueContentsGroup(string? Title, bool Featured, string? Translation)
{
	/// <summary>Gets entries in their original order, including repeated titles.</summary>
	public List<IssueContentsEntry> Entries { get; } = [];
}

/// <summary>Renders noninteractive issue contents with escaped text and semantic headings and lists.</summary>
public sealed class IssueContentsRenderer : HtmlObjectRenderer<IssueContentsBlock>
{
	/// <summary>The properties a section header item accepts.</summary>
	private static readonly HashSet<string> GroupKeys = [with(StringComparer.OrdinalIgnoreCase), "Group", "Featured", "Translation"];

	/// <summary>The properties an entry item accepts.</summary>
	private static readonly HashSet<string> EntryKeys = [with(StringComparer.OrdinalIgnoreCase), "Title", "Kind", "Description", "Credit", "Pages", "Translation"];

	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, IssueContentsBlock Block)
	{
		string Source = Block.Source.ToString().TrimEnd();
		List<IssueContentsGroup>? Groups = Parse(Block);
		if (Groups is null)
		{
			Renderer.Write("<pre class=\"issue-contents-error\">").WriteEscape(Source).WriteLine("</pre>");
			BoxSources.WriteParagraph(Renderer, Block);
			return;
		}
		Renderer.WriteLine($"<section class=\"issue-contents\"><h2>{WebUtility.HtmlEncode(SharedResource.Text("In This Issue"))}</h2>");
		Renderer.WriteLine("<div>");
		foreach (IssueContentsGroup Group in Groups)
		{
			Renderer.Write(Group.Featured ? "<div class=\"issue-contents-group issue-contents-featured\">" : "<div class=\"issue-contents-group\">");
			if (Group.Title is not null)
			{
				Renderer.Write("<h3>").WriteEscape(Group.Title);
				if (Group.Translation is not null)
					Renderer.Write(" <span class=\"issue-contents-translation\">").WriteEscape(Group.Translation).Write("</span>");
				Renderer.WriteLine("</h3>");
			}
			Renderer.WriteLine("<ol role=\"list\">");
			foreach (IssueContentsEntry Entry in Group.Entries)
			{
				string Heading = Group.Title is null ? "h3" : "h4";
				Renderer.Write("<li><header>");
				if (Entry.Kind is not null)
					Renderer.Write("<p class=\"issue-contents-kind\">").WriteEscape(Entry.Kind).Write("</p>");
				Renderer.Write("<").Write(Heading).Write(">").WriteEscape(Entry.Title)
					.Write("</").Write(Heading).Write(">");
				if (Entry.Pages is not null)
					Renderer.Write("<span class=\"issue-contents-pages\">p. ").WriteEscape(Entry.Pages).Write("</span>");
				Renderer.WriteLine("</header>");
				if (Entry.Description is not null)
					Renderer.Write("<p class=\"issue-contents-description\">").WriteEscape(Entry.Description).WriteLine("</p>");
				if (Entry.Credit is not null)
					Renderer.Write("<p class=\"issue-contents-credit\">").WriteEscape(Entry.Credit).WriteLine("</p>");
				if (Entry.Translation is not null)
					Renderer.Write("<p class=\"issue-contents-translation\">").WriteEscape(Entry.Translation).WriteLine("</p>");
				Renderer.WriteLine("</li>");
			}
			Renderer.WriteLine("</ol></div>");
		}
		Renderer.WriteLine("</div>");
		BoxSources.WriteFooter(Renderer, Block);
		Renderer.WriteLine("</section>");
	}

	/// <summary>Reads a collected directive the way it renders: closed with <c>}}</c> and every item valid.</summary>
	/// <param name="Block">The collected directive.</param>
	/// <returns>Ordered groups, or null when the box shows its raw source instead.</returns>
	internal static List<IssueContentsGroup>? Parse(IssueContentsBlock Block)
	{
		string Source = Block.Source.ToString().TrimEnd();
		return Block.IsClosed && Source.EndsWith("}}", StringComparison.Ordinal)
			? ParseGroups(Source[IssueContentsParser.Marker.Length..^2]) : null;
	}

	/// <summary>Validates all items before rendering, preserving malformed source instead of dropping data.</summary>
	/// <param name="Payload">The text between the directive delimiters.</param>
	/// <returns>Ordered groups, or null if any item violates the authoring contract.</returns>
	private static List<IssueContentsGroup>? ParseGroups(string Payload)
	{
		if (Payload.Contains("{{", StringComparison.Ordinal) || Payload.Contains("}}", StringComparison.Ordinal))
			return null;
		List<IssueContentsGroup> Groups = [];
		foreach (string Item in Payload.Split("|~|", StringSplitOptions.None))
		{
			Dictionary<string, string> Properties = new(StringComparer.OrdinalIgnoreCase);
			foreach (string Token in Item.Split("|#|", StringSplitOptions.None))
			{
				int Separator = Token.IndexOf('=');
				if (Separator < 1)
					return null;
				string Key = Token[..Separator].Trim();
				string Value = Token[(Separator + 1)..].Trim();
				if (Value.Length == 0 || !Properties.TryAdd(Key, Value))
					return null;
			}
			if (Properties.TryGetValue("Group", out string? GroupTitle))
			{
				bool Featured = false;
				if (!Properties.Keys.All(GroupKeys.Contains) ||
					(Properties.TryGetValue("Featured", out string? FeaturedText) && !bool.TryParse(FeaturedText, out Featured)))
					return null;
				Properties.TryGetValue("Translation", out string? GroupTranslation);
				Groups.Add(new(GroupTitle, Featured, GroupTranslation));
			}
			else
			{
				if (!Properties.TryGetValue("Title", out string? Title) || !Properties.Keys.All(EntryKeys.Contains))
					return null;
				if (Groups.Count == 0)
					Groups.Add(new(null, true, null));
				Properties.TryGetValue("Kind", out string? Kind);
				Properties.TryGetValue("Description", out string? Description);
				Properties.TryGetValue("Credit", out string? Credit);
				Properties.TryGetValue("Pages", out string? Pages);
				Properties.TryGetValue("Translation", out string? Translation);
				Groups[^1].Entries.Add(new(Title, Kind, Description, Credit, Pages, Translation));
			}
		}
		return Groups.Count > 0 && Groups.All(g => g.Entries.Count > 0) ? Groups : null;
	}
}

/// <summary>Adds manually authored issue contents to article Markdown without data lookup or JavaScript.</summary>
public sealed class IssueContentsExtension : IMarkdownExtension
{
	/// <summary>
	/// Reports each <c>{{IssueContents}}</c> box that cannot be read and so shows its raw source on the page instead of
	/// the contents listing, for the save warnings.
	/// </summary>
	/// <param name="Document">The parsed article.</param>
	/// <returns>One message per unreadable box, naming its line; empty when there are none.</returns>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);
		return [.. Document.Descendants<IssueContentsBlock>()
			.Where(static b => IssueContentsRenderer.Parse(b) is null)
			.Select(static b => $"Line {b.Line + 1}: {{{{IssueContents}}}} cannot be read, so the page shows its raw source "
				+ "instead of the contents. Check that it closes with }}, that |~| comes only between items (not before the "
				+ "first or after the last), that every part between |#| is Key=value with a value, that no key repeats in "
				+ "an item, that entries use only Title, Kind, Description, Credit, Pages and Translation and each has a Title, "
				+ "and that every Group has at least one entry.")];
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.BlockParsers.Contains<IssueContentsParser>())
			Pipeline.BlockParsers.Insert(0, new IssueContentsParser());
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer Html && !Html.ObjectRenderers.Contains<IssueContentsRenderer>())
			Html.ObjectRenderers.Insert(0, new IssueContentsRenderer());
	}
}
