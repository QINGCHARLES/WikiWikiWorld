using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Shares the caption and credit markup and link policy for article media figures.</summary>
internal static class MediaCaptionRenderer
{
	/// <summary>Creates the inline pipeline used for authored captions and credits.</summary>
	/// <param name="ApprovedDomains">The site's live list of trusted external link domains.</param>
	/// <returns>A pipeline that allows text formatting and safe links.</returns>
	internal static MarkdownPipeline CreatePipeline(IReadOnlyList<string>? ApprovedDomains) => new MarkdownPipelineBuilder()
		.UseEmphasisExtras()
		.Use(new BareWwwTextExtension())
		.Use(new MarkdownSafetyExtension())
		.Use(new ApprovedNoFollowLinksExtension(ApprovedDomains ?? []))
		.DisableHtml()
		.Build();

	/// <summary>Writes the figure's caption as its first child when the author places it above the media.</summary>
	/// <param name="Renderer">The outer HTML renderer.</param>
	/// <param name="Caption">The authored caption Markdown.</param>
	/// <param name="InlinePipeline">The restricted inline Markdown pipeline.</param>
	/// <param name="CssClass">The media component's CSS class prefix.</param>
	internal static void WriteAbove(HtmlRenderer Renderer, string Caption, MarkdownPipeline InlinePipeline, string CssClass)
	{
		Renderer.Write($"<figcaption class=\"{CssClass}__caption {CssClass}__caption--top\">");
		WriteText(Renderer, Caption, InlinePipeline, CssClass + "__caption-text");
		Renderer.Write("</figcaption>");
	}

	/// <summary>Writes remaining caption and attribution text below the media, followed by a separate details link when supplied.</summary>
	/// <param name="Renderer">The outer HTML renderer.</param>
	/// <param name="Caption">Caption Markdown, or null if there is no caption or it was already written above.</param>
	/// <param name="Credit">Optional credit or rights statement in Markdown.</param>
	/// <param name="CaptionAbove">Whether the figure already has a caption above its media.</param>
	/// <param name="InlinePipeline">The restricted inline Markdown pipeline.</param>
	/// <param name="CssClass">The media component's CSS class prefix.</param>
	/// <param name="FileArticlePath">Optional site-relative File article URL.</param>
	internal static void WriteBelow(HtmlRenderer Renderer, string? Caption, string? Credit, bool CaptionAbove,
		MarkdownPipeline InlinePipeline, string CssClass, string? FileArticlePath = null)
	{
		bool HasCaption = !string.IsNullOrWhiteSpace(Caption);
		bool HasCredit = !string.IsNullOrWhiteSpace(Credit);
		if (!HasCaption && !HasCredit && FileArticlePath is null) return;

		bool IsFigureCaption = !CaptionAbove && (HasCaption || HasCredit);
		Renderer.Write(IsFigureCaption
			? $"<figcaption class=\"{CssClass}__caption\">"
			: $"<div class=\"{CssClass}__footer\">");
		if (HasCaption)
		{
			WriteText(Renderer, Caption!, InlinePipeline, CssClass + "__caption-text");
		}
		if (HasCredit)
		{
			WriteText(Renderer, Credit!, InlinePipeline, CssClass + "__credit");
		}
		if (FileArticlePath is not null)
		{
			Renderer.Write($"<a class=\"{CssClass}__file\" href=\"").WriteEscape(FileArticlePath).Write("\">")
				.WriteEscape(SharedResource.Text("File details")).Write("</a>");
		}
		Renderer.Write(IsFigureCaption ? "</figcaption>" : "</div>");
	}

	/// <summary>Renders safe inline Markdown in a styled span, retaining text for non-paragraph input.</summary>
	/// <param name="Renderer">The outer HTML renderer.</param>
	/// <param name="MarkdownText">Authored caption or credit Markdown.</param>
	/// <param name="InlinePipeline">The restricted inline Markdown pipeline.</param>
	/// <param name="CssClass">The text span's CSS class.</param>
	private static void WriteText(HtmlRenderer Renderer, string MarkdownText, MarkdownPipeline InlinePipeline, string CssClass)
	{
		Renderer.Write($"<span class=\"{CssClass}\">");
		string Normalized = MarkdownText.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).Trim();
		MarkdownDocument Document = Markdown.Parse(Normalized, InlinePipeline);
		if (Document.Count == 1 && Document[0] is ParagraphBlock Paragraph && Paragraph.Inline is not null)
		{
			Renderer.WriteChildren(Paragraph.Inline);
		}
		else
		{
			Renderer.WriteEscape(Normalized);
		}
		Renderer.Write("</span>");
	}
}
