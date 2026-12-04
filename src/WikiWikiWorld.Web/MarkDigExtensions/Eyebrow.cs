using System.Collections.Frozen;
using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// The supported eyebrow types that map to display labels.
/// </summary>
public enum EyebrowType
{
	/// <summary>A generic magazine article.</summary>
	Magazine,

	/// <summary>A specific magazine issue.</summary>
	MagazineIssue,

	/// <summary>A franchise spanning related publications or media.</summary>
	Franchise,

	/// <summary>An independently produced zine publication.</summary>
	Zine,

	/// <summary>A scholarly, professional, or literary journal.</summary>
	Journal,

	/// <summary>A person associated with publications or their creation.</summary>
	Person,

	/// <summary>A company or organization that publishes publications.</summary>
	Publisher,

	/// <summary>An association, institution, or other organization.</summary>
	Organization,

	/// <summary>A specific issue of a zine publication.</summary>
	ZineIssue,

	/// <summary>A specific issue of a scholarly, professional, or literary journal.</summary>
	JournalIssue,

	/// <summary>A newsletter publication distributed to its subscribers or members.</summary>
	Newsletter,

	/// <summary>A specific issue of a newsletter publication.</summary>
	NewsletterIssue,

	/// <summary>A feature-length or theatrical film.</summary>
	Movie,

	/// <summary>A short film production.</summary>
	ShortFilm,

	/// <summary>A television, web, or film series.</summary>
	Series,

	/// <summary>An individual episode of a series.</summary>
	Episode,

	/// <summary>A film or television production studio.</summary>
	Studio,

	/// <summary>A film or media distribution company.</summary>
	Distributor,

	/// <summary>A film festival or media event.</summary>
	Festival,

	/// <summary>A film or media award or ceremony.</summary>
	Award
}

/// <summary>
/// A Markdig extension that extracts an eyebrow label from the document.
/// Authors add <c>{{Eyebrow TYPE}}</c> to display a label between the header image and the title.
/// </summary>
public sealed class EyebrowExtension : IMarkdownExtension
{
	/// <summary>
	/// The document metadata key used to store the eyebrow display label.
	/// </summary>
	public const string DocumentKey = "Eyebrow";

	/// <summary>
	/// The document metadata key used to store the parsed <see cref="EyebrowType"/>, so callers can act on the type rather than its label.
	/// </summary>
	public const string TypeDocumentKey = "EyebrowType";

	/// <summary>
	/// Maps each <see cref="EyebrowType"/> to its human-readable display label.
	/// </summary>
	// The labels are translation keys (Enrich looks them up); listed for scripts/localization.py:
	// l10n: "Magazine", "Magazine Issue", "Franchise", "Zine", "Journal", "Person", "Publisher", "Organization", "Zine Issue", "Journal Issue", "Newsletter", "Newsletter Issue", "Movie", "Short Film", "Series", "Episode", "Studio", "Distributor", "Festival", "Award"
	private static readonly FrozenDictionary<EyebrowType, string> DisplayLabels = new Dictionary<EyebrowType, string>
	{
		[EyebrowType.Magazine] = "Magazine",
		[EyebrowType.MagazineIssue] = "Magazine Issue",
		[EyebrowType.Franchise] = "Franchise",
		[EyebrowType.Zine] = "Zine",
		[EyebrowType.Journal] = "Journal",
		[EyebrowType.Person] = "Person",
		[EyebrowType.Publisher] = "Publisher",
		[EyebrowType.Organization] = "Organization",
		[EyebrowType.ZineIssue] = "Zine Issue",
		[EyebrowType.JournalIssue] = "Journal Issue",
		[EyebrowType.Newsletter] = "Newsletter",
		[EyebrowType.NewsletterIssue] = "Newsletter Issue",
		[EyebrowType.Movie] = "Movie",
		[EyebrowType.ShortFilm] = "Short Film",
		[EyebrowType.Series] = "Series",
		[EyebrowType.Episode] = "Episode",
		[EyebrowType.Studio] = "Studio",
		[EyebrowType.Distributor] = "Distributor",
		[EyebrowType.Festival] = "Festival",
		[EyebrowType.Award] = "Award"
	}.ToFrozenDictionary();

	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.BlockParsers.Contains<EyebrowBlockParser>())
		{
			Pipeline.BlockParsers.Add(new EyebrowBlockParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer HtmlRendererInstance &&
			!HtmlRendererInstance.ObjectRenderers.Contains<EyebrowRenderer>())
		{
			HtmlRendererInstance.ObjectRenderers.Add(new EyebrowRenderer());
		}
	}

	/// <summary>
	/// Extracts the eyebrow type from the parsed document and stores both the display label and the type in metadata.
	/// Only the first valid <see cref="EyebrowBlock"/> is used; unknown types and duplicates are ignored.
	/// </summary>
	/// <param name="Document">The parsed markdown document.</param>
	public static void Enrich(MarkdownDocument Document)
	{
		EyebrowBlock? Block = Document.Descendants<EyebrowBlock>().FirstOrDefault(x => !x.IsMalformed);
		if (Block is not null && DisplayLabels.TryGetValue(Block.Type, out string? Label))
		{
			// The stored label is for display, so it is in the request's UI language (the English label is the key).
			Document.SetData(DocumentKey, SharedResource.Text(Label));
			Document.SetData(TypeDocumentKey, Block.Type);
		}
	}

	/// <summary>
	/// Determines whether an eyebrow marks a single issue of a publication, which is the kind of article
	/// a reader could hold a copy of and upload.
	/// </summary>
	/// <param name="Type">The eyebrow type to test.</param>
	/// <returns><see langword="true"/> for magazine, zine, journal and newsletter issues; otherwise <see langword="false"/>.</returns>
	public static bool IsPublicationIssue(EyebrowType Type) =>
		Type is EyebrowType.MagazineIssue or EyebrowType.ZineIssue or EyebrowType.JournalIssue or EyebrowType.NewsletterIssue;

	/// <summary>
	/// Lists save warnings for the document's Eyebrows: a type the parser does not recognise (the page then shows no
	/// label), a recognised type written in another form than its canonical name (such as <c>MAGAZINE ISSUE</c>, which
	/// renders but escapes scripts that look for <c>MAGAZINEISSUE</c>), and an <c>{{Infobox PublicationIssue}}</c> with no
	/// issue Eyebrow (the issue page then shows no issue label).
	/// </summary>
	/// <param name="Document">The parsed article.</param>
	/// <param name="IssueChecks">Whether to check that an issue infobox has an issue Eyebrow; <see langword="false"/> for
	/// File and other non-article types, as for the other issue-layout checks.</param>
	/// <returns>One plain-English message per problem; empty when there are none.</returns>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document, bool IssueChecks = true)
	{
		ArgumentNullException.ThrowIfNull(Document);

		List<string> Problems = [];
		List<EyebrowBlock> Eyebrows = [.. Document.Descendants<EyebrowBlock>()];
		foreach (EyebrowBlock Eyebrow in Eyebrows)
		{
			if (Eyebrow.IsMalformed)
			{
				Problems.Add($"Line {Eyebrow.Line + 1}: \"{Eyebrow.RawType}\" is not an Eyebrow type, so the page shows no "
					+ $"label. Use one of {string.Join(", ", EyebrowBlockParser.TypeNames)}.");
				continue;
			}

			string Canonical = EyebrowBlockParser.NameOf(Eyebrow.Type);
			if (!string.Equals(Eyebrow.RawType, Canonical, StringComparison.Ordinal))
			{
				Problems.Add($"Line {Eyebrow.Line + 1}: write {{{{Eyebrow {Eyebrow.RawType}}}}} as {{{{Eyebrow {Canonical}}}}}, "
					+ "the form other articles and tools use.");
			}
		}

		bool HasIssueInfobox = IssueChecks && Document.Descendants<InfoboxBlock>()
			.Any(x => string.Equals(x.TypeName, "PublicationIssue", StringComparison.OrdinalIgnoreCase));
		if (HasIssueInfobox && !Eyebrows.Any(x => !x.IsMalformed && IsPublicationIssue(x.Type)))
		{
			Problems.Add("This article has an {{Infobox PublicationIssue}} but no issue Eyebrow, so the page shows no issue "
				+ "label. Add {{Eyebrow MAGAZINEISSUE}} after the ShortDescription (ZINEISSUE, JOURNALISSUE or "
				+ "NEWSLETTERISSUE for a zine, journal or newsletter).");
		}

		return Problems;
	}
}

/// <summary>
/// Parses the <c>{{Eyebrow TYPE}}</c> block syntax.
/// Type names are matched without regard to case, spaces, hyphens or underscores, so <c>MAGAZINE ISSUE</c> reads as
/// <c>MAGAZINEISSUE</c>. Consumes unrecognised type values as malformed blocks with no output or label.
/// </summary>
public sealed class EyebrowBlockParser : BlockParser
{
	private const string MarkerStart = "{{Eyebrow ";
	private const string MarkerEnd = "}}";

	/// <summary>
	/// The canonical type names, in the order save warnings list them, with the type each one names.
	/// </summary>
	private static readonly (string Name, EyebrowType Type)[] CanonicalTypes =
	[
		("MAGAZINE", EyebrowType.Magazine),
		("MAGAZINEISSUE", EyebrowType.MagazineIssue),
		("FRANCHISE", EyebrowType.Franchise),
		("ZINE", EyebrowType.Zine),
		("ZINEISSUE", EyebrowType.ZineIssue),
		("JOURNAL", EyebrowType.Journal),
		("JOURNALISSUE", EyebrowType.JournalIssue),
		("NEWSLETTER", EyebrowType.Newsletter),
		("NEWSLETTERISSUE", EyebrowType.NewsletterIssue),
		("PERSON", EyebrowType.Person),
		("PUBLISHER", EyebrowType.Publisher),
		("ORGANIZATION", EyebrowType.Organization),
		("MOVIE", EyebrowType.Movie),
		("SHORTFILM", EyebrowType.ShortFilm),
		("SERIES", EyebrowType.Series),
		("EPISODE", EyebrowType.Episode),
		("STUDIO", EyebrowType.Studio),
		("DISTRIBUTOR", EyebrowType.Distributor),
		("FESTIVAL", EyebrowType.Festival),
		("AWARD", EyebrowType.Award)
	];

	/// <summary>
	/// Maps type names with their separators removed (case-insensitive) to <see cref="EyebrowType"/> values.
	/// </summary>
	private static readonly FrozenDictionary<string, EyebrowType> TypeLookup =
		CanonicalTypes.ToFrozenDictionary(x => x.Name, x => x.Type, StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Maps each <see cref="EyebrowType"/> to its canonical type name, such as <c>MAGAZINEISSUE</c>.
	/// </summary>
	private static readonly FrozenDictionary<EyebrowType, string> CanonicalNames =
		CanonicalTypes.ToFrozenDictionary(x => x.Type, x => x.Name);

	/// <summary>
	/// Gets every canonical type name, such as <c>MAGAZINE</c> and <c>MAGAZINEISSUE</c>, in a fixed order.
	/// </summary>
	public static IReadOnlyList<string> TypeNames { get; } = [.. CanonicalTypes.Select(x => x.Name)];

	/// <summary>
	/// Returns the canonical type name for an eyebrow type.
	/// </summary>
	/// <param name="Type">The eyebrow type.</param>
	/// <returns>The name an author writes, such as <c>MAGAZINEISSUE</c> for <see cref="EyebrowType.MagazineIssue"/>.</returns>
	public static string NameOf(EyebrowType Type) => CanonicalNames[Type];

	/// <summary>
	/// Reduces a written type to its lookup key by removing spaces, hyphens and underscores.
	/// </summary>
	/// <param name="RawType">The type as written, already trimmed.</param>
	/// <returns>The type without separators, such as <c>MAGAZINEISSUE</c> for <c>MAGAZINE ISSUE</c>.</returns>
	private static string LookupKey(string RawType) => string.Concat(RawType.Where(x => x is not (' ' or '-' or '_')));

	/// <summary>
	/// Initializes a new instance of the <see cref="EyebrowBlockParser"/> class.
	/// </summary>
	public EyebrowBlockParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		if (!Processor.Line.Match(MarkerStart))
			return BlockState.None;

		StringSlice Line = Processor.Line;
		int ContentStart = Line.Start + MarkerStart.Length;
		int EndPos = Line.Text.IndexOf(MarkerEnd, ContentStart, StringComparison.Ordinal);

		if (EndPos == -1)
			return BlockState.None;

		string RawType = Line.Text.Substring(ContentStart, EndPos - ContentStart).Trim();

		if (!TypeLookup.TryGetValue(LookupKey(RawType), out EyebrowType Type))
		{
			// Unrecognised type: consume the block with no output; save warnings report it.
			Processor.Line.Start = EndPos + MarkerEnd.Length;
			Processor.NewBlocks.Push(new EyebrowBlock(this) { Type = Type, RawType = RawType, IsMalformed = true });
			return BlockState.BreakDiscard;
		}

		Processor.Line.Start = EndPos + MarkerEnd.Length;

		EyebrowBlock Block = new(this)
		{
			Type = Type,
			RawType = RawType
		};

		Processor.NewBlocks.Push(Block);
		return BlockState.BreakDiscard;
	}
}

/// <summary>
/// A leaf block representing an eyebrow label in a markdown document.
/// </summary>
public sealed class EyebrowBlock : LeafBlock
{
	/// <summary>
	/// Gets or sets the parsed eyebrow type.
	/// </summary>
	public required EyebrowType Type { get; init; }

	/// <summary>
	/// Gets the type as the author wrote it, trimmed, such as <c>MAGAZINE ISSUE</c>; save warnings quote it.
	/// </summary>
	public string RawType { get; init; } = string.Empty;

	/// <summary>
	/// Gets or sets a value indicating whether the block had an unrecognised type string.
	/// </summary>
	public bool IsMalformed { get; init; }

	/// <summary>
	/// Initializes a new instance of the <see cref="EyebrowBlock"/> class.
	/// </summary>
	/// <param name="Parser">The block parser that created this block.</param>
	public EyebrowBlock(BlockParser Parser) : base(Parser)
	{
		ProcessInlines = false;
	}
}

/// <summary>
/// Renders an <see cref="EyebrowBlock"/> as a hidden HTML comment (metadata only, no visible output).
/// The actual eyebrow is rendered by the Razor view from document metadata.
/// </summary>
public sealed class EyebrowRenderer : HtmlObjectRenderer<EyebrowBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, EyebrowBlock Block)
	{
		if (Renderer.EnableHtmlForBlock && !Block.IsMalformed)
		{
			Renderer.Write($"<!-- Eyebrow: {Block.Type} -->");
		}
	}
}
