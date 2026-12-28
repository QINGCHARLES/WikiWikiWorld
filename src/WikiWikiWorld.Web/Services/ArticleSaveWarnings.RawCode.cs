using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using System.Text;
using System.Text.RegularExpressions;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>The faults that stop a save, because readers would see the page's source code or lose part of the page.</summary>
public static partial class ArticleSaveWarnings
{
	/// <summary>
	/// Finds directives that would show readers their raw source: an <c>{{IssueContents}}</c> or <c>{{IssueCredits}}</c>
	/// box that cannot be read, and any <c>{{Name …}}</c> the pipeline left as text because it is unclosed, misplaced or
	/// unknown. It also finds boxes that never close, which swallow the rest of the page. The editor and the API refuse a save
	/// that has any.
	/// </summary>
	/// <remarks>Directives shown on purpose in code spans or code blocks are not text, so they are not reported.</remarks>
	/// <param name="Text">The submitted Markdown.</param>
	/// <param name="Pipeline">The site's article pipeline.</param>
	/// <returns>One message per fault, naming its line; empty when the page shows no raw source and hides nothing.</returns>
	public static IReadOnlyList<string> FindRawCode(string? Text, MarkdownPipeline Pipeline)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);
		if (string.IsNullOrWhiteSpace(Text)) return [];

		MarkdownDocument Document = Markdown.Parse(Text, Pipeline);
		List<string> Faults = [.. IssueContentsExtension.FindProblems(Document), .. IssueCreditsExtension.FindProblems(Document)];
		foreach (int Line in FindUnclosedBoxLines(Document, Text))
		{
			Faults.Add($"Line {Line + 1}: this box is not closed with }}}}, so it takes in or hides the text after it.");
		}

		// A block's own inline root is not among its descendants, so it is added to them.
		foreach (ContainerInline Container in Document.Descendants<LeafBlock>()
			.Where(static Block => Block.Inline is not null)
			.SelectMany(static Block => Block.Inline!.Descendants<ContainerInline>().Prepend(Block.Inline!)))
		{
			// A failed directive can be split over neighbouring text runs, so a run is read as a whole.
			StringBuilder Run = new();
			int Line = 0;
			foreach (Inline Child in Container)
			{
				if (Child is LiteralInline Literal)
				{
					if (Run.Length == 0) Line = Literal.Line;
					Run.Append(Literal.Content.AsSpan());
					continue;
				}
				AddRawDirectives(Faults, Run, Line);
			}
			AddRawDirectives(Faults, Run, Line);
		}
		return Faults;
	}

	/// <summary>Joins the faults into the message that explains a refused save.</summary>
	/// <param name="Faults">The faults from <see cref="FindRawCode"/>.</param>
	/// <returns>One message naming every fault.</returns>
	public static string DescribeRefusal(IReadOnlyList<string> Faults) =>
		SharedResource.Format("Not saved, because the page would show raw code or lose text. {0}", string.Join(" ", Faults));

	/// <summary>
	/// Finds the boxes, such as <c>{{CoverCarousel</c> and <c>{{Infobox</c>, that never close. Their parsers read to the end
	/// of the page, so everything after the opening is lost to readers.
	/// </summary>
	/// <remarks>Contents and credits boxes report this themselves, and an unclosed directive in a paragraph shows as text.</remarks>
	/// <param name="Document">The parsed article.</param>
	/// <param name="Text">The Markdown it was parsed from.</param>
	/// <returns>The zero-based line of each unclosed box, in order.</returns>
	private static IEnumerable<int> FindUnclosedBoxLines(MarkdownDocument Document, string Text)
	{
		string[] Lines = Text.Split('\n');
		return Document.Descendants<Block>()
			.Where(static Block => Block is not (IssueContentsBlock or IssueCreditsBlock or ParagraphBlock or CodeBlock))
			.Select(static Block => Block.Line)
			.Distinct()
			.Where(Line => Line < Lines.Length
				&& Lines[Line].TrimStart() is var Opening
				&& Opening.StartsWith("{{", StringComparison.Ordinal)
				&& DirectiveSyntax.FindClosingDelimiter(string.Join('\n', Lines[Line..]).TrimStart(), 2) < 0)
			.Order();
	}

	/// <summary>Reports each directive opening in a run of text, then empties the run.</summary>
	/// <param name="Faults">The list the messages are added to.</param>
	/// <param name="Run">The text between two other inline elements.</param>
	/// <param name="Line">The zero-based line the run starts on.</param>
	private static void AddRawDirectives(List<string> Faults, StringBuilder Run, int Line)
	{
		foreach (Match Directive in RawDirectiveRegex().Matches(Run.ToString()))
		{
			Faults.Add($"Line {Line + 1}: {Directive.Value} shows as text. Check that its name is right, that it closes with "
				+ "}} and that it stands where it is allowed. To show it on purpose, put it in backticks.");
		}
		Run.Clear();
	}

	/// <summary>The opening of a directive: two braces and a capitalised name.</summary>
	[GeneratedRegex(@"\{\{[A-Z][A-Za-z]+")]
	private static partial Regex RawDirectiveRegex();
}
