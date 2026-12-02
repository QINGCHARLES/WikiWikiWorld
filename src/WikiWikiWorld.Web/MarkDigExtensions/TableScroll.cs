using System.Net;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Renderers.Html;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// Wraps every rendered table in a box that scrolls sideways, so a wide table on a phone scrolls within the
/// article instead of crushing its columns or widening the whole page.
/// </summary>
/// <remarks>
/// The table keeps its own semantics (making the table itself <c>display: block</c> would strip them for some
/// screen readers). The box is a labelled region with <c>tabindex="0"</c>, so keyboard users can scroll it.
/// Register this after the extension that renders tables (<c>UseAdvancedExtensions</c> or
/// <c>UsePipeTables</c>), because it replaces that extension's <see cref="HtmlTableRenderer"/>.
/// </remarks>
public sealed class TableScrollExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is not HtmlRenderer Html || Html.ObjectRenderers.Contains<ScrollingTableRenderer>())
		{
			return;
		}

		HtmlTableRenderer? TableRenderer = Html.ObjectRenderers.Find<HtmlTableRenderer>();
		if (TableRenderer is null)
		{
			return;
		}

		int Index = Html.ObjectRenderers.IndexOf(TableRenderer);
		Html.ObjectRenderers[Index] = new ScrollingTableRenderer(TableRenderer);
	}
}

/// <summary>
/// Renders a table through Markdig's own table renderer inside a scrolling, labelled region.
/// </summary>
/// <param name="Inner">The table renderer this one wraps.</param>
public sealed class ScrollingTableRenderer(HtmlTableRenderer Inner) : HtmlObjectRenderer<Table>
{
	/// <summary>
	/// Writes the scrolling region, the table inside it, and the region's end tag.
	/// </summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Table">The table to render.</param>
	protected override void Write(HtmlRenderer Renderer, Table Table)
	{
		Renderer.EnsureLine();
		Renderer.Write("<div class=\"table-scroll\" role=\"region\" tabindex=\"0\" aria-label=\"")
			.Write(WebUtility.HtmlEncode(SharedResource.Text("Table")))
			.Write("\">");
		((IMarkdownObjectRenderer)Inner).Write(Renderer, Table);
		Renderer.EnsureLine();
		Renderer.WriteLine("</div>");
	}
}
