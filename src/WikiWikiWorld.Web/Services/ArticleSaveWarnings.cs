using Markdig;
using Markdig.Syntax;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using System.Text.RegularExpressions;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Finds problems an author should fix in an article that has just been saved. The save always succeeds; the API
/// returns these messages in <c>Warnings</c> and the web editor shows them once on the saved article.
/// </summary>
/// <remarks>
/// Besides the infobox checks in <see cref="InfoboxExtension.FindProblems"/>, misplaced hatnotes
/// (<see cref="HatnoteExtension.FindProblems"/>), invalid image options (<see cref="ImageExtension.FindProblems"/>),
/// crowded pull quotes (<see cref="PullQuoteExtension.FindProblems"/>), pull quotes with nothing in bold
/// (<see cref="PullQuoteExtension.FindUnbolded"/>), carousel covers with no alt text
/// (<see cref="CoverCarouselExtension.FindProblems"/>), <c>{{IssuePages}}</c> with no file and unreadable
/// <c>{{IssueThumbnailsData}}</c> lines (<see cref="IssuePagesExtension.FindProblems"/>), <c>{{IssueContents}}</c> and
/// <c>{{IssueCredits}}</c> boxes that cannot be read and show their raw source (<see cref="IssueContentsExtension.FindProblems"/>,
/// <see cref="IssueCreditsExtension.FindProblems"/>), Eyebrows that show no label or are not in canonical form, and
/// issue infoboxes with no issue Eyebrow (<see cref="EyebrowExtension.FindProblems"/>), and <c>{{CategoryMembers}}</c> markers that show as text or
/// repeat (<see cref="CategoryMembersExtension.FindProblems"/>), it reports citations without a bibliography and MediaWiki syntax that shows as text
/// (<see cref="FindMediaWikiSyntax"/>), layout problems (<see cref="FindLayoutProblems"/>: a heading above a block that prints its own, and an
/// issue article's contents listing or credits box out of place), catalogue numbers written into the text (ISSN, ISBN, postal registration, LCCN, OCLC, company number),
/// email addresses (which
/// articles include only when the address itself is notable), YouTube addresses and raw channel IDs written into the
/// text instead of <c>{{YouTubeLink}}</c>, and <c>{{YouTubeLink}}</c> and <c>{{InstagramLink}}</c> directives that do
/// not validate. Fenced code, code spans and the payloads of <c>{{Citation}}</c>, <c>{{Source}}</c>, <c>{{YouTube}}</c>
/// and <c>{{Instagram}}</c>, where addresses
/// belong, are not checked.
/// </remarks>
public static partial class ArticleSaveWarnings
{
	/// <summary>Temporary messages from the editor for the next view of the saved page.</summary>
	public const string SaveWarningsTempDataKey = "SaveWarnings";

	/// <summary>Identifies which current article or profile may display the messages.</summary>
	public const string SaveWarningsSlugTempDataKey = "SaveWarningsSlug";

	/// <summary>Consumes pending editor warnings once, including when the reader navigated elsewhere.</summary>
	/// <param name="TempData">The current browser's temporary page data.</param>
	/// <param name="CurrentSlug">The displayed slug, or null for a dated revision.</param>
	/// <returns>Messages only when viewing the page that was just saved.</returns>
	public static IReadOnlyList<string> Consume(ITempDataDictionary? TempData, string? CurrentSlug)
	{
		if (TempData is null || !TempData.ContainsKey(SaveWarningsTempDataKey))
			return [];

		string? SavedSlug = TempData[SaveWarningsSlugTempDataKey] as string;
		return TempData[SaveWarningsTempDataKey] is string[] Warnings
			&& !string.IsNullOrWhiteSpace(SavedSlug)
			&& SavedSlug.Equals(CurrentSlug, StringComparison.OrdinalIgnoreCase)
			? Warnings : [];
	}

	/// <summary>Directives whose payloads may legitimately hold web addresses.</summary>
	private static readonly string[] AddressDirectiveMarkers = ["{{Citation ", "{{Source ", "{{YouTube ", "{{Instagram "];

	/// <summary>
	/// Lists every save warning for an article's text.
	/// </summary>
	/// <param name="Text">The saved Markdown.</param>
	/// <param name="Pipeline">The site's article pipeline, used to parse infoboxes as they render.</param>
	/// <param name="Catalog">The infobox schemas loaded at startup.</param>
	/// <param name="SiteId">The site the article belongs to.</param>
	/// <param name="IssueChecks">Whether an issue Eyebrow turns on the issue-article layout checks. Pass
	/// <see langword="false"/> for File and other non-article types: a cover File article carries an issue Eyebrow but
	/// has no lead, infobox or citations.</param>
	/// <returns>One plain-English message per problem, infobox, hatnote, image and pull-quote problems first, then layout
	/// problems; empty when there are none or the text is blank.</returns>
	public static IReadOnlyList<string> Find(string? Text, MarkdownPipeline Pipeline, InfoboxSchemaCatalog Catalog, int SiteId, bool IssueChecks = true)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);
		ArgumentNullException.ThrowIfNull(Catalog);
		if (string.IsNullOrWhiteSpace(Text)) return [];

		MarkdownDocument Document = Markdown.Parse(Text, Pipeline);
		List<string> Warnings =
		[
			.. InfoboxExtension.FindProblems(Document, Catalog, SiteId),
			.. HatnoteExtension.FindProblems(Document),
			.. ImageExtension.FindProblems(Document),
			.. PullQuoteExtension.FindProblems(Document),
			.. PullQuoteExtension.FindUnquoted(Document, Text),
			.. PullQuoteExtension.FindUnbolded(Document),
			.. CoverCarouselExtension.FindProblems(Document),
			.. TimelineExtension.FindProblems(Document),
			.. IssuePagesExtension.FindProblems(Document),
			.. IssueContentsExtension.FindProblems(Document),
			.. IssueCreditsExtension.FindProblems(Document),
			.. EyebrowExtension.FindProblems(Document, IssueChecks)
		];

		if (!Document.Descendants<CitationsBlock>().Any())
		{
			// The renderer also numbers citations inside the displayed footnotes.
			FootnoteExtension.ReprocessFootnotes(Document, Pipeline);
			if (Document.Descendants<CitationInline>().Any())
			{
				Warnings.Add("The citation numbers have no bibliography to link to. Add {{Citations}} on its own line near the end of the article.");
			}
		}

		// Masking with spaces keeps every remaining character at its original position, so line numbers stay right.
		char[] Prose = Text.ToCharArray();
		foreach (Match Code in FencedCodeRegex().Matches(Text)) Mask(Prose, Code.Index, Code.Length);
		foreach (Match Code in CodeSpanRegex().Matches(new string(Prose))) Mask(Prose, Code.Index, Code.Length);

		string Current = new(Prose);
		Warnings.AddRange(FindLayoutProblems(Current, Text, IssueChecks));
		Warnings.AddRange(CategoryMembersExtension.FindProblems(Current, Text, Document.Descendants<CategoryMembersBlock>().Count()));
		foreach (string Marker in AddressDirectiveMarkers) MaskDirectives(Prose, Current, Marker);

		Current = new string(Prose);
		Warnings.AddRange(FindMediaWikiSyntax(Current, Text));
		Warnings.AddRange(FindInvalidLinkDirectives(Prose, Current, Text, YouTubeLinkParser.MarkerStart,
			static Payload => YouTubeLinkParser.TryParsePayload(Payload, out _, out string? Problem) ? null : Problem));
		Warnings.AddRange(FindInvalidLinkDirectives(Prose, Current, Text, InstagramLinkParser.MarkerStart,
			static Payload => InstagramLinkParser.TryParsePayload(Payload, out _, out string? Problem) ? null : Problem));

		Current = new string(Prose);
		foreach (Match Address in YouTubeAddressRegex().Matches(Current))
		{
			Warnings.Add($"Line {LineOf(Text, Address.Index)}: {Address.Value} is a YouTube address in the text. "
				+ "Name the video or channel with {{YouTubeLink Video=…, Channel=… or Handle=… |#| Label=…}}, "
				+ "or cite it with {{Citation … |#| url=…}}.");
			Mask(Prose, Address.Index, Address.Length);
		}

		Current = new string(Prose);
		foreach (Match ChannelId in ChannelIdRegex().Matches(Current))
		{
			Warnings.Add($"Line {LineOf(Text, ChannelId.Index)}: {ChannelId.Value} looks like a raw YouTube channel ID. "
				+ $"Write {{{{YouTubeLink Channel={ChannelId.Value} |#| Label=…}}}} with the channel's name instead.");
		}

		foreach (Match Email in EmailRegex().Matches(Current))
		{
			Warnings.Add($"Line {LineOf(Text, Email.Index)}: {Email.Value} is an email address. Remove it unless the "
				+ "address itself is notable, such as one printed as part of the publication's identity.");
		}

		foreach (Match Number in CatalogueNumberRegex().Matches(Current))
		{
			Warnings.Add($"Line {LineOf(Text, Number.Index)}: \"{Number.Value}\" is a catalogue number in the text. Put "
				+ "ISSNs in the infobox and leave other catalogue numbers to citations. Keep one in the text only when "
				+ "the number itself is the fact, such as an ISSN change or a printed misprint.");
		}

		return Warnings;
	}

	/// <summary>
	/// Lists save warnings for an article's display title, which is plain text: Markdown emphasis such as
	/// <c>*Milk*</c> or <c>_Milk_</c> is not rendered there, so the heading shows the asterisks or underscores.
	/// </summary>
	/// <remarks>
	/// Logo tokens (<c>[[Fallback|#|file-slug]]</c>) are skipped, so a fallback such as <c>Wallpaper*</c> is not
	/// reported, and a lone marker that is part of a name is not emphasis.
	/// </remarks>
	/// <param name="DisplayTitle">The saved display title; may be null or empty.</param>
	/// <returns>One message per emphasised span, naming the plain-text replacement; empty when there are none.</returns>
	public static IReadOnlyList<string> FindInDisplayTitle(string? DisplayTitle)
	{
		if (string.IsNullOrWhiteSpace(DisplayTitle)) return [];

		string WithoutLogos = DisplayTitleHelper.LogoTokenRegex().Replace(DisplayTitle, " ");
		List<string> Warnings = [];
		foreach (Match Emphasis in DisplayTitleEmphasisRegex().Matches(WithoutLogos))
		{
			Warnings.Add($"Display title: \"{Emphasis.Value}\" is Markdown emphasis, but the display title is plain text, "
				+ $"so the heading shows the {(Emphasis.Value[0] == '*' ? "asterisks" : "underscores")}. "
				+ $"Write \"{Emphasis.Groups["text"].Value}\" instead.");
		}
		return Warnings;
	}

	/// <summary>
	/// Finds MediaWiki markup, which this site does not render, so it shows as text: <c>[[Title|slug]]</c> links,
	/// <c>== Heading ==</c> headings and apostrophe emphasis (two for italics, three for bold).
	/// </summary>
	/// <remarks>
	/// Logo tokens (<c>[[Fallback|#|file-slug]]</c>) are not links and do not match. The caller masks code and the
	/// payloads of citations first, so markup quoted there is not reported.
	/// </remarks>
	/// <param name="Text">The article text with code and citation payloads blanked out.</param>
	/// <param name="OriginalText">The saved Markdown, for line numbers.</param>
	/// <returns>One message per piece of MediaWiki markup, naming the Markdown to write instead.</returns>
	private static IEnumerable<string> FindMediaWikiSyntax(string Text, string OriginalText)
	{
		foreach (Match Link in MediaWikiLinkRegex().Matches(Text))
		{
			string Label = Link.Groups["label"].Value.Trim();
			string Slug = Link.Groups["slug"].Success ? Link.Groups["slug"].Value.Trim() : SlugHelper.GenerateSlug(Label);
			yield return $"Line {LineOf(OriginalText, Link.Index)}: {Link.Value} is a MediaWiki link, which shows as text "
				+ $"here. Write a Markdown link, [{Label}](/{Slug}), with a publication's name in italics inside the "
				+ $"brackets ([*{Label}*](/{Slug})), after checking that the article exists.";
		}

		foreach (Match Heading in MediaWikiHeadingRegex().Matches(Text))
		{
			string Hashes = new('#', Heading.Groups["marks"].Length);
			yield return $"Line {LineOf(OriginalText, Heading.Index)}: \"{Heading.Value.Trim()}\" is a MediaWiki heading, "
				+ $"which shows as text here. Write \"{Hashes} {Heading.Groups["text"].Value}\".";
		}

		foreach (Match Emphasis in MediaWikiEmphasisRegex().Matches(Text))
		{
			string Marker = Emphasis.Groups["marks"].Length == 3 ? "**" : "*";
			yield return $"Line {LineOf(OriginalText, Emphasis.Index)}: {Emphasis.Value} is MediaWiki emphasis, which shows "
				+ $"the apostrophes here. Write {Marker}{Emphasis.Groups["text"].Value}{Marker}.";
		}
	}

	/// <summary>
	/// Reports inline link directives such as <c>{{YouTubeLink}}</c> that are unclosed or do not validate, and blanks out
	/// each closed one so its address is not reported again as an address written into the text.
	/// </summary>
	/// <param name="Prose">The characters being masked, changed in place.</param>
	/// <param name="Current">The masked text as a string, for searching.</param>
	/// <param name="Text">The original Markdown, for line numbers.</param>
	/// <param name="MarkerStart">The directive's opening marker, such as <c>{{YouTubeLink </c>.</param>
	/// <param name="FindProblem">Returns why a payload is invalid, or <see langword="null"/> when it is valid.</param>
	/// <returns>One message per unclosed or invalid directive, in source order.</returns>
	private static List<string> FindInvalidLinkDirectives(char[] Prose, string Current, string Text, string MarkerStart,
		Func<string, string?> FindProblem)
	{
		List<string> Warnings = [];
		string Name = MarkerStart[2..].TrimEnd();
		for (int Start = Current.IndexOf(MarkerStart, StringComparison.Ordinal); Start >= 0;
			Start = Current.IndexOf(MarkerStart, Start + 1, StringComparison.Ordinal))
		{
			int PayloadStart = Start + MarkerStart.Length;
			int End = DirectiveSyntax.FindClosingDelimiter(Current, PayloadStart);
			if (End < 0)
			{
				Warnings.Add($"Line {LineOf(Text, Start)}: {{{{{Name} is not closed with }}}}, so it shows as text.");
				continue;
			}
			if (FindProblem(Current[PayloadStart..End]) is string Problem)
			{
				Warnings.Add($"Line {LineOf(Text, Start)}: this {{{{{Name}}}}} shows as text. {Problem}");
			}
			Mask(Prose, Start, End + 2 - Start);
		}

		return Warnings;
	}

	/// <summary>
	/// Blanks out each directive that starts with <paramref name="Marker"/>, through its matching closing braces.
	/// </summary>
	/// <param name="Prose">The characters being masked, changed in place.</param>
	/// <param name="Source">The same text as a string, for searching.</param>
	/// <param name="Marker">The directive's opening marker, such as <c>{{Citation </c>.</param>
	private static void MaskDirectives(char[] Prose, string Source, string Marker)
	{
		for (int Start = Source.IndexOf(Marker, StringComparison.Ordinal); Start >= 0;
			Start = Source.IndexOf(Marker, Start + 1, StringComparison.Ordinal))
		{
			int End = DirectiveSyntax.FindClosingDelimiter(Source, Start + Marker.Length);
			if (End >= 0) Mask(Prose, Start, End + 2 - Start);
		}
	}

	/// <summary>
	/// Replaces a range with spaces, keeping line breaks so later line numbers do not move.
	/// </summary>
	/// <param name="Prose">The characters being masked, changed in place.</param>
	/// <param name="Start">The first position to blank.</param>
	/// <param name="Length">How many characters to blank.</param>
	private static void Mask(char[] Prose, int Start, int Length)
	{
		for (int i = Start; i < Start + Length && i < Prose.Length; i++)
		{
			if (Prose[i] is not ('\n' or '\r')) Prose[i] = ' ';
		}
	}

	/// <summary>
	/// Gives the one-based line number of a position in the text.
	/// </summary>
	/// <param name="Text">The saved Markdown.</param>
	/// <param name="Position">A zero-based character position.</param>
	/// <returns>The line the position is on, counting from 1.</returns>
	private static int LineOf(string Text, int Position) => Text.AsSpan(0, Position).Count('\n') + 1;

	/// <summary>Fenced code blocks opened by three or more backticks or tildes, through the matching fence.</summary>
	[GeneratedRegex(@"^[ ]{0,3}(`{3,}|~{3,})[^\n]*\n.*?^[ ]{0,3}\1[ \t]*$", RegexOptions.Multiline | RegexOptions.Singleline)]
	private static partial Regex FencedCodeRegex();

	/// <summary>Inline code spans: a backtick run, its content, and a closing run of the same length.</summary>
	[GeneratedRegex(@"(?<!`)(`+)(?!`).+?(?<!`)\1(?!`)", RegexOptions.Singleline)]
	private static partial Regex CodeSpanRegex();

	/// <summary>Web addresses on youtube.com, m.youtube.com or youtu.be, with or without a scheme.</summary>
	[GeneratedRegex(@"(?:https?://)?(?:www\.|m\.)?(?:youtube\.com|youtu\.be)/[^\s)\]|>""]+", RegexOptions.IgnoreCase)]
	private static partial Regex YouTubeAddressRegex();

	/// <summary>A YouTube channel ID standing on its own: UC followed by 22 URL-safe base64 characters.</summary>
	[GeneratedRegex(@"(?<![\w-])UC[A-Za-z0-9_-]{22}(?![\w-])")]
	private static partial Regex ChannelIdRegex();

	/// <summary>
	/// A catalogue number written into prose: an ISSN, ISBN, USPS postal registration, LCCN, OCLC or UK company number
	/// with its digits. Infobox keys such as <c>ISSN=</c> do not match, because a space or colon must follow the label.
	/// </summary>
	[GeneratedRegex(@"\b(?:ISSN:?\s+\d{4}-?\d{3}[\dXx]\b|ISBN(?:-1[03])?:?\s+[\d][\d\- ]{8,15}[\dXx]\b|USPS\s+\d{3}-?\d{3}\b|(?:LCCN|OCLC):?\s+\d{6,}\b|Company No\.?\s+[A-Z]{0,2}\d{6,8}\b)")]
	private static partial Regex CatalogueNumberRegex();

	/// <summary>
	/// Markdown emphasis on one line: one or two asterisks or underscores around text that starts and ends with a
	/// non-space, not joined to a word on either side.
	/// </summary>
	[GeneratedRegex(@"(?<![\w*\\])(?<marker>\*{1,2}|_{1,2})(?=[^\s*_])(?<text>[^\n]+?)(?<=[^\s*_\\])\k<marker>(?![\w*])")]
	private static partial Regex DisplayTitleEmphasisRegex();

	/// <summary>An email address; the character before it may not be part of an address or a URL path.</summary>
	[GeneratedRegex(@"(?<![\w.%+/@-])[\w.%+-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}")]
	private static partial Regex EmailRegex();

	/// <summary>
	/// A MediaWiki link: <c>[[Label]]</c> or <c>[[Label|target]]</c> on one line. A target holding <c>#</c> or a
	/// further <c>|</c> does not match, so logo tokens such as <c>[[Fallback|#|file-slug]]</c> are left alone.
	/// </summary>
	[GeneratedRegex(@"\[\[(?<label>[^\[\]|\n]+)(?:\|(?<slug>[^\[\]|#\n]+))?\]\]")]
	private static partial Regex MediaWikiLinkRegex();

	/// <summary>A MediaWiki heading: a line wrapped in matching runs of two to six equals signs.</summary>
	[GeneratedRegex(@"^[ \t]*(?<marks>={2,6})[ \t]*(?<text>[^=\n]+?)[ \t]*\k<marks>[ \t]*$", RegexOptions.Multiline)]
	private static partial Regex MediaWikiHeadingRegex();

	/// <summary>
	/// MediaWiki emphasis on one line: two or three apostrophes around text that starts and ends with a non-space, not
	/// joined to a word or another apostrophe on either side.
	/// </summary>
	[GeneratedRegex(@"(?<!['\w])(?<marks>'{2,3})(?=[^'\s])(?<text>[^'\n]+?)(?<=[^'\s])\k<marks>(?!['\w])")]
	private static partial Regex MediaWikiEmphasisRegex();
}
