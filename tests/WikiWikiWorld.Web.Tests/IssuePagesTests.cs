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

	/// <summary>An adjacent even and odd pair share one six-page mat with independent left and right pull-out controls.</summary>
	/// <param name="Ranges">The two adjacent three-panel ranges, in either order.</param>
	[Theory]
	[InlineData("6-8,9-11")]
	[InlineData("9-11,6-8")]
	public void DoubleSidedFoldoutSharesCenterSpread(string Ranges)
	{
		using IDocument Document = Render(" |#| Foldouts=" + Ranges, "6 |#| Caption=Centerfold");
		Assert.Equal(["both"], Document.QuerySelectorAll(".issue-foldout").Select(x => x.GetAttribute("data-edge")));
		Assert.Equal(["left", "right"], Document.QuerySelectorAll(".issue-foldout-toggle").Select(x => x.GetAttribute("data-side")));
		Assert.Equal(["Fold-out: Pages 6–8", "Fold-out: Pages 9–11"],
			Document.QuerySelectorAll(".issue-foldout-toggle").Select(x => x.GetAttribute("aria-label")));
		Assert.Equal(["Front cover", "Pages 2–3", "Pages 4–5", "Centerfold", "Back cover"],
			Document.QuerySelectorAll("figcaption").Select(x => x.TextContent));
		Assert.Equal(Enumerable.Range(6, 6).Select(x => $"Page {x}"),
			Document.QuerySelectorAll(".issue-foldout img").Select(x => x.GetAttribute("alt")));
		Assert.Equal("351", Document.QuerySelector(".issue-foldout")?.GetAttribute("style")?
			.Split(';').First(x => x.StartsWith("--closed-w:", StringComparison.Ordinal)).Split(':')[1]);
	}

	/// <summary>Parses all three six-page gatefolds of a 166-page issue without disturbing adjacent spreads.</summary>
	[Fact]
	public void PlayboyTripleGatefoldLayoutParsesCleanly()
	{
		string IssueSheet = $"Hash={new string('c', 64)} |#| HeightPixels=200 |#| RowWidths=13714,13650 |#| Positions="
			+ "166,332,498,664,830,996,1162,1328,1494,1660,1826,1992,2158,2324,2490,2656,2822,2988,3154,3320,3486,3652,3818,3984,4150,4316,4482,4648,4814,4980,5146,5312,5478,5644,5810,5976,6142,6308,6474,6640,6806,6972,7138,7304,7470,7636,7802,7968,8134,8300,8466,8632,8798,8964,9130,9296,9462,9628,9794,9960,10126,10292,10458,10624,10790,10956,11122,11288,11454,11615,11770,11920,12070,12225,12386,12552,12718,12884,13050,13216,13382,13548,0,"
			+ "166,332,498,664,830,996,1162,1328,1494,1660,1826,1992,2158,2324,2490,2656,2822,2988,3154,3320,3486,3652,3813,3968,4118,4268,4423,4584,4750,4916,5082,5248,5414,5580,5746,5912,6078,6244,6410,6576,6742,6908,7074,7240,7406,7572,7738,7904,8070,8236,8402,8568,8734,8900,9066,9232,9398,9564,9730,9896,10057,10212,10362,10512,10667,10828,10994,11160,11326,11492,11658,11824,11990,12156,12322,12488,12654,12820,12986,13152,13318,13484"
			+ " |#| Foldouts=70-72,73-75,106-108,109-111,144-146,147-149";
		IssueSpriteParseResult Result = IssueThumbnailsData.Parse(IssueSheet);
		Assert.True(Result is IssueSpriteMap Map
			&& Map.Foldouts.Count == 3
			&& Map.Foldouts[70] == IssueFoldoutEdge.Both
			&& Map.Foldouts[106] == IssueFoldoutEdge.Both
			&& Map.Foldouts[144] == IssueFoldoutEdge.Both);
	}

	/// <summary>Two back-to-back double fold-outs keep surrounding spreads aligned without overlapping.</summary>
	[Fact]
	public void MultipleDoubleFoldoutsKeepAlignment()
	{
		string SixteenPageSheet = $"Hash={new string('b', 64)} |#| HeightPixels=200 |#| RowWidths=2600 |#| Positions="
			+ string.Join(',', Enumerable.Range(1, 15).Select(i => i * 160));
		IssueSpriteParseResult Result = IssueThumbnailsData.Parse(SixteenPageSheet + " |#| Foldouts=2-4,5-7,8-10,11-13");
		Assert.True(Result is IssueSpriteMap Map && Map.Foldouts.Count == 2
			&& Map.Foldouts[2] == IssueFoldoutEdge.Both && Map.Foldouts[8] == IssueFoldoutEdge.Both);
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
	[InlineData("6-8,9-11,6-8")]
	[InlineData("6-8,9-11,7-9")]
	[InlineData("6-8,9-11,10-12")]
	[InlineData("6-8,9-11,9-11")]
	[InlineData("2-4,5-7,4-6")]
	public void InvalidFoldoutsFailValidation(string Ranges)
	{
		IssueSpriteParseResult Result = IssueThumbnailsData.Parse(Sheet + " |#| Foldouts=" + Ranges);
		Assert.True(Result is IssueSpriteProblem);
	}

	/// <summary>Renders a parsed sheet as it would appear after file enrichment.</summary>
	/// <param name="Extra">Optional metadata appended to the same sprite description.</param>
	/// <param name="CaptionLine">Optional caption line placed inside the <c>{{IssuePages}}</c> directive.</param>
	/// <returns>The rendered gallery for markup assertions.</returns>
	private static IDocument Render(string Extra, string CaptionLine = "2-3 |#| Caption=Gucci")
	{
		IssueSpriteParseResult Result = IssueThumbnailsData.Parse(Sheet + Extra);
		IssuePagesBlock Block = new(new IssuePagesBlockParser())
		{
			Map = Result switch
			{
				IssueSpriteMap Map => Map,
				IssueSpriteProblem Problem => throw new InvalidOperationException(Problem.Message)
			},
			Source = IssuePagesSyntax.Parse("file:sheet\n" + CaptionLine),
			SpriteUrl = "/sheet.avif"
		};
		using StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Renderer.ObjectRenderers.Add(new IssuePagesRenderer());
		Renderer.Render(Block);
		return new HtmlParser().ParseDocument(Writer.ToString());
	}
}
