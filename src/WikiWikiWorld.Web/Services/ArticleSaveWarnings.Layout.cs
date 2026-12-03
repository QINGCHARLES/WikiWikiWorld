using System.Text.RegularExpressions;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Layout checks for <see cref="ArticleSaveWarnings"/>: headings above blocks that print their own, and where an issue
/// article places its contents listing and credits box, and its display title.
/// </summary>
public static partial class ArticleSaveWarnings
{
	/// <summary>Blocks that print their own heading, so a Markdown heading directly above them doubles it.</summary>
	private static readonly (string Marker, string Name)[] SelfHeadedBlocks =
	[
		("{{Citations}}", "{{Citations}}"),
		(IssueContentsParser.Marker, "{{IssueContents}}"),
		(IssueCreditsParser.Marker, "{{IssueCredits}}")
	];

	/// <summary>
	/// Lists layout problems in an article's text: a heading directly above <c>{{Citations}}</c>,
	/// <c>{{IssueContents}}</c> or <c>{{IssueCredits}}</c>, each of which prints its own heading; and, in an issue
	/// article, a DownloadsBox, CoverCarousel or infobox above the lead's first paragraph, no citations at all, an
	/// IssueContents block after the first section heading, or an IssueCredits box with no paragraph after it.
	/// </summary>
	/// <remarks>
	/// The issue prompt places the contents listing at the end of the lead and floats the credits box beside the text of
	/// an early section. A credits box at the end of the article, in a section of its own, floats beside nothing and
	/// reads as a stray card next to the citations. The text should already have fenced code and code spans blanked
	/// (as <see cref="Find"/> does), so examples in code are not reported.
	/// </remarks>
	/// <param name="Text">The saved Markdown, with code blanked but every line break kept.</param>
	/// <param name="OriginalText">The saved Markdown as written, used to tell whether it is an issue article.</param>
	/// <param name="IssueChecks">Whether the issue-article checks may run; <see langword="false"/> for File articles.</param>
	/// <returns>One message per problem, with its line number; empty when there are none.</returns>
	private static List<string> FindLayoutProblems(string Text, string OriginalText, bool IssueChecks)
	{
		List<string> Warnings = [];
		string[] Lines = Text.Split('\n');

		int NextContentLine(int From)
		{
			for (int i = From; i < Lines.Length; i++)
			{
				if (!string.IsNullOrWhiteSpace(Lines[i])) return i;
			}
			return -1;
		}

		int FirstSectionHeading = -1;
		for (int i = 0; i < Lines.Length; i++)
		{
			string Line = Lines[i].Trim();
			if (!HeadingLineRegex().IsMatch(Line)) continue;
			if (FirstSectionHeading < 0) FirstSectionHeading = i;

			int Next = NextContentLine(i + 1);
			if (Next < 0) continue;
			string Following = Lines[Next].TrimStart();
			foreach ((string Marker, string Name) in SelfHeadedBlocks)
			{
				if (Following.StartsWith(Marker, StringComparison.Ordinal))
				{
					Warnings.Add($"Line {i + 1}: the heading \"{Line}\" sits directly above {Name}, which prints its own "
						+ "heading, so the page shows two. Delete the heading.");
					break;
				}
			}
		}

		if (!IssueChecks || !IsIssueArticle(OriginalText)) return Warnings;

		if (FindBoxAboveLead(Lines) is (int BoxLine, string BoxName))
		{
			Warnings.Add($"Line {BoxLine + 1}: {BoxName} comes before the lead's first paragraph. Put the first paragraph "
				+ "directly after the top lines, then the DownloadsBox, CoverCarousel and infobox, in that order (issue "
				+ "prompt, section 6).");
		}

		if (!CitationDirectiveRegex().IsMatch(Text))
		{
			Warnings.Add("This issue article has no {{Citation}}. Cite the pages that support the infobox and each claim in "
				+ "the prose, such as the cover, masthead and contents page, after the infobox and beside the claims "
				+ "(common rules, section 9).");
		}

		int ContentsStart = Text.IndexOf(IssueContentsParser.Marker, StringComparison.Ordinal);
		if (ContentsStart >= 0 && FirstSectionHeading >= 0 && LineOf(Text, ContentsStart) - 1 > FirstSectionHeading)
		{
			Warnings.Add($"Line {LineOf(Text, ContentsStart)}: {{{{IssueContents}}}} comes after the first section heading. "
				+ "Place it at the end of the lead, before the first heading, with no heading of its own.");
		}

		int CreditsStart = Text.IndexOf(IssueCreditsParser.Marker, StringComparison.Ordinal);
		if (CreditsStart >= 0)
		{
			int CreditsEnd = DirectiveSyntax.FindClosingDelimiter(Text, CreditsStart + IssueCreditsParser.Marker.Length);
			if (CreditsEnd >= 0)
			{
				// The box's own source citations may sit between it and the paragraph it floats beside.
				int After = CreditsEnd + 2;
				int Next = NextContentLine(LineOf(Text, After));
				string Following = Next < 0 ? string.Empty : Lines[Next].TrimStart();
				while (Next >= 0 && (Following.StartsWith("{{Citation ", StringComparison.Ordinal) || Following.StartsWith("{{Source ", StringComparison.Ordinal)))
				{
					int CitationStart = Text.IndexOf("{{", After, StringComparison.Ordinal);
					int CitationEnd = CitationStart < 0 ? -1 : DirectiveSyntax.FindClosingDelimiter(Text, CitationStart + 2);
					if (CitationEnd < 0) break;
					After = CitationEnd + 2;
					Next = NextContentLine(LineOf(Text, After));
					Following = Next < 0 ? string.Empty : Lines[Next].TrimStart();
				}
				if (Next < 0 || HeadingLineRegex().IsMatch(Following.Trim()) || Following.StartsWith("{{", StringComparison.Ordinal))
				{
					Warnings.Add($"Line {LineOf(Text, CreditsStart)}: no paragraph follows {{{{IssueCredits}}}}, so the box "
						+ "floats beside nothing. Put it after the first paragraph of an early section, so that section's "
						+ "text runs beside it.");
				}
			}
		}

		return Warnings;
	}

	/// <summary>
	/// Warns when an issue heading omits the publication's displayed name or edition.
	/// </summary>
	/// <remarks>
	/// Logo tokens contribute their fallback text, so a historical asset, a render-mode change, and a text heading
	/// can all identify the same publication. Whitespace is collapsed before comparing. An empty display title
	/// uses the article title and skips this check.
	/// </remarks>
	/// <param name="DisplayTitle">The saved display title; may be null or empty.</param>
	/// <param name="Text">The saved article text, read for its Eyebrow.</param>
	/// <param name="Publication">The issue's publication, or <see langword="null"/> when it was not found.</param>
	/// <returns>A warning when the heading lacks the expected publication prefix, or an empty list.</returns>
	public static IReadOnlyList<string> FindInIssueDisplayTitle(string? DisplayTitle, string? Text, IssuePublication? Publication)
	{
		if (string.IsNullOrWhiteSpace(DisplayTitle) || Publication is null || !IsIssueArticle(Text)) return [];

		string Expected = NormalizePublicationHeading(Publication.DisplayTitle, Publication.Title);
		string Actual = NormalizePublicationHeading(DisplayTitle, FallbackTitle: null);
		if (Actual.Equals(Expected, StringComparison.Ordinal) || Actual.StartsWith(Expected + " ", StringComparison.Ordinal)) return [];

		string Shown(string Value) => Value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
		return [$"Display title: \"{Shown(DisplayTitle)}\" should start with the publication's name and any edition, "
			+ $"\"{Expected}\". Use plain text or a logo token with that fallback name, then put each part "
			+ "of the issue designation on its own line."];
	}

	/// <summary>Reads the displayed words of a heading independently of its logo file, render mode, and line breaks.</summary>
	/// <param name="DisplayTitle">The authored heading, which may contain logo tokens.</param>
	/// <param name="FallbackTitle">The canonical title to use when the authored heading is blank.</param>
	/// <returns>The heading text with whitespace runs collapsed to single spaces.</returns>
	private static string NormalizePublicationHeading(string? DisplayTitle, string? FallbackTitle) =>
		WhitespaceRunRegex().Replace(DisplayTitleHelper.ToPlainText(DisplayTitle, FallbackTitle), " ").Trim();

	/// <summary>
	/// Finds the first side box (DownloadsBox, CoverCarousel or infobox) that an issue article places above its lead's
	/// first paragraph, where the issue prompt forbids them.
	/// </summary>
	/// <remarks>
	/// Lines are read from the top while they belong to directives: header directives such as the ShortDescription and
	/// Eyebrow, boxes, and citation runs, with brace depth tracked so a multi-line block counts as one. The first line
	/// outside a directive is where the lead begins. An article that is all directives reports nothing.
	/// </remarks>
	/// <param name="Lines">The article's lines, with code blanked.</param>
	/// <returns>The zero-based line and name of the first box above the lead, or <see langword="null"/> when there is none.</returns>
	private static (int Line, string Name)? FindBoxAboveLead(string[] Lines)
	{
		(int Line, string Name)? Box = null;
		int Depth = 0;
		for (int i = 0; i < Lines.Length; i++)
		{
			string Line = Lines[i].Trim();
			if (Depth == 0)
			{
				if (Line.Length == 0) continue;
				if (!Line.StartsWith("{{", StringComparison.Ordinal)) return Box;
				foreach (string Marker in LeadBoxMarkers)
				{
					if (Box is null && Line.StartsWith(Marker, StringComparison.Ordinal)) Box = (i, Marker + "}}");
				}
			}
			Depth = Math.Max(0, Depth + Line.AsSpan().Count("{{") - Line.AsSpan().Count("}}"));
		}
		return null;
	}

	/// <summary>Side boxes that the issue prompt places after the lead's first paragraph, never above it.</summary>
	private static readonly string[] LeadBoxMarkers = ["{{DownloadsBox", "{{CoverCarousel", "{{Infobox"];

	/// <summary>A Citation or Source directive, not the <c>{{Citations}}</c> marker.</summary>
	[GeneratedRegex(@"\{\{(?:Citation|Source)\s")]
	private static partial Regex CitationDirectiveRegex();

	/// <summary>A Markdown ATX heading line, such as <c>## References</c>.</summary>
	[GeneratedRegex(@"^#{1,6}\s+\S")]
	private static partial Regex HeadingLineRegex();

	/// <summary>A run of whitespace, line breaks included.</summary>
	[GeneratedRegex(@"\s+")]
	private static partial Regex WhitespaceRunRegex();
}
