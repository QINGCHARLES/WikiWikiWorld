using System.Text.RegularExpressions;
using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// A Markdown inline element representing a pull quote.
/// </summary>
public sealed class PullQuoteInline : LeafInline
{
	/// <summary>
	/// Gets or initializes the text of the quote.
	/// </summary>
	public required string QuoteText { get; init; }

	/// <summary>
	/// Gets or initializes the attribution for the quote.
	/// </summary>
	public string? Attribution { get; init; }
}

/// <summary>
/// Parses the {{PullQuote ...}} inline syntax.
/// </summary>
public sealed partial class PullQuoteInlineParser : InlineParser
{
	private const string MarkerStart = "{{PullQuote ";
	private const string MarkerEnd = "}}";
	private const string AttributeSeparator = "|#|";

	/// <summary>
	/// Initializes a new instance of the <see cref="PullQuoteInlineParser"/> class.
	/// </summary>
	public PullQuoteInlineParser()
	{
		OpeningCharacters = ['{'];
	}

	/// <inheritdoc/>
	public override bool Match(InlineProcessor Processor, ref StringSlice Slice)
	{
		int StartPosition = Slice.Start;
		if (!Slice.MatchLowercase(MarkerStart.ToLowerInvariant()))
		{
			return false;
		}

		Slice.Start += MarkerStart.Length;
		int EndPos = Slice.Text.IndexOf(MarkerEnd, Slice.Start, StringComparison.Ordinal);
		if (EndPos == -1)
		{
			Slice.Start = StartPosition;
			return false;
		}

		string Content = Slice.Text[Slice.Start..EndPos].Trim();

		string QuoteText;
		string? Attribution = null;

		int AttributeStart = Content.IndexOf(AttributeSeparator, StringComparison.Ordinal);
		if (AttributeStart != -1)
		{
			QuoteText = Content[..AttributeStart].Trim();
			Attribution = Content[(AttributeStart + AttributeSeparator.Length)..].Trim();
		}
		else
		{
			Match DashAttributionMatch = TrailingDashAttributionRegex().Match(Content);
			if (DashAttributionMatch.Success)
			{
				QuoteText = DashAttributionMatch.Groups[1].Value.Trim();
				Attribution = DashAttributionMatch.Groups[2].Value.Trim();
			}
			else
			{
				QuoteText = Content;
			}
		}

		QuoteText = TrimOuterQuotes(QuoteText);
		if (!string.IsNullOrWhiteSpace(Attribution))
		{
			Attribution = Attribution.TrimStart('—', '–', '-', ' ').Trim();
		}

		PullQuoteInline InlineElement = new()
		{
			QuoteText = QuoteText,
			Attribution = Attribution
		};

		Processor.Inline = InlineElement;
		Slice.Start = EndPos + MarkerEnd.Length;
		return true;
	}

	/// <summary>
	/// Strips a matching pair of outer straight or curly double quotes from the quote text.
	/// </summary>
	/// <param name="Text">The raw quote text.</param>
	/// <returns>The unquoted text.</returns>
	private static string TrimOuterQuotes(string Text)
	{
		string Trimmed = Text.Trim();
		if (Trimmed.Length >= 2)
		{
			if ((Trimmed.StartsWith('"') && Trimmed.EndsWith('"')) ||
				(Trimmed.StartsWith('“') && Trimmed.EndsWith('”')) ||
				(Trimmed.StartsWith('“') && Trimmed.EndsWith('"')) ||
				(Trimmed.StartsWith('"') && Trimmed.EndsWith('”')))
			{
				return Trimmed[1..^1].Trim();
			}
		}

		return Trimmed;
	}

	/// <summary>
	/// Matches a quote followed by a dash-introduced attribution, either on its own line
	/// (<c>quote⏎— Name</c>) or directly after a closing double quote (<c>"quote" — Name</c>).
	/// Group 1 keeps any closing quote mark so <see cref="TrimOuterQuotes"/> can strip the pair.
	/// </summary>
	[GeneratedRegex(@"^(.*?\S)(?:\s*\r?\n\s*[—–-]\s*|(?<=[""”])\s*[—–-]\s+)(.+)$", RegexOptions.Singleline)]
	private static partial Regex TrailingDashAttributionRegex();
}

/// <summary>
/// Renders a <see cref="PullQuoteInline"/> to HTML.
/// </summary>
public sealed class PullQuoteInlineRenderer : HtmlObjectRenderer<PullQuoteInline>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, PullQuoteInline InlineElement)
	{
		Renderer.Write("<blockquote class=\"pullquote\">");
		WriteContents(Renderer, InlineElement, []);
		Renderer.Write("</blockquote>");
	}

	/// <summary>Writes the quotation and groups its original reference links on the attribution line.</summary>
	/// <remarks>Each curly quote mark gets its own element so the stylesheet can hang it outside the text. The centred
	/// first and last lines then line up on their words instead of being pushed sideways by the marks.</remarks>
	/// <param name="Renderer">The article HTML renderer.</param>
	/// <param name="Quote">The quoted words and optional attribution.</param>
	/// <param name="Citations">Citation occurrences already numbered in source order.</param>
	internal static void WriteContents(HtmlRenderer Renderer, PullQuoteInline Quote, IReadOnlyList<CitationInline> Citations)
	{
		Renderer.Write($"<p><span class=\"quote-open\">\u201c</span>{InlineEmphasis.ToHtml(Quote.QuoteText)}<span class=\"quote-close\">\u201d</span></p>");
		if (string.IsNullOrWhiteSpace(Quote.Attribution) && Citations.Count == 0) return;

		Renderer.Write("<cite>");
		bool HasAttribution = !string.IsNullOrWhiteSpace(Quote.Attribution);
		if (HasAttribution)
		{
			Renderer.Write(InlineEmphasis.ToHtml(Quote.Attribution!));
		}
		for (int i = 0; i < Citations.Count; i++)
		{
			if (HasAttribution || i > 0)
			{
				Renderer.Write(' ');
			}
			Renderer.Write(Citations[i]);
		}
		Renderer.Write("</cite>");
	}
}

/// <summary>A block-level quote with any already numbered citations from its paragraph.</summary>
/// <param name="Quote">The parsed quote and its optional attribution.</param>
/// <param name="Citations">The citation occurrences in source order.</param>
internal sealed class StandalonePullQuoteBlock(PullQuoteInline Quote, IReadOnlyList<CitationInline> Citations) : LeafBlock(null)
{
	/// <summary>Gets the quote and its optional attribution.</summary>
	internal PullQuoteInline Quote { get; } = Quote;

	/// <summary>Gets the original citation occurrences, which retain their bibliography and backlink identifiers.</summary>
	internal IReadOnlyList<CitationInline> Citations { get; } = Citations;
}

/// <summary>Renders the callout outside a paragraph, including source links when present.</summary>
internal sealed class StandalonePullQuoteRenderer : HtmlObjectRenderer<StandalonePullQuoteBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, StandalonePullQuoteBlock Block)
	{
		Renderer.EnsureLine();
		Renderer.Write("<blockquote").WriteAttributes(Block).Write(">");
		PullQuoteInlineRenderer.WriteContents(Renderer, Block.Quote, Block.Citations);
		Renderer.WriteLine("</blockquote>");
	}
}

/// <summary>
/// A Markdig extension that adds support for pull quotes.
/// </summary>
public sealed partial class PullQuoteExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.InlineParsers.Contains<PullQuoteInlineParser>())
		{
			Pipeline.InlineParsers.Add(new PullQuoteInlineParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer HtmlRenderer &&
			!HtmlRenderer.ObjectRenderers.Any(r => r is PullQuoteInlineRenderer))
		{
			HtmlRenderer.ObjectRenderers.Add(new PullQuoteInlineRenderer());
			HtmlRenderer.ObjectRenderers.Add(new StandalonePullQuoteRenderer());
		}
	}

	/// <summary>Promotes a paragraph-leading quote to a block so the browser never needs to close its enclosing paragraph. Adjacent citations move with it.</summary>
	/// <param name="Document">The article document after citation numbering and backlink assignment.</param>
	internal static void PromoteBlocks(MarkdownDocument Document)
	{
		ParagraphBlock[] Candidates = [.. Document.Descendants<ParagraphBlock>()
			.Where(Paragraph => Paragraph.Inline?.FirstChild is PullQuoteInline)];
		foreach (ParagraphBlock Paragraph in Candidates)
		{
			if (Paragraph.Parent is not { } Parent || Paragraph.Inline?.FirstChild is not PullQuoteInline Quote)
			{
				continue;
			}

			List<CitationInline> Citations = [];
			Inline? Item = Quote.NextSibling;
			while (Item is not null)
			{
				if (Item is CitationInline Citation)
				{
					Citations.Add(Citation);
				}
				else if (Item is not LineBreakInline && !(Item is LiteralInline Literal && Literal.Content.IsEmptyOrWhitespace()))
				{
					break;
				}
				Item = Item.NextSibling;
			}

			StandalonePullQuoteBlock Block = new(Quote, Citations) { Span = Paragraph.Span, Line = Paragraph.Line, Column = Paragraph.Column };
			HtmlAttributes Attributes = Block.GetAttributes();
			int Index = Parent.IndexOf(Paragraph);
			if (Item is null)
			{
				Paragraph.TryGetAttributes()?.CopyTo(Attributes);
				Parent[Index] = Block;
			}
			else
			{
				// Keep the remaining prose and its references in the original paragraph.
				while (Paragraph.Inline.FirstChild != Item)
				{
					Paragraph.Inline.FirstChild!.Remove();
				}
				Parent.Insert(Index, Block);
			}
			Attributes.AddClass("pullquote");
		}
	}

	/// <summary>The fewest body paragraphs allowed between two pull quotes.</summary>
	public const int MinParagraphsBetween = 4;

	/// <summary>
	/// Finds pull quotes that sit too close to the previous one. Two pull quotes on one screen read as a stack of boxes,
	/// so the Magazedia prompts ask for at least <see cref="MinParagraphsBetween"/> body paragraphs between them.
	/// </summary>
	/// <param name="Document">The parsed article, with inlines.</param>
	/// <returns>One message per crowded pull quote, naming its line; empty when there are none.</returns>
	/// <remarks>Only top-level paragraphs that hold prose count. Headings, lists, tables and paragraphs made only of
	/// directives (infoboxes, images, other pull quotes) do not.</remarks>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);

		List<string> Problems = [];
		int? ParagraphsSinceQuote = null;
		foreach (Block Block in Document)
		{
			if (Block is not ParagraphBlock { Inline: { } Inlines } Paragraph) continue;
			if (Inlines.Descendants<PullQuoteInline>().Any())
			{
				if (ParagraphsSinceQuote < MinParagraphsBetween)
				{
					Problems.Add($"Line {Paragraph.Line + 1}: this {{{{PullQuote}}}} has only {ParagraphsSinceQuote} body "
						+ $"paragraph(s) after the previous one. Keep at least {MinParagraphsBetween} paragraphs between pull "
						+ "quotes, each in the section that cites it, or use just one.");
				}
				ParagraphsSinceQuote = 0;
			}
			else if (ParagraphsSinceQuote is not null && HasProse(Inlines))
			{
				ParagraphsSinceQuote++;
			}
		}
		return Problems;
	}

	/// <summary>
	/// Finds pull quotes whose words do not appear in the article's own text. A pull quote carries no citation, so the
	/// Magazedia prompts require the same words, or a longer passage holding them, in the prose with their citation.
	/// </summary>
	/// <param name="Document">The parsed article, with inlines and source positions.</param>
	/// <param name="Text">The saved Markdown the document was parsed from.</param>
	/// <returns>One message per pull quote missing from the prose; empty when there are none.</returns>
	/// <remarks>The comparison ignores case, punctuation, emphasis and spacing, and leaves out every directive
	/// (citations, infoboxes and the pull quotes themselves), so only the article's own text can match.</remarks>
	public static IReadOnlyList<string> FindUnquoted(MarkdownDocument Document, string Text)
	{
		ArgumentNullException.ThrowIfNull(Document);
		ArgumentNullException.ThrowIfNull(Text);

		// Inline line numbers are not set by the parser, so each quote reports the line of the paragraph holding it.
		List<(PullQuoteInline Quote, int Line)> Quotes =
		[
			.. Document.Descendants<ParagraphBlock>()
				.Where(Paragraph => Paragraph.Inline is not null)
				.SelectMany(Paragraph => Paragraph.Inline!.Descendants<PullQuoteInline>().Select(Quote => (Quote, Paragraph.Line)))
		];
		if (Quotes.Count == 0) return [];

		string Prose = ComparableText(DirectiveRegex().Replace(Text, " "));
		List<string> Problems = [];
		foreach ((PullQuoteInline Quote, int Line) in Quotes)
		{
			string Words = ComparableText(Quote.QuoteText);
			if (Words.Length > 0 && !Prose.Contains(Words, StringComparison.Ordinal))
			{
				Problems.Add($"Line {Line + 1}: this {{{{PullQuote}}}}'s words are not in the article text. Quote the "
					+ "same words, with their citation, in the prose of its section, or remove the pull quote.");
			}
		}
		return Problems;
	}

	/// <summary>
	/// Finds pull quotes with no bold phrase. The Magazedia prompts ask writers to bold the phrase that carries the
	/// point, which renders in heavy capitals; a quote with none is usually an oversight, though not always wrong.
	/// </summary>
	/// <param name="Document">The parsed article, with inlines.</param>
	/// <returns>One message per pull quote with nothing in bold, naming its line; empty when there are none.</returns>
	/// <remarks>Bold is detected the way the quote renders, through <see cref="InlineEmphasis.ToHtml"/>, so an
	/// unclosed <c>**</c> counts as no bold.</remarks>
	public static IReadOnlyList<string> FindUnbolded(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);

		// Inline line numbers are not set by the parser, so each quote reports the line of the paragraph holding it.
		return [.. Document.Descendants<ParagraphBlock>()
			.Where(static Paragraph => Paragraph.Inline is not null)
			.SelectMany(static Paragraph => Paragraph.Inline!.Descendants<PullQuoteInline>()
				.Where(static Quote => !InlineEmphasis.ToHtml(Quote.QuoteText).Contains("<strong>", StringComparison.Ordinal))
				.Select(_ => $"Line {Paragraph.Line + 1}: this {{{{PullQuote}}}} has nothing in bold. Check it: bold the "
					+ "phrase that carries the point, or leave it as it is if no phrase stands out."))];
	}

	/// <summary>
	/// Reduces text to lower-case letters and digits separated by single spaces, so formatting cannot hide a match.
	/// </summary>
	/// <param name="Value">The text to reduce.</param>
	/// <returns>The comparable form, with a leading and trailing space so matches fall on word boundaries.</returns>
	private static string ComparableText(string Value) =>
		" " + NonWordRegex().Replace(Value.ToLowerInvariant(), " ").Trim() + " ";

	/// <summary>Any <c>{{…}}</c> directive, lazily matched, including ones that span lines.</summary>
	[GeneratedRegex(@"\{\{.*?\}\}", RegexOptions.Singleline)]
	private static partial Regex DirectiveRegex();

	/// <summary>Runs of characters that are neither letters nor digits, including apostrophes.</summary>
	[GeneratedRegex(@"[^\p{L}\p{N}]+")]
	private static partial Regex NonWordRegex();

	/// <summary>
	/// Tells a prose paragraph from one made only of directives, which parse as leaf inlines with no literal text.
	/// </summary>
	/// <param name="Inlines">The paragraph's inline content.</param>
	/// <returns><see langword="true"/> when the paragraph contains visible literal text.</returns>
	private static bool HasProse(ContainerInline Inlines) =>
		Inlines.Descendants<LiteralInline>().Any(Literal => !Literal.Content.IsEmptyOrWhitespace());
}
