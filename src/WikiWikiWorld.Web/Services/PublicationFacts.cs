using System.Text.RegularExpressions;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>The public facts extracted from a Magazedia article's parsed Markdown.</summary>
/// <param name="IsIssue">Whether the subject is a single issue of a serial publication.</param>
/// <param name="Lead">A short, plain-text description from the article lead, if available.</param>
/// <param name="Fields">Recognized facts, preserving repeated fields in source order.</param>
/// <param name="Cover">The front cover from the first carousel, if its primary image resolved.</param>
public sealed partial record PublicationFacts(
	bool IsIssue, string? Lead, IReadOnlyList<PublicationFact> Fields, CoverCarouselImage? Cover)
{
	/// <summary>Identifies names that may provide subject facts and their links.</summary>
	private static readonly HashSet<string> FactKeys = new(StringComparer.OrdinalIgnoreCase)
	{
		"ISSN", "Language", "Publisher", "Editor", "Website", "Publication", "Issue",
		"CoverDate", "PrintPublicationDate", "ElectronicPublicationDate"
	};

	/// <summary>Classifies the article and projects public facts from its existing parsed blocks.</summary>
	/// <param name="Document">The enriched article document.</param>
	/// <returns>The subject facts, or null when the article lacks a clear publication subject.</returns>
	internal static PublicationFacts? Extract(MarkdownDocument Document)
	{
		InfoboxBlock[] Boxes = [.. Document.OfType<InfoboxBlock>().Where(Box => GetBoxType(Box).HasValue)];
		bool? BoxIsIssue = Boxes.FirstOrDefault() is { } FirstBox ? GetBoxType(FirstBox) : null;
		HashSet<string> BoxKeys = new(StringComparer.OrdinalIgnoreCase);
		foreach (InfoboxBlock Box in Boxes)
		{
			// A publication may split one infobox across its lead. A repeated field across boxes can describe another subject.
			if (GetBoxType(Box) != BoxIsIssue || Box.Properties.Keys.Any(Key => !BoxKeys.Add(Key))) return null;
		}
		EyebrowType? Eyebrow = Document.GetData(EyebrowExtension.TypeDocumentKey) as EyebrowType?;
		bool? EyebrowIsIssue = Eyebrow switch
		{
			EyebrowType Type when EyebrowExtension.IsPublicationIssue(Type) => true,
			EyebrowType.Magazine or EyebrowType.Zine or EyebrowType.Journal or EyebrowType.Newsletter => false,
			_ => null
		};
		if (Eyebrow.HasValue && !EyebrowIsIssue.HasValue
			|| BoxIsIssue.HasValue && EyebrowIsIssue.HasValue && BoxIsIssue != EyebrowIsIssue
			|| (BoxIsIssue ?? EyebrowIsIssue) is not { } IsIssue)
		{
			return null;
		}

		List<PublicationFact> Fields = [];
		foreach (InfoboxBlock Box in Boxes)
		{
			foreach (InfoboxFactBlock Fact in Box.OfType<InfoboxFactBlock>())
			{
				if (!FactKeys.Contains(Fact.Key)
					|| Box.Schema?.Fields.Any(Field => Field.Key.Equals(Fact.Key, StringComparison.OrdinalIgnoreCase)) != true)
					continue;
				string Value = PlainText(Fact.Inline);
				if (Value.Length == 0 || Value is "?" or "—" || Value.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
					continue;
				string? Link = Fact.Inline?.Descendants<LinkInline>().Where(Item => !Item.IsImage)
					.Select(Item => Item.Url).Take(2).ToArray() is [string OnlyLink] ? OnlyLink : null;
				Fields.Add(new PublicationFact(Fact.Key, Value, Link));
			}
		}

		return new PublicationFacts(IsIssue, ExtractLead(Document), Fields, ExtractCover(Document));
	}

	/// <summary>Extracts the first substantial top-level paragraph as a plain-text preview.</summary>
	/// <param name="Document">The parsed article, including resolved directive nodes.</param>
	/// <returns>A short excerpt without references or markup, when prose is available.</returns>
	internal static string? ExtractLead(MarkdownDocument Document)
	{
		string? Lead = Document.OfType<ParagraphBlock>().Select(Paragraph => PlainText(Paragraph.Inline))
			.FirstOrDefault(Value => Value.Length >= 30);
		if (Lead is not null)
		{
			Lead = Lead[..FindSentenceEnd(Lead)];
			if (Lead.Length > 220)
			{
				int Cut = Lead.LastIndexOf(' ', 219);
				Lead = Lead[..(Cut >= 100 ? Cut : 219)] + "…";
			}
		}
		return Lead;
	}

	/// <summary>Finds where the opening sentence ends, passing over stops that belong to abbreviations, titles and quotations.</summary>
	/// <remarks>When a stop is ambiguous the text runs on, because a description that includes the next sentence still reads
	/// well, while one that ends at "Vol." does not.</remarks>
	/// <param name="Text">Whitespace-normalized prose.</param>
	/// <returns>The index just after the sentence, or the text's length when no clear end is found.</returns>
	private static int FindSentenceEnd(string Text)
	{
		foreach (Match Stop in SentenceBoundary().Matches(Text))
		{
			int End = Stop.Index + Stop.Length;
			if (End == Text.Length)
				return End;

			string Sentence = Text[..End];
			if (HasOpenQuoteOrBracket(Sentence))
				continue;
			if (Stop.ValueSpan is "。" or "！" or "？")
				return End;

			string Next = Text[End..].TrimStart();
			if (End < MinimumSentenceLength || !SentenceOpening().IsMatch(Next))
				continue;
			if (Stop.ValueSpan is "." && Abbreviation().IsMatch(Sentence) && !CommonSentenceOpener().IsMatch(Next))
				continue;
			return End;
		}
		return Text.Length;
	}

	/// <summary>Checks whether text stops partway through a quotation or bracketed aside.</summary>
	/// <param name="Text">The candidate sentence.</param>
	/// <returns>True when a double quotation mark or bracket has not been closed.</returns>
	private static bool HasOpenQuoteOrBracket(string Text) =>
		Text.Count(c => c == '"') % 2 == 1
		|| Text.Count(c => c == '“') > Text.Count(c => c == '”')
		|| Text.Count(c => c is '「' or '『') > Text.Count(c => c is '」' or '』')
		|| Text.Count(c => c is '(' or '（') > Text.Count(c => c is ')' or '）');

	/// <summary>Finds usable front artwork in the first resolved cover carousel.</summary>
	/// <param name="Document">The parsed article after resolving uploaded media.</param>
	/// <returns>The primary cover, excluding placeholders and labeled back covers.</returns>
	internal static CoverCarouselImage? ExtractCover(MarkdownDocument Document)
	{
		CoverCarouselImage? Cover = Document.OfType<CoverCarouselBlock>().FirstOrDefault()?.CachedCoverImages.FirstOrDefault();
		if (Cover is not null && (Cover.ImageUrl.EndsWith("/missing-image.png", StringComparison.OrdinalIgnoreCase)
			|| Cover.AltText.Contains("back cover", StringComparison.OrdinalIgnoreCase)
			|| Cover.Caption?.Contains("back cover", StringComparison.OrdinalIgnoreCase) == true))
		{
			Cover = null;
		}
		return Cover;
	}

	/// <summary>Recognizes a closed, configured infobox that describes a publication subject.</summary>
	/// <param name="Box">A top-level infobox block.</param>
	/// <returns>Whether it describes an issue, or null for other infoboxes.</returns>
	private static bool? GetBoxType(InfoboxBlock Box) =>
		Box is { ClosingPosition: >= 0, Schema: not null } ? Box.TypeName?.ToUpperInvariant() switch
		{
			"PUBLICATION" => false,
			"PUBLICATIONISSUE" => true,
			_ => null
		} : null;

	/// <summary>Reads the one usable field value when the author supplied it unambiguously.</summary>
	/// <param name="Key">The schema field to find.</param>
	/// <returns>The single fact or null for a missing or repeated value.</returns>
	internal PublicationFact? Single(string Key) =>
		Fields.Where(Fact => Fact.Key.Equals(Key, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray() is [PublicationFact Only]
			? Only : null;

	/// <summary>Reads text and links' labels from inline Markdown, leaving citation and footnote nodes out.</summary>
	/// <param name="Container">The parsed inline content.</param>
	/// <returns>Whitespace-normalized text without markup.</returns>
	private static string PlainText(ContainerInline? Container)
	{
		StringBuilder Text = new();
		AppendText(Container, Text);
		return Whitespace().Replace(Text.ToString(), " ").Trim();
	}

	/// <summary>Appends only the inline nodes that contribute readable prose.</summary>
	/// <param name="Container">The current inline container.</param>
	/// <param name="Text">The destination for readable prose.</param>
	private static void AppendText(ContainerInline? Container, StringBuilder Text)
	{
		for (Inline? Node = Container?.FirstChild; Node is not null; Node = Node.NextSibling)
		{
			switch (Node)
			{
				case LiteralInline Literal: Text.Append(Literal.Content.ToString()); break;
				case HtmlEntityInline Entity: Text.Append(Entity.Transcoded.ToString()); break;
				case CodeInline Code: Text.Append(Code.Content); break;
				case LineBreakInline: Text.Append(' '); break;
				case LinkInline { IsImage: false } Link: AppendText(Link, Text); break;
				case EmphasisInline Emphasis: AppendText(Emphasis, Text); break;
			}
		}
	}

	/// <summary>Finds runs of spacing in extracted prose.</summary>
	/// <returns>A matcher for Unicode whitespace.</returns>
	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();

	/// <summary>The fewest characters a Western opening sentence needs; a stop before this usually belongs to a title, as in "Bang!".</summary>
	private const int MinimumSentenceLength = 40;

	/// <summary>Recognizes text that can open a sentence: a capital or uncased letter, unless it starts an issue number or company suffix.</summary>
	/// <returns>A matcher that rejects lowercase words, digits, dashes and continuations such as "No. 4" or "Ltd.".</returns>
	[GeneratedRegex(@"^(?!(?:Vol|No|Nr|Issue|Ltd|Inc)\b)[""“'‘(\[]*[\p{Lu}\p{Lt}\p{Lo}]")]
	private static partial Regex SentenceOpening();

	/// <summary>Recognizes a trailing abbreviation or initials whose stop need not end the sentence.</summary>
	/// <returns>A matcher for numbering terms, titles, company suffixes, single initials and dotted initials.</returns>
	[GeneratedRegex(@"(?<![\p{L}\p{N}])(?:vols?|nos?|nr|iss|pp?|vs|v|st|sgt|mr|mrs|ms|dr|prof|rev|gen|capt|lt|gov|sen|jr|sr|blvd|ave|inc|ltd|co|corp|bros|dept|ed|eds|feat|ft|mt|ca|approx|(?:\p{L}\.)*\p{L})\.$",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex Abbreviation();

	/// <summary>Recognizes words that normally open a new sentence, so "in the U.S. The magazine" still ends at "U.S.".</summary>
	/// <returns>A matcher for common capitalized openers.</returns>
	[GeneratedRegex(@"^(?:The|This|It|Its|A|An|In|On|At|He|She|They|His|Her|Their|Published|Founded|Launched)\b")]
	private static partial Regex CommonSentenceOpener();

	/// <summary>Finds a possible sentence end followed by whitespace, or a CJK sentence stop.</summary>
	/// <returns>A matcher that leaves the punctuation in the summary.</returns>
	[GeneratedRegex(@"[.!?](?=\s|$)|[。！？]")]
	private static partial Regex SentenceBoundary();
}

/// <summary>One plain-text infobox fact and its single link destination, when present.</summary>
/// <param name="Key">The schema field key.</param>
/// <param name="Value">The visible text without footnote markers.</param>
/// <param name="Link">The destination as written in the markup, if the value has exactly one link.</param>
public sealed record PublicationFact(string Key, string Value, string? Link);
