using System.Collections.Frozen;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace WikiWikiWorld.Web.Services;

/// <summary>Sets typographic details in finished article HTML: curly quotes, and citation marks that stay on one line.</summary>
/// <remarks>
/// This runs on the rendered page rather than in the Markdown pipeline, so stored text, heading ids, search and
/// extracted facts keep the author's spelling, and text written by directives is covered too.
/// </remarks>
public static partial class ArticleTypography
{
	private static readonly FrozenSet<string> BlockNames = new[]
	{
		"p", "li", "dt", "dd", "blockquote", "figcaption", "caption", "td", "th", "h1", "h2", "h3", "h4"
	}.ToFrozenSet(StringComparer.Ordinal);

	private static readonly FrozenSet<string> LiteralNames = new[]
	{
		"code", "pre", "script", "style", "textarea"
	}.ToFrozenSet(StringComparer.Ordinal);

	/// <summary>Applies the typographic details to a rendered article body.</summary>
	/// <param name="Html">The article body as an HTML fragment.</param>
	/// <param name="Culture">The article's language. Quotes follow English rules, so other languages keep theirs.</param>
	/// <returns>The same content with quotes curled, where the language allows, and adjacent citation marks grouped.</returns>
	public static string Apply(string Html, string Culture)
	{
		ArgumentNullException.ThrowIfNull(Html);
		ArgumentNullException.ThrowIfNull(Culture);

		HtmlParser Parser = new();
		using IHtmlDocument Document = Parser.ParseDocument(string.Empty);
		IElement Body = Document.Body!;
		Body.InnerHtml = Html;

		if (IsEnglish(Culture))
			CurlQuotes(Body);
		GroupCitations(Body);
		return Body.InnerHtml;
	}

	/// <summary>Curls the quotes in a title or subtitle, using the same rules as the article body.</summary>
	/// <param name="Text">The plain text, before HTML encoding.</param>
	/// <param name="Culture">The article's language. Only English text changes.</param>
	/// <returns>Text of the same length, so positions within the original still apply.</returns>
	public static string ApplyToPlainText(string Text, string Culture)
	{
		ArgumentNullException.ThrowIfNull(Text);
		ArgumentNullException.ThrowIfNull(Culture);
		return IsEnglish(Culture) ? CurlQuotes(Text) : Text;
	}

	/// <summary>Checks whether English quotation rules apply to a language.</summary>
	/// <param name="Culture">The language code, with or without a region.</param>
	/// <returns><see langword="true"/> for English and its regional forms.</returns>
	private static bool IsEnglish(string Culture) =>
		Culture.Equals("en", StringComparison.OrdinalIgnoreCase) || Culture.StartsWith("en-", StringComparison.OrdinalIgnoreCase);

	/// <summary>Curls the quotes in each block, reading across links and italics so marks around them face the right way.</summary>
	/// <param name="Body">The article content, changed in place.</param>
	private static void CurlQuotes(IElement Body)
	{
		List<List<INode>> Blocks = [];
		CollectBlocks(Body, null, Blocks);

		foreach (List<INode> Nodes in Blocks)
		{
			string Source = string.Concat(Nodes.Select(n => n is IText Text ? Text.Data : "\n"));
			if (Source.AsSpan().IndexOfAny('\'', '"') < 0)
				continue;
			string Curled = CurlQuotes(Source);
			int Offset = 0;
			foreach (INode Node in Nodes)
			{
				int Length = Node is IText Text ? Text.Data.Length : 1;
				if (Node is IText Changed)
					Changed.Data = Curled[Offset..(Offset + Length)];
				Offset += Length;
			}
		}
	}

	/// <summary>Gathers the text and line breaks belonging to each innermost block, in reading order.</summary>
	/// <param name="Parent">The element whose children are read.</param>
	/// <param name="Current">The list for the block being read, or <see langword="null"/> outside any block.</param>
	/// <param name="Blocks">Receives one list per block.</param>
	private static void CollectBlocks(IElement Parent, List<INode>? Current, List<List<INode>> Blocks)
	{
		foreach (INode Node in Parent.ChildNodes)
		{
			// A line break separates words but has no text of its own.
			if (Node is IText or IHtmlBreakRowElement)
			{
				Current?.Add(Node);
			}
			else if (Node is IElement Element && !LiteralNames.Contains(Element.LocalName) && !Element.ClassList.Contains("downloads-box"))
			{
				// Download boxes show real file names, which must match the file.
				List<INode>? Inner = Current;
				if (BlockNames.Contains(Element.LocalName) || Element.ClassList.Contains("hatnote")
					|| (Element.LocalName == "a" && Current is null))
				{
					Inner = [];
					Blocks.Add(Inner);
				}
				CollectBlocks(Element, Inner, Blocks);
			}
		}
	}

	/// <summary>Replaces straight quotes in one block of English text.</summary>
	/// <param name="Source">The block's text.</param>
	/// <returns>Text of the same length. Marks that read as feet or inches stay straight.</returns>
	private static string CurlQuotes(string Source)
	{
		StringBuilder Result = new(Source);
		bool IsDoubleOpen = false;
		for (int i = 0; i < Source.Length; i++)
		{
			char Previous = i == 0 ? ' ' : Result[i - 1];
			char Next = i + 1 < Source.Length ? Source[i + 1] : ' ';
			bool IsOpening = char.IsWhiteSpace(Previous) || "([{–—/‘“".Contains(Previous, StringComparison.Ordinal);
			if (Source[i] == '\'')
			{
				if (char.IsAsciiDigit(Previous) && char.IsAsciiDigit(Next))
					continue;
				Result[i] = IsOpening && !Elision().IsMatch(Source.AsSpan(i + 1)) ? '‘' : '’';
			}
			else if (Source[i] == '"')
			{
				if (!IsDoubleOpen && char.IsAsciiDigit(Previous))
					continue;
				// A quotation can also follow a hyphen, as in pre-"Star Wars".
				IsDoubleOpen = IsOpening || (Previous == '-' && !IsDoubleOpen && char.IsLetterOrDigit(Next));
				Result[i] = IsDoubleOpen ? '“' : '”';
			}
		}
		return Result.ToString();
	}

	/// <summary>Wraps runs of citation marks so a line never breaks between them. Box source lists still wrap.</summary>
	/// <param name="Body">The article content, changed in place.</param>
	private static void GroupCitations(IElement Body)
	{
		foreach (IElement First in Body.QuerySelectorAll("sup.citation-ref"))
		{
			// Marks already in a group were handled with the first mark of their run.
			if (First.ParentElement is not { } Parent || Parent.ClassList.Contains("citation-group") || Parent.ClassList.Contains("box-sources"))
				continue;

			List<INode> Run = [First];
			List<INode> Spaces = [];
			for (INode? Node = First.NextSibling; Node is not null; Node = Node.NextSibling)
			{
				if (Node is IText Text && string.IsNullOrWhiteSpace(Text.Data))
				{
					Spaces.Add(Node);
				}
				else if (Node is IElement Mark && Mark.Matches("sup.citation-ref"))
				{
					Run.AddRange(Spaces);
					Run.Add(Mark);
					Spaces.Clear();
				}
				else
				{
					break;
				}
			}
			if (Run.Count == 1)
				continue;

			IElement Group = Body.Owner!.CreateElement("span");
			Group.ClassName = "citation-group";
			Parent.InsertBefore(Group, First);
			foreach (INode Node in Run)
				Group.AppendChild(Node);
		}
	}

	/// <summary>Matches what follows an apostrophe that stands for dropped letters or digits, as in '90s or 'em.</summary>
	/// <returns>The compiled pattern.</returns>
	[GeneratedRegex(@"\A(?:[0-9]{2}s?\b|(?:n|em|til|tis|twas|cause|round)\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex Elision();
}
