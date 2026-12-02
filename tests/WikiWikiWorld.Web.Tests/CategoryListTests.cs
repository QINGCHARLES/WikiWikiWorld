using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig;
using WikiWikiWorld.Web.MarkdigExtensions;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies that an article's categories render as one list without dropping, reordering or exposing unsafe labels.
/// </summary>
public sealed class CategoryListTests
{
	/// <summary>
	/// Renders every category in one list, in source order, with no server-side disclosure: a long list is clipped
	/// in the browser by article-view.js, so the markup always holds them all.
	/// </summary>
	/// <param name="Count">The number of category markers in the article.</param>
	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(8)]
	[InlineData(9)]
	[InlineData(18)]
	public void RendersEveryCategoryInOneList(int Count)
	{
		string Source = string.Join("\n", Enumerable.Range(1, Count).Select(i => $"{{{{Category Category {i}}}}}")) + "\n\n{{Categories}}";
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CategoryExtension()).Build();
		IDocument Document = new HtmlParser().ParseDocument(Markdown.ToHtml(Source, Pipeline));

		Assert.Equal(Count, Document.QuerySelectorAll(".article-categories > ul.categories > li > a.button").Length);
		Assert.Equal(Count == 0 ? 0 : 1, Document.QuerySelectorAll("ul.categories").Length);
		Assert.Null(Document.QuerySelector("details"));
		Assert.Equal(Enumerable.Range(1, Count).Select(i => $"/category:category-{i}"),
			Document.QuerySelectorAll(".categories a").Select(a => a.GetAttribute("href")));
	}

	/// <summary>
	/// Keeps category text escaped, including past the point where the browser clips a long list.
	/// </summary>
	[Fact]
	public void LabelsRemainEscaped()
	{
		string Source = string.Concat(Enumerable.Repeat("{{Category Ordinary}}\n", 12))
			+ "{{Category <img src=x onerror=alert(1)>}}\n\n{{Categories}}";
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CategoryExtension()).Build();
		IDocument Document = new HtmlParser().ParseDocument(Markdown.ToHtml(Source, Pipeline));
		Assert.Empty(Document.QuerySelectorAll("img"));
		Assert.Equal("<img src=x onerror=alert(1)>", Document.QuerySelectorAll(".categories a").Last().TextContent);
	}
}
