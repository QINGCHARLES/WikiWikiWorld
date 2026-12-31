using Markdig;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Checks that authors learn when rendered citation links have no destination.</summary>
public sealed class CitationSaveWarningTests
{
	/// <summary>Reports one missing bibliography per article and ignores literal examples.</summary>
	/// <param name="Source">Article markup parsed with the production extensions.</param>
	/// <param name="Expected">Number of missing bibliography warnings.</param>
	[Theory]
	[InlineData("A.{{Citation title=A}} B.{{Citation title=B}}", 1)]
	[InlineData("A.{{Citation title=A}}\n\n~~~\n{{Citations}}\n~~~", 1)]
	[InlineData("A.{{Citation title=A}}\n\n{{Citations}}", 0)]
	[InlineData("A.{{Footnote See this.{{Citation title=A}}}}\n\n{{Footnotes}}", 1)]
	[InlineData("`{{Citation title=A}}`\n\n~~~\n{{Citation title=B}}\n~~~", 0)]
	public void ChecksRenderedCitations(string Source, int Expected)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineFactory(new TrustedLinkDomainList()).GetPipeline();
		IReadOnlyList<string> Warnings = ArticleSaveWarnings.Find(Source, Pipeline, TestInfoboxSchemas.Catalog, 1);
		Assert.Equal(Expected, Warnings.Count(w => w.Contains("{{Citations}}", StringComparison.Ordinal)));
	}
}
