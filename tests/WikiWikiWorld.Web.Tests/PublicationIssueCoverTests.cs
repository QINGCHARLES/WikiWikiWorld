using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using WikiWikiWorld.Web.MarkdigExtensions;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies that publication facts and cover images have independent rendering and extraction paths.
/// </summary>
public sealed class PublicationIssueCoverTests
{
	/// <summary>
	/// Ensures the infobox renders publication facts only, with no cover carousel or image chrome. No schema is
	/// attached here, so labels are the raw keys in written order.
	/// </summary>
	[Fact]
	public void InfoboxRendersFactsOnly()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new InfoboxExtension()).Build();
		string Html = Markdown.ToHtml(
			"{{PublicationIssueInfobox CoverDate=1993-01 |#| Editor=Alice |#| Editor=Bob}}",
			Pipeline);

		Assert.Contains("<dt>CoverDate</dt><dd>1993-01</dd>", Html);
		Assert.Contains("<dt>Editor</dt><dd>Alice</dd><dt>Editor</dt><dd>Bob</dd>", Html);
		Assert.DoesNotContain("<img", Html);
		Assert.DoesNotContain("carousel", Html);
	}

	/// <summary>
	/// Ensures the standalone carousel owns single-image and multi-image rendering and escapes HTML attributes.
	/// </summary>
	/// <param name="Count">The number of resolved covers.</param>
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	public void StandaloneCarouselKeepsCoverRendering(int Count)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new CoverCarouselExtension()).Build();
		MarkdownDocument Document = Markdown.Parse("{{CoverCarousel CoverImage=front}}", Pipeline);
		CoverCarouselBlock Block = Document.Descendants<CoverCarouselBlock>().Single();
		for (int i = 0; i < Count; i++)
		{
			Block.CachedCoverImages.Add(new($"/cover-{i}.jpg", $"Cover \"{i}\" & <more>", null));
		}
		using StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Pipeline.Setup(Renderer);
		Renderer.Render(Document);
		string Html = Writer.ToString();

		Assert.Contains("cover-carousel", Html);
		Assert.Contains("/cover-0.jpg", Html);
		Assert.Contains("alt=\"Cover &quot;0&quot; &amp; &lt;more&gt;\"", Html);
		Assert.Equal(Count > 1, Html.Contains("class=\"dots\"", StringComparison.Ordinal));
		Assert.DoesNotContain("cover-caption", Html);
		Assert.DoesNotContain("<dl>", Html);
	}

	/// <summary>
	/// Ensures single-cover and multi-cover carousels render HTML-escaped captions when supplied and omit them when absent.
	/// </summary>
	[Fact]
	public void StandaloneCarouselRendersCaptionsWhenPresent()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new CoverCarouselExtension()).Build();

		MarkdownDocument SingleDoc = Markdown.Parse("{{CoverCarousel CoverImage=front}}", Pipeline);
		CoverCarouselBlock SingleBlock = SingleDoc.Descendants<CoverCarouselBlock>().Single();
		SingleBlock.CachedCoverImages.Add(new("/cover-single.jpg", "Front cover", "Original <1953> & reprint", "/file:cover-single"));

		using StringWriter SingleWriter = new();
		HtmlRenderer SingleRenderer = new(SingleWriter);
		Pipeline.Setup(SingleRenderer);
		SingleRenderer.Render(SingleDoc);
		string SingleHtml = SingleWriter.ToString();

		Assert.Contains("<aside class=\"cover-carousel single\"><figure><a href=\"/file:cover-single\"><img src=\"/cover-single.jpg\" alt=\"Front cover\"></a><figcaption class=\"cover-caption\">Original &lt;1953&gt; &amp; reprint</figcaption></figure></aside>", SingleHtml);

		MarkdownDocument MultiDoc = Markdown.Parse("{{CoverCarousel CoverImage=front}}", Pipeline);
		CoverCarouselBlock MultiBlock = MultiDoc.Descendants<CoverCarouselBlock>().Single();
		MultiBlock.CachedCoverImages.Add(new("/cover-1.jpg", "Cover 1", "2007 reprint", "/file:cover-1"));
		MultiBlock.CachedCoverImages.Add(new("/cover-2.jpg", "Cover 2", null, "/file:cover-2"));

		using StringWriter MultiWriter = new();
		HtmlRenderer MultiRenderer = new(MultiWriter);
		Pipeline.Setup(MultiRenderer);
		MultiRenderer.Render(MultiDoc);
		string MultiHtml = MultiWriter.ToString();

		Assert.Contains("<figure class=\"slide\"><div class=\"slide-media\"><a href=\"/file:cover-1\"><img src=\"/cover-1.jpg\" alt=\"Cover 1\"></a>", MultiHtml);
		Assert.Contains("</div><figcaption class=\"cover-caption\">2007 reprint</figcaption></figure>", MultiHtml);
		Assert.Contains("</div></figure>", MultiHtml);
		Assert.Contains("class=\"dots\"", MultiHtml);
	}

	/// <summary>
	/// Protects listing cover selection from <c>{{CoverCarousel}}</c> directives and ignores infoboxes.
	/// </summary>
	/// <param name="Source">Article source containing directives.</param>
	/// <param name="Expected">The primary file slug, if present.</param>
	[Theory]
	[InlineData("{{CoverCarousel CoverImage=file:front |~| CoverImage=back}}", "front")]
	[InlineData("{{CoverCarousel AltText=Front |#| coverimage=file:front |#| Caption=Caption}}", "front")]
	[InlineData("{{CoverCarousel CoverImage=old |#| CoverImage=front}}", "front")]
	[InlineData("{{CoverCarousel AltText=Empty |~| CoverImage=front}}", "front")]
	[InlineData("{{PublicationIssueInfobox CoverDate=2024}}{{CoverCarousel CoverImage=front}}", "front")]
	[InlineData("{{PublicationIssueInfobox CoverImage=file:legacy |#| CoverDate=2024}}", null)]
	[InlineData("{{PublicationIssueInfobox CoverDate=2024}}", null)]
	[InlineData("{{CoverCarouselExtra CoverImage=front}}", null)]
	[InlineData("{{CoverCarousel CoverImage=unfinished", null)]
	public void ListingsExtractPrimaryCoverFromCoverCarouselOnly(string Source, string? Expected)
	{
		Assert.Equal(Expected, ArticleCoverReference.Extract(Source));
	}
}
