using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies infobox values through the production Markdown pipeline and shared note processing, with the site's
/// real schema attached. Some cases keep the legacy <c>{{PublicationIssueInfobox</c> name to cover the alias.
/// </summary>
public sealed class InfoboxTests
{
	/// <summary>Checks that a cover import cannot silently bury facts in the exported journal name.</summary>
	[Fact]
	public void WarnsAboutMergedIssueFacts()
	{
		const string Source = "{{Infobox PublicationIssue\nPublication=[*Vogue* (UK)](/vogue-uk)\nSubtitle=Special\nDate=June 1990\nCoverPrice=£2\nEAN13=1234567890123\n}}";
		MarkdownPipeline Pipeline = new MarkdownPipelineFactory(new TrustedLinkDomainList()).GetPipeline();
		IReadOnlyList<string> Warnings = ArticleSaveWarnings.Find(Source, Pipeline, TestInfoboxSchemas.Catalog, 1);
		Assert.Contains(Warnings, w => w.Contains("Date= inside Publication") && w.Contains("CoverDate"));
		Assert.Contains(Warnings, w => w.Contains("CoverPrice= inside Publication") && w.Contains("|#|"));
		Assert.Contains(Warnings, w => w.Contains("{{Subtitle text}}"));
		Assert.Contains(Warnings, w => w.Contains("PrintEAN-13"));
	}

	/// <summary>Distinguishes a missing separator from valid nested, escaped and literal equals signs.</summary>
	/// <param name="Fields">The authored contents of one issue box.</param>
	/// <param name="Expected">Whether a merged property should be reported.</param>
	[Theory]
	[InlineData("Publication=Vogue coverdate = June 1990", true)]
	[InlineData("Publication=Vogue |#|\r\nCoverDate=June 1990 |#| CoverPrice=£2", false)]
	[InlineData("Publication=[Vogue](https://example.com/?Date=x&Issue=y)", false)]
	[InlineData("Publication=Vogue {{Citation title=A |#| Issue=3}}", false)]
	[InlineData("Publication=Vogue £2 = two pounds and `a Date=x` and Date\\=y", false)]
	public void ChecksOnlyOuterFieldAssignments(string Fields, bool Expected)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineFactory(new TrustedLinkDomainList()).GetPipeline();
		MarkdownDocument Document = Markdown.Parse("{{Infobox PublicationIssue " + Fields + "}}", Pipeline);
		IReadOnlyList<string> Problems = InfoboxExtension.FindProblems(Document, TestInfoboxSchemas.Catalog, 1);
		Assert.Equal(Expected, Problems.Any(p => p.Contains("|#|")));
	}

	/// <summary>Checks inline formatting without introducing paragraphs or parsing property names as Markdown.</summary>
	[Fact]
	public void FormatsValuesAndEscapesLabels()
	{
		string Html = Render("{{Infobox PublicationIssue CoverDate=*January* **1993** |#| Editor=[Jane](/jane) |#| **Custom**=<script>alert(1)</script> |#| Formats=***Print*** and `digital`}}");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal("January", Document.QuerySelector("dd em")!.TextContent);
		Assert.Equal("1993", Document.QuerySelector("dd strong")!.TextContent);
		Assert.Equal("/jane", Document.QuerySelector("dd a")!.GetAttribute("href"));
		Assert.Equal("Print", Document.QuerySelector("dd em strong, dd strong em")!.TextContent);
		Assert.Equal("digital", Document.QuerySelector("dd code")!.TextContent);
		Assert.Contains("<dt>**Custom**</dt>", Html);
		Assert.Null(Document.QuerySelector("script"));
		Assert.Null(Document.QuerySelector("dd p"));
		Assert.DoesNotContain("{{Infobox", Html);
	}

	/// <summary>Ensures nested notes share numbering, formatted bodies, and functioning backlinks with prose.</summary>
	[Fact]
	public void SharesCustomFootnotesWithSurroundingProse()
	{
		string Html = Render("""
			Before.{{Footnote First note.}}

			{{Infobox PublicationIssue
			CoverDate=1993{{Footnote Sold in **1992**.}} |#|
			Editor=Jane{{Footnote See *Archive*.}}
			}}

			After.{{Footnote Last note.}}

			{{Footnotes}}
			""");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal(["1", "2", "3", "4"], Document.QuerySelectorAll("sup").Select(x => x.TextContent).ToArray());
		Assert.Equal(["2", "3"], Document.QuerySelectorAll(".infobox sup").Select(x => x.TextContent).ToArray());
		Assert.Equal(4, Document.QuerySelectorAll(".footnote-list > li").Length);
		Assert.Contains("<strong>1992</strong>", Html);
		Assert.Contains("<em>Archive</em>", Html);
		foreach (IElement Link in Document.QuerySelectorAll("sup a, .footnote-backref"))
		{
			Assert.NotNull(Document.GetElementById(Link.GetAttribute("href")![1..]));
		}
	}

	/// <summary>Uses normal document reference definitions for standard labeled footnotes and article links.</summary>
	[Fact]
	public void ResolvesStandardFootnotesAndReferenceLinks()
	{
		string Html = Render("""
			{{Infobox PublicationIssue Editor=[Jane][editor][^archive]}}

			[editor]: /jane
			[^archive]: From the *archive*.
			""");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal("/jane", Document.QuerySelector(".infobox a")!.GetAttribute("href"));
		IElement Reference = Document.QuerySelector(".infobox a[href^='#fn']")!;
		Assert.NotNull(Reference);
		Assert.Contains("archive", Document.GetElementById(Reference.GetAttribute("href")![1..])!.TextContent);
		Assert.Contains("<em>archive</em>", Html);
	}

	/// <summary>Preserves citation property separators and de-duplicates references across the article.</summary>
	[Fact]
	public void SharesCitationsAndPreservesNestedProperties()
	{
		string Html = Render("""
			Before.{{Citation title=Archive |#| year=1993}}

			{{PublicationIssueInfobox CoverDate=1993{{Citation title=Archive |#| year=1993}} |#| Editor=Jane}}

			{{Citations}}
			""");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal(2, Document.QuerySelectorAll("dt").Length);
		Assert.Equal("Editor", Document.QuerySelectorAll("dt")[1].TextContent);
		Assert.Contains("Archive", Document.QuerySelector(".citations")!.TextContent);
		Assert.Single(Document.QuerySelectorAll(".citations li"));
		Assert.Equal(2, Document.QuerySelectorAll("a[href='#cit:1']").Length);
	}

	/// <summary>Ignores outer-looking delimiters inside code spans and escaped punctuation, in an untyped infobox that keeps written order.</summary>
	/// <param name="Value">Inline Markdown containing literal directive punctuation.</param>
	/// <param name="Expected">Its visible plain-text result.</param>
	[Theory]
	[InlineData("`}} |#| {{`", "}} |#| {{")]
	[InlineData("``a ` }} |#| b``", "a ` }} |#| b")]
	[InlineData("\\}} \\|#| \\{\\{literal\\}\\}", "}} |#| {{literal}}")]
	[InlineData("Unmatched `tick", "Unmatched `tick")]
	public void PreservesLiteralDelimiters(string Value, string Expected)
	{
		string Html = Render("{{Infobox Fact=" + Value + " |#| Editor=Jane}}");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal(2, Document.QuerySelectorAll("dd").Length);
		Assert.Equal(Expected, Document.QuerySelectorAll("dd")[0].TextContent);
		Assert.Equal("Jane", Document.QuerySelectorAll("dd")[1].TextContent);
	}

	/// <summary>Allows literal closing delimiters and citations inside a custom note body.</summary>
	[Fact]
	public void SupportsCodeAndCitationsInsideInfoboxNotes()
	{
		string Html = Render("""
			{{Infobox PublicationIssue Editor=Jane{{Footnote Literal `}} |#|` and {{Citation title=Archive |#| year=1993}}.}} |#| CoverDate=1993}}

			{{Footnotes}}

			{{Citations}}
			""");
		Assert.Contains("<code>}} |#|</code>", Html);
		Assert.Contains("Archive", Html);
		Assert.Contains("<dt>Cover Date</dt><dd>1993</dd>", Html);
		Assert.DoesNotContain("{{Citation", Html);
		Assert.DoesNotContain("fnref:?", Html);
	}

	/// <summary>Retains grouping, repeated values, and empty fields, with schema fields first in schema order and unknown keys after.</summary>
	[Fact]
	public void PreservesExistingFactBehavior()
	{
		string Html = Render("{{PublicationIssueInfobox Editor=*Alice* |#| CoverDate=1993 |#| editor=**Bob** |#| Empty=}}");
		Assert.Contains("<dt>Cover Date</dt><dd>1993</dd><dt>Editor</dt><dd><em>Alice</em></dd><dt>Editor</dt><dd><strong>Bob</strong></dd><dt>Empty</dt>", Html);
		Assert.Contains("<dt>Empty</dt><dd></dd>", Html);
		Assert.DoesNotContain("fnref:", Html);
	}

	/// <summary>Applies the production external-link policy to inline links in infobox values.</summary>
	[Fact]
	public void AppliesArticleLinkPolicy()
	{
		string Html = Render("{{Infobox PublicationIssue Source=[Archive](https://example.org/archive)}}");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal("nofollow noopener", Document.QuerySelector("dd a")!.GetAttribute("rel"));
	}

	/// <summary>Shows incomplete input as escaped source instead of emitting partially parsed facts.</summary>
	[Fact]
	public void KeepsMalformedSourceVisible()
	{
		string Html = Render("{{PublicationIssueInfobox Editor=<b>Jane</b>{{Footnote Unclosed}}\nFollowing text.");
		Assert.Contains("infobox-error", Html);
		Assert.Contains("{{PublicationIssueInfobox", Html);
		Assert.Contains("Following text.", Html);
		Assert.DoesNotContain("<b>", Html);
		Assert.DoesNotContain("<dd>", Html);
	}

	/// <summary>Finds carousel covers after nested notes and ignores cover-looking properties inside code spans or citations.</summary>
	[Fact]
	public void FindsCarouselCoverAfterNestedValues()
	{
		Assert.Equal("front", ArticleCoverReference.Extract("{{CoverCarousel Caption=See {{Citation title=Archive |#| CoverImage=wrong}} |#| CoverImage=file:front}}"));
		Assert.Equal("front", ArticleCoverReference.Extract("{{CoverCarousel Caption=`}} |#| CoverImage=wrong` |#| CoverImage=file:front}}"));
	}

	/// <summary>Recognizes complete directive names while preserving indented and fenced code examples.</summary>
	/// <param name="Source">A valid directive or an example that must remain literal.</param>
	/// <param name="ExpectedCount">The number of infoboxes recognized in the document.</param>
	[Theory]
	[InlineData("{{PublicationIssueInfobox Editor=Jane}}", 1)]
	[InlineData("{{Infobox PublicationIssue\r\nEditor=Jane\r\n}}", 1)]
	[InlineData("{{PublicationIssueInfoboxExtra Editor=Jane}}", 0)]
	[InlineData("    {{Infobox PublicationIssue Editor=Jane}}", 0)]
	[InlineData("```\n{{PublicationIssueInfobox Editor=Jane}}\n```", 0)]
	[InlineData("`{{Infobox PublicationIssue Editor=Jane}}`", 0)]
	[InlineData("> {{PublicationIssueInfobox\n> Editor=Jane\n> }}", 1)]
	[InlineData("- {{Infobox PublicationIssue\n  Editor=Jane\n  }}", 1)]
	public void RecognizesDirectiveBoundaries(string Source, int ExpectedCount)
	{
		string Html = Render(Source);
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Equal(ExpectedCount, Document.QuerySelectorAll(".infobox").Length);
		if (ExpectedCount > 0) Assert.Equal("Jane", Document.QuerySelector("dd")!.TextContent);
	}

	/// <summary>Keeps heading and list punctuation inline instead of constructing nested document blocks.</summary>
	[Fact]
	public void KeepsBlockSyntaxAsInlineText()
	{
		string Html = Render("{{Infobox PublicationIssue Fact=# Heading\n- List item}}");
		using IDocument Document = new HtmlParser().ParseDocument(Html);
		Assert.Null(Document.QuerySelector(".infobox h1, .infobox ul, .infobox p"));
		Assert.Contains("# Heading", Document.QuerySelector("dd")!.TextContent);
		Assert.Contains("- List item", Document.QuerySelector("dd")!.TextContent);
	}

	/// <summary>Runs the same parsing, schema attachment and shared custom-note passes used by the article renderer.</summary>
	/// <param name="Source">The article Markdown to render.</param>
	/// <returns>HTML produced by the production pipeline before page-level layout processing.</returns>
	private static string Render(string Source)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineFactory(new TrustedLinkDomainList()).GetPipeline();
		MarkdownDocument Document = Markdown.Parse(Source, Pipeline);
		InfoboxExtension.Enrich(Document, TestInfoboxSchemas.Catalog, TestInfoboxSchemas.SiteId, "en");
		FootnoteExtension.ReprocessFootnotes(Document, Pipeline);
		CitationExtension.ReprocessCitations(Document);
		using StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Pipeline.Setup(Renderer);
		Renderer.Render(Document);
		return Writer.ToString();
	}
}
