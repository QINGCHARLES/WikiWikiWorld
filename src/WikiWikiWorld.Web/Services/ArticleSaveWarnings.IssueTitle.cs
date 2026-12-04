using System.Text.RegularExpressions;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Issue-title checks for <see cref="ArticleSaveWarnings"/>.
/// </summary>
public static partial class ArticleSaveWarnings
{
	/// <summary>Month names, used to recognise dates in issue designations.</summary>
	private const string MonthPattern = "(?:January|February|March|April|May|June|July|August|September|October|November|December)";

	/// <summary>Season and period names that can head an issue date.</summary>
	private const string SeasonPattern = "(?:Spring|Summer|Autumn|Fall|Winter)";

	/// <summary>
	/// Lists save warnings for the title of an issue article, which follows the house convention
	/// <c>Publication - № N - Vol. X Issue Y - Date</c>: designation parts after spaced hyphens, no parentheses, commas,
	/// dashes, abbreviations or leading zeros, and dates written day first with full years.
	/// </summary>
	/// <remarks>
	/// Only articles whose <c>{{Eyebrow}}</c> names an issue (MAGAZINEISSUE, ZINEISSUE, JOURNALISSUE, NEWSLETTERISSUE)
	/// are checked. The publication part, before the first <c> - </c>, may keep an edition qualifier such as
	/// <c>GQ (UK)</c>, so only the designation after it is examined. When the publication has an
	/// <c>IssueNumbering</c> override such as <c>Issue 01</c>, its running number must take that printed form
	/// (<c>Issue 02</c>, zero-padded to the example's width) instead of <c>№ 2</c>. <c>scripts/issue_titles.py</c>
	/// builds a compliant title, slug and display title from any of these forms. It also reports an infobox
	/// <c>Issue</c> field that differs from the title's numbering parts, such as <c>Issue 35</c> under a title ending
	/// <c>№ 35</c>.
	/// </remarks>
	/// <param name="Title">The saved article title.</param>
	/// <param name="Text">The saved article text, read for its Eyebrow.</param>
	/// <param name="IssueNumbering">The publication's hidden <c>IssueNumbering</c> infobox value, or
	/// <see langword="null"/> when it has none (see <see cref="ReadIssueNumbering"/>).</param>
	/// <returns>One message per convention the title breaks, and one for an infobox <c>Issue</c> that differs from it;
	/// empty for other articles or a compliant title.</returns>
	public static IReadOnlyList<string> FindInIssueTitle(string? Title, string? Text, string? IssueNumbering = null)
	{
		if (string.IsNullOrWhiteSpace(Title) || !IsIssueArticle(Text)) return [];

		const string Prefix = "Issue title: ";
		const string Shape = "Write it as Publication - № N - Vol. X Issue Y - Date, with only the parts the issue has.";
		int Separator = Title.IndexOf(" - ", StringComparison.Ordinal);
		if (Separator < 0)
		{
			return [$"{Prefix}\"{Title}\" has no \" - \" between the publication and the issue designation. {Shape}"];
		}

		string Designation = Title[(Separator + 3)..];
		string[] Parts = Designation.Split(" - ");
		List<string> Warnings = [];

		void Check(bool Broken, string Message)
		{
			if (Broken) Warnings.Add(Prefix + Message);
		}

		// With an override, the part in the publication's printed form ("Issue 02") is the running number: it is
		// checked for its padding here and left out of the number-sign, leading-zero and bare-Issue checks below, so a
		// printed "Issue #01" is not reported as a # sign.
		Match Override = IssueNumbering is null ? Match.Empty : InfoboxExtension.IssueNumberingFormRegex().Match(IssueNumbering.Trim());
		int RunningPart = -1;
		if (Override.Success)
		{
			string PrintedPrefix = Override.Groups["prefix"].Value;
			int Width = Override.Groups["digits"].Value.Length;
			string Example = $"{PrintedPrefix}{"2".PadLeft(Width, '0')}";
			for (int i = 0; i < Parts.Length; i++)
			{
				if (Parts[i].StartsWith("№ ", StringComparison.Ordinal))
				{
					Check(true, $"this publication prints its issue numbers as \"{IssueNumbering}\": write \"{Parts[i]}\" in that form, such as {Example}.");
				}
				else if (Parts[i].StartsWith(PrintedPrefix, StringComparison.Ordinal) && RunningNumberRegex().Match(Parts[i][PrintedPrefix.Length..]) is { Success: true } Number)
				{
					RunningPart = i;
					bool Padded = Number.Groups["n"].Captures.All(Capture => Capture.Value.Length >= Width
						&& (Capture.Value.Length == Width || Capture.Value[0] != '0'));
					Check(!Padded, $"this publication prints its issue numbers as \"{IssueNumbering}\": write \"{Parts[i]}\" with its number zero-padded to {Width} digits, such as {Example}.");
				}
			}
		}

		string Checked = string.Join(" - ", Parts.Where((_, i) => i != RunningPart));
		Check(Designation.IndexOfAny(['(', ')']) >= 0, $"\"{Designation}\" has parentheses. {Shape}");
		Check(Designation.Contains(',', StringComparison.Ordinal), $"\"{Designation}\" has commas. Separate parts with \" - \" and write dates without commas, such as 12 January 2007.");
		Check(DashRegex().IsMatch(Designation), "use a plain hyphen for ranges, not an en or em dash: 3-17 February 2019, Winter 2006-2007.");
		Check(NumberAbbreviationRegex().IsMatch(Checked), "write an issue number as № and the number (№ 81), not No., Nr., Number or #.");
		Check(VolumeFormRegex().IsMatch(Designation), "write a volume as Vol. and an Arabic number, with its issue after it: Vol. 3 Issue 2.");
		Check(LeadingZeroRegex().IsMatch(Checked), "numbers and days take no leading zeros: № 2, Issue 2, 1 February 2014.");
		Check(MonthAbbreviationRegex().IsMatch(Designation), "write month names in full: January 1962, not Jan 1962.");
		Check(MonthFirstDateRegex().IsMatch(Designation), "write dates day first: 22 April 2014, 14-20 February 2011.");
		Check(ShortYearSpanRegex().IsMatch(Designation), "write years in full: Winter 1984-1985.");
		Check(HyphenatedPairRegex().IsMatch(Designation), "join two months or seasons with a slash: January/February 2026, Spring/Summer 2017.");
		for (int i = 0; i < Parts.Length; i++)
		{
			if (i == RunningPart) continue;
			bool YearFollows = i + 1 < Parts.Length && YearOnlyRegex().IsMatch(Parts[i + 1]);
			Check(BareIssueRegex().IsMatch(Parts[i]) && !YearFollows,
				$"\"{Parts[i]}\" is a running number: write it as № and the number. \"Issue\" is kept only inside Vol. X Issue Y, before a year when numbering restarts each year (Issue 2 - 2023), or when the publication's hidden IssueNumbering field sets that form.");
		}

		// The infobox's Issue field repeats the title's numbering parts (№, Vol., Issue, or the publication's printed
		// form), so the box and the heading agree; a date-only designation has none and is not compared.
		string Expected = string.Join(" - ", Parts.Where((Part, i) => i == RunningPart || DesignationPartRegex().IsMatch(Part)));
		Match IssueField = InfoboxIssueFieldRegex().Match(Text!);
		string Value = IssueField.Groups["value"].Value.Trim();
		if (Expected.Length > 0 && Value.Length > 0 && !string.Equals(Value, Expected, StringComparison.Ordinal))
		{
			Warnings.Add($"Infobox Issue: \"{Value}\" is not the title's designation, \"{Expected}\". Write Issue={Expected}, "
				+ "in the same form as the title (issue prompt, section 8).");
		}
		return Warnings;
	}

	/// <summary>Tells whether an article's text marks it as an issue article through its <c>{{Eyebrow}}</c>.</summary>
	/// <param name="Text">The article text; may be null.</param>
	/// <returns><see langword="true"/> for MAGAZINEISSUE, ZINEISSUE, JOURNALISSUE, NEWSLETTERISSUE and similar.</returns>
	public static bool IsIssueArticle(string? Text) => !string.IsNullOrEmpty(Text) && IssueEyebrowRegex().IsMatch(Text);

	/// <summary>
	/// Finds the slug of the publication an issue article belongs to, from the link in its infobox's
	/// <c>Publication</c> field, such as <c>Publication=[*Outlander*](/outlander)</c>.
	/// </summary>
	/// <param name="Text">The issue article's text; may be null.</param>
	/// <returns>The linked slug, or <see langword="null"/> when the field is missing or has no site link.</returns>
	public static string? FindPublicationSlug(string? Text)
	{
		if (string.IsNullOrEmpty(Text)) return null;
		Match Link = PublicationLinkRegex().Match(Text);
		return Link.Success ? Link.Groups["slug"].Value : null;
	}

	/// <summary>
	/// Reads a publication's hidden <c>IssueNumbering</c> infobox value, the printed form of its running issue
	/// number such as <c>Issue 01</c>.
	/// </summary>
	/// <param name="Text">The publication article's text; may be null.</param>
	/// <returns>The value when it has the expected form (a word and an example number); otherwise <see langword="null"/>.</returns>
	public static string? ReadIssueNumbering(string? Text)
	{
		if (string.IsNullOrEmpty(Text)) return null;
		Match Field = IssueNumberingFieldRegex().Match(Text);
		if (!Field.Success) return null;
		string Value = Field.Groups["value"].Value.Trim();
		return InfoboxExtension.IssueNumberingFormRegex().IsMatch(Value) ? Value : null;
	}

	/// <summary>The <c>Publication</c> infobox field's site link: <c>Publication=[*Name*](/slug)</c>.</summary>
	[GeneratedRegex(@"(?m)^\s*Publication\s*=[^\n]*?\]\(/(?<slug>[^)\s#?]+)\)")]
	private static partial Regex PublicationLinkRegex();

	/// <summary>The <c>IssueNumbering</c> infobox line, up to the next field separator or line end.</summary>
	[GeneratedRegex(@"(?m)^\s*IssueNumbering\s*=\s*(?<value>[^|\n]*?)\s*(?:\|#\||$)")]
	private static partial Regex IssueNumberingFieldRegex();

	/// <summary>A running number after the printed word: digits, an optional decimal, or a hyphenated double issue.</summary>
	[GeneratedRegex(@"^(?<n>\d+)(?:\.\d+)?(?:-(?<n>\d+))?$")]
	private static partial Regex RunningNumberRegex();

	/// <summary>An Eyebrow naming an issue type, such as <c>{{Eyebrow MAGAZINEISSUE}}</c>; like the Eyebrow parser, it
	/// ignores case and the spaces, hyphens and underscores in <c>MAGAZINE ISSUE</c>.</summary>
	[GeneratedRegex(@"\{\{Eyebrow\s+[A-Z][A-Z _-]*ISSUE\s*\}\}", RegexOptions.IgnoreCase)]
	private static partial Regex IssueEyebrowRegex();

	/// <summary>En dashes, em dashes and similar dash characters.</summary>
	[GeneratedRegex(@"[‒-―−]")]
	private static partial Regex DashRegex();

	/// <summary>A number written with an abbreviation or sign other than №: No. 5, Nr. 5, Number 5, #5, Nº 5.</summary>
	[GeneratedRegex(@"(?:\b(?:Nos?|Nr|Number|Num)\.?\s*\d|#\s*\d|[Nn][º°]\s*\d)")]
	private static partial Regex NumberAbbreviationRegex();

	/// <summary>A volume written other than <c>Vol. 3</c>: Volume 3, Vol 3, Vol.3, Vol. VIII.</summary>
	[GeneratedRegex(@"\bVolume\b|\bVol(?!\. \d)\b")]
	private static partial Regex VolumeFormRegex();

	/// <summary>A zero-padded number after №, Issue or Vol., or a zero-padded day before a month.</summary>
	[GeneratedRegex(@"(?:№|\bIssue|\bVol\.)\s*0\d|\b0\d " + MonthPattern)]
	private static partial Regex LeadingZeroRegex();

	/// <summary>An abbreviated month name standing on its own: Jan, Feb., Sept.</summary>
	[GeneratedRegex(@"\b(?:Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)\b")]
	private static partial Regex MonthAbbreviationRegex();

	/// <summary>A month followed by a day: April 22 or February 14-20.</summary>
	[GeneratedRegex(MonthPattern + @"\s+\d{1,2}\b")]
	private static partial Regex MonthFirstDateRegex();

	/// <summary>A two-digit year: the end of a span such as 1984-85, or a season's year such as Winter 84.</summary>
	[GeneratedRegex(@"\b(?:1[89]|20)\d\d-\d\d\b|\b" + SeasonPattern + @"\s+\d\d\b")]
	private static partial Regex ShortYearSpanRegex();

	/// <summary>Two months or two seasons joined by a hyphen with no days: March-April, Spring-Summer.</summary>
	[GeneratedRegex(@"\b(?:" + MonthPattern + "-" + MonthPattern + "|" + SeasonPattern + "-" + SeasonPattern + @")\b")]
	private static partial Regex HyphenatedPairRegex();

	/// <summary>A designation part that is only "Issue" and a number.</summary>
	[GeneratedRegex(@"^Issue \d")]
	private static partial Regex BareIssueRegex();

	/// <summary>A designation part that carries numbering: one starting №, Vol. or Issue.</summary>
	[GeneratedRegex(@"^(?:№|Vol\.|Issue\b)")]
	private static partial Regex DesignationPartRegex();

	/// <summary>The infobox <c>Issue</c> line's value, up to the next field separator or line end.</summary>
	[GeneratedRegex(@"(?m)^[ \t]*Issue[ \t]*=[ \t]*(?<value>[^|\n]*?)[ \t]*(?:\|#\||\r?$)")]
	private static partial Regex InfoboxIssueFieldRegex();

	/// <summary>A designation part that is only a four-digit year.</summary>
	[GeneratedRegex(@"^\d{4}$")]
	private static partial Regex YearOnlyRegex();
}
