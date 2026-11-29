using Markdig.Renderers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Moves the citations written on the line after a box directive into that box, as its "Sources" footer.</summary>
/// <remarks>
/// Articles cite an infobox, contents listing or credits card in a paragraph straight after it, because citations cannot
/// go inside those directives. Left in place, that paragraph renders as a row of reference marks floating beside or
/// below the box with nothing to say what they support. <see cref="Attach"/> runs after citations are numbered, so the
/// numbers and the bibliography are unchanged; render paths that never call it, such as previews, keep the paragraph.
/// </remarks>
public static class BoxSources
{
	/// <summary>The block data key under which a box keeps its adopted citations paragraph.</summary>
	private const string DataKey = "BoxSources";

	/// <summary>Detaches each citations-only paragraph that directly follows a box and stores it on that box.</summary>
	/// <param name="Document">An article document whose citations have already been numbered.</param>
	public static void Attach(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);
		List<Block> Boxes = [.. Document.Descendants<Block>().Where(static Block => Block is InfoboxBlock or IssueContentsBlock or IssueCreditsBlock)];
		foreach (Block Box in Boxes)
		{
			if (Box.Parent is not { } Parent)
				continue;
			int Index = Parent.IndexOf(Box);
			if (Index < 0 || Index + 1 >= Parent.Count || Parent[Index + 1] is not ParagraphBlock Paragraph || !IsCitationsOnly(Paragraph))
				continue;
			Parent.RemoveAt(Index + 1);
			Box.SetData(DataKey, Paragraph);
		}
	}

	/// <summary>Writes the box's adopted citations as a labelled footer inside the box's own element.</summary>
	/// <param name="Renderer">The renderer writing the box.</param>
	/// <param name="Box">The box being rendered.</param>
	internal static void WriteFooter(HtmlRenderer Renderer, Block Box)
	{
		if (Box.GetData(DataKey) is not ParagraphBlock Paragraph)
			return;
		Renderer.Write("<footer class=\"box-sources\"><span>").WriteEscape(SharedResource.Text("Sources")).Write("</span> ");
		Renderer.WriteLeafInline(Paragraph);
		Renderer.WriteLine("</footer>");
	}

	/// <summary>Writes the adopted citations as an ordinary paragraph, for a box that renders as an error instead.</summary>
	/// <param name="Renderer">The renderer writing the box.</param>
	/// <param name="Box">The box whose source could not be rendered as a box.</param>
	internal static void WriteParagraph(HtmlRenderer Renderer, Block Box)
	{
		if (Box.GetData(DataKey) is not ParagraphBlock Paragraph)
			return;
		Renderer.Write("<p>");
		Renderer.WriteLeafInline(Paragraph);
		Renderer.WriteLine("</p>");
	}

	/// <summary>Recognizes a paragraph made only of citations and the spaces or line breaks between them.</summary>
	/// <param name="Paragraph">The paragraph after a box.</param>
	/// <returns>True when it holds at least one citation and nothing else visible.</returns>
	private static bool IsCitationsOnly(ParagraphBlock Paragraph)
	{
		if (Paragraph.Inline is null)
			return false;
		bool HasCitation = false;
		foreach (Inline Item in Paragraph.Inline)
		{
			switch (Item)
			{
				case CitationInline:
					HasCitation = true;
					break;
				case LineBreakInline:
					break;
				case LiteralInline Literal when Literal.Content.IsEmptyOrWhitespace():
					break;
				default:
					return false;
			}
		}
		return HasCitation;
	}
}
