using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig.Renderers;
using WikiWikiWorld.Web.MarkdigExtensions;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Checks physical fold-out ranges against PDF order, including both covers and facing pages.</summary>
public sealed class IssuePagesTests
{
	private static readonly string Sheet = $"Hash={new string('a', 64)} |#| HeightPixels=200 |#| RowWidths=650,640,660 |#| Positions=160,326,487,0,150,300,455,0,166,332,498";

	/// <summary>Each side spans a row boundary and leaves the following ordinary pair intact.</summary>
	[Fact]
	public void BothSidesKeepEveryThumbnailInOrder()
	{
		using IDocument Document = Render(" |#| Foldouts=3-5,6-8");
		Assert.Equal(["right", "left"], Document.QuerySelectorAll(".issue-foldout").Select(x => x.GetAttribute("data-edge")));
		Assert.Equal(["Front cover", "Gucci", "Pages 6–9", "Pages 10–11", "Back cover"],
			Document.QuerySelectorAll("figcaption").Select(x => x.TextContent));
		Assert.Equal(Enumerable.Range(2, 8).Select(x => $"Page {x}"),
			Document.QuerySelectorAll(".issue-foldout img").Select(x => x.GetAttribute("alt")));
		Assert.All(Document.QuerySelectorAll("img"), Image => Assert.Equal("/sheet.avif", Image.GetAttribute("src")));
	}

	/// <summary>Ordinary sheets retain the original cover and pair grouping without interactive controls.</summary>
	[Fact]
	public void UnmarkedSheetsKeepPairs()
	{
		using IDocument Document = Render("");
		Assert.Empty(Document.QuerySelectorAll("button"));
		Assert.Equal(5, Document.QuerySelectorAll(".issue-page-spread").Length);
		Assert.Equal(12, Document.QuerySelectorAll("img").Length);
	}

	/// <summary>Rejects missing panels, overlapping mats and a facing page that would consume a cover.</summary>
	/// <param name="Ranges">Invalid panel references in a twelve-page issue.</param>
	[Theory]
	[InlineData("1-3")]
	[InlineData("2-3")]
	[InlineData("3-5,4-6")]
	[InlineData("3-5,2-4")]
	[InlineData("10-12")]
	[InlineData("3-5,")]
	[InlineData("6-8,3-5,6-8")]
	public void InvalidFoldoutsFailValidation(string Ranges)
	{
		IssueSpriteParseResult Result = IssueThumbnailsData.Parse(Sheet + " |#| Foldouts=" + Ranges);
		Assert.True(Result is IssueSpriteProblem);
	}

	/// <summary>Renders a parsed sheet as it would appear after file enrichment.</summary>
	/// <param name="Extra">Optional metadata appended to the same sprite description.</param>
	/// <returns>The rendered gallery for markup assertions.</returns>
	private static IDocument Render(string Extra)
	{
		IssueSpriteParseResult Result = IssueThumbnailsData.Parse(Sheet + Extra);
		IssuePagesBlock Block = new(new IssuePagesBlockParser())
		{
			Map = Result switch
			{
				IssueSpriteMap Map => Map,
				IssueSpriteProblem Problem => throw new InvalidOperationException(Problem.Message)
			},
			Source = IssuePagesSyntax.Parse("file:sheet\n2-3 |#| Caption=Gucci"),
			SpriteUrl = "/sheet.avif"
		};
		using StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Renderer.ObjectRenderers.Add(new IssuePagesRenderer());
		Renderer.Render(Block);
		return new HtmlParser().ParseDocument(Writer.ToString());
	}
}
