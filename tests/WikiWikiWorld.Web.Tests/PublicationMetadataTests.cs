using System.Text.Json;
using Markdig;
using Markdig.Syntax;
using Microsoft.AspNetCore.WebUtilities;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Pages.Article;
using WikiWikiWorld.Web.Services;
using WikiWikiWorld.Web.Helpers;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Protects the catalogue facts and header authoring syntax consumed by the article head.</summary>
public sealed class PublicationMetadataTests
{
	/// <summary>Checks labelled imports across RIS and metadata while retaining the complete printed cover designation.</summary>
	/// <param name="Cover">The original cover field, including any numbering.</param>
	/// <param name="Volume">Expected volume, if explicit.</param>
	/// <param name="Number">Expected issue identifier, if unambiguous.</param>
	/// <param name="Date">Expected date at its original precision.</param>
	[Theory]
	[InlineData("Vol. 100 Issue 1 - July 1907", "100", "1", "1907-07")]
	[InlineData("Vol. 33 - № 13 - 18 February 2011", "33", "13", "2011-02-18")]
	[InlineData("Vol. 34 No. 6 - January 2011", "34", "6", "2011-01")]
	[InlineData("Vol. 1 Issue 2 - January 3, 1918", "1", "2", "1918-01-03")]
	[InlineData("№ 002 - 2019", null, "002", "2019")]
	[InlineData("№ 13/14 - Spring 2022", null, "13/14", "2022")]
	[InlineData("Issue 0 - 5 - 11 February 2011", null, "0", null)]
	[InlineData("№ 29", null, "29", null)]
	[InlineData("2019", null, null, "2019")]
	[InlineData("23 - July 1907", null, null, null)]
	[InlineData("№ 12 - Vol. 5 Issue 4 - 2010", null, null, null)]
	[InlineData("Vol. 6 Issue 22A - June 1945", null, null, null)]
	[InlineData("№ 10 - 12", null, null, null)]
	public void NumberedCoverFieldsPreserveTheirMeaning(string Cover, string? Volume, string? Number, string? Date)
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("{{Infobox PublicationIssue Publication=Example |#| CoverDate=" + Cover + "}}"));
		const string Url = "https://en.example.test/issue";
		PublicationHead Head = new(Url, "Example", null, "Magazedia", new PublicationShareImage(Url, "Cover"), string.Empty);
		CitationMetadata Citation = CitationMetadata.Create(Head, CreateRevision(), Facts);
		Assert.Equal(Volume, Citation.Volume);
		Assert.Equal(Number, Citation.Issue);
		Assert.Equal(Date, Citation.Date);
		string Ris = PublicationCitation.ForIssue(Head, Facts).Ris;
		Assert.Contains("N1  - " + Cover + "\r\n", Ris);
		Assert.DoesNotContain("DA  - ", Ris);
		Assert.Equal(Volume is not null, Ris.Contains("VL  - " + Volume, StringComparison.Ordinal));
		Assert.Equal(Number is not null, Ris.Contains("IS  - " + Number, StringComparison.Ordinal));
	}

	/// <summary>Explicit issue fields win and conflicting entries do not silently fall back to a cover number.</summary>
	[Fact]
	public void CoverNumberDoesNotOverrideAnIssueField()
	{
		PublicationFact Cover = new("CoverDate", "Vol. 1 Issue 2 - July 1990", null);
		PublicationFact Issue = new("Issue", "№ 44", null);
		PublicationFacts Facts = new(true, null, [Cover, Issue], null);
		Assert.Equal("44", PublicationHeadBuilder.GetIssueDetails(Facts).Number);
		Assert.Null(PublicationHeadBuilder.GetIssueDetails(Facts with { Fields = [Cover, Issue, Issue] }).Number);
		Assert.Null(PublicationHeadBuilder.GetIssueDetails(Facts with { Fields = [Cover, Cover] }).Number);
		Assert.Null(PublicationHeadBuilder.GetIssueDetails(Facts with { Fields = [Cover, Issue with { Value = "Special" }] }).Number);
	}

	/// <summary>Checks that the three alt-text states and helper-encoded punctuation survive parsing.</summary>
	/// <param name="Source">One whole header directive.</param>
	/// <param name="ExpectedAlt">The authored text, empty marker or absence.</param>
	/// <param name="ExpectedFocus">The expected focus token on the same image.</param>
	[Theory]
	[InlineData("{{HeaderImage file:art |#| Focus=centre}}", null, "center")]
	[InlineData("{{HeaderImage art |#| AltText=}}", "", null)]
	[InlineData("{{HeaderImage art |#| Focus=bottom |#| AltText=Blue &#124;#&#124; green &#125;&#125; &#38; red}}", "Blue |#| green }} & red", "bottom")]
	public void HeaderDescriptionPreservesLegacyAndDecorativeMarkup(string Source, string? ExpectedAlt, string? ExpectedFocus)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new HeaderImageExtension()).Build();
		HeaderImageBlock Header = Assert.Single(Markdown.Parse(Source, Pipeline).OfType<HeaderImageBlock>());
		Assert.Equal(ExpectedAlt, Header.AltText);
		Assert.Equal(ExpectedFocus, Header.Focus);
	}

	/// <summary>Checks that legacy issue fields, a seasonal designation and an inline parent link keep their meaning.</summary>
	[Fact]
	public void LegacyIssueLinksToTheVerifiedParentWithoutGuessingADate()
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("""
			{{Eyebrow MagazineIssue}}
			{{PublicationIssueInfobox Publication=[*Example Times*](/example-times) |#| Issue=Vol. 3, No. 2–3 |#| CoverDate=Winter 1984–85 |#| PrintPublicationDate=Winter 1984–85 |#| CoverPrice=$5}}

			This readable description includes *emphasis* and [a link](/example). A second sentence follows.
			"""));
		Assert.Equal("/example-times", Facts.Single("Publication")?.Link);
		Assert.Equal("Example Times", Facts.Single("Publication")?.Value);
		Assert.Equal("This readable description includes emphasis and a link.", Facts.Lead);
		string Parent = "https://ja.example.test/example-times#periodical";
		using JsonDocument Data = JsonDocument.Parse(PublicationHeadBuilder.BuildJsonLd(CreateRevision(), Facts,
			new Uri("https://ja.example.test/issue"), "Example Times — 2–3", Facts.Lead, "Magazedia", Parent));
		JsonElement Issue = Data.RootElement.GetProperty("@graph")[1];
		Assert.Equal("2–3", Issue.GetProperty("issueNumber").GetString());
		Assert.Equal("3", Issue.GetProperty("isPartOf").GetProperty("volumeNumber").GetString());
		Assert.Equal(Parent, Issue.GetProperty("isPartOf").GetProperty("isPartOf").GetProperty("@id").GetString());
		Assert.False(Issue.TryGetProperty("datePublished", out _));
		Assert.False(Issue.TryGetProperty("offers", out _));
	}

	/// <summary>Verifies repeatable valid serial identifiers, language, and safe JSON embedding with authored text.</summary>
	[Fact]
	public void PeriodicalKeepsValidSerialNumbersAndLeavesPageLanguageIndependent()
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("""
			{{Infobox Publication ISSN=1085-9241 (print) |#| ISSN=1943-2623 (online) |#| ISSN=1084-662x |#| ISSN=2471-5393 |#| Language=English |#| Website=[example.test](https://example.test) |#| Publisher=Example (1995–2001)}}
			"""));
		const string Title = "東京 & \"Example\" </script>";
		string Json = PublicationHeadBuilder.BuildJsonLd(CreateRevision(), Facts, new Uri("https://ja.example.test/example"),
			Title, null, "Magazedia", null);
		Assert.DoesNotContain("</script", Json, StringComparison.OrdinalIgnoreCase);
		using JsonDocument Data = JsonDocument.Parse(Json);
		JsonElement Graph = Data.RootElement.GetProperty("@graph");
		Assert.Equal(Title, Graph[0].GetProperty("name").GetString());
		Assert.Equal("ja", Graph[0].GetProperty("inLanguage").GetString());
		Assert.Equal("en", Assert.Single(Graph[1].GetProperty("inLanguage").EnumerateArray()).GetString());
		Assert.Equal(["1085-9241", "1943-2623", "1084-662X"], Graph[1].GetProperty("issn").EnumerateArray().Select(Value => Value.GetString()));
		Assert.Equal("Example", Graph[1].GetProperty("publisher").GetProperty("name").GetString());
		Assert.Equal("https://example.test/", Graph[1].GetProperty("url").GetString());
	}

	/// <summary>Collects the complementary blocks used by publications that split their infobox.</summary>
	[Fact]
	public void ComplementaryBoxesDescribeOnePeriodical()
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("""
			{{Eyebrow Magazine}}
			{{Infobox Publication Publisher=Example}}

			An introductory passage separates the two infoboxes.

			{{Infobox Publication ISSN=1085-9241 (print) |#| ISSN=1943-2623 (online)}}
			"""));
		Assert.False(Facts.IsIssue);
		Assert.Equal("Example", Facts.Single("Publisher")?.Value);
		Assert.Equal(2, Facts.Fields.Count(Fact => Fact.Key == "ISSN"));
	}

	/// <summary>Preserves the serial designation and exports the separately labelled issue within the volume.</summary>
	[Fact]
	public void SerialAndVolumeNumberingRemainDistinct()
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("""
			{{Infobox PublicationIssue Publication=[*Adbusters*](/adbusters) |#| Issue=№ 129 - Vol. 24 Issue 4 |#| CoverDate=2016}}
			"""));
		const string Url = "https://en.example.test/issue";
		PublicationHead Head = new(Url, "Adbusters - № 129 - Vol. 24 Issue 4", null, "Magazedia", new PublicationShareImage(Url, "Cover"), string.Empty);
		string Ris = PublicationCitation.ForIssue(Head, Facts).Ris;
		Assert.Contains("VL  - 24\r\nIS  - 4\r\n", Ris);
		Assert.Contains("N1  - № 129 - Vol. 24 Issue 4 · 2016\r\n", Ris);
		CitationMetadata Citation = CitationMetadata.Create(Head, CreateRevision(), Facts, null);
		Dictionary<string, string> Tags = Citation.GetMetaTags().ToDictionary(Tag => Tag.Name, Tag => Tag.Content);
		Assert.Equal("24", Tags["citation_volume"]);
		Assert.Equal("4", Tags["citation_issue"]);
		var Keys = QueryHelpers.ParseQuery(Citation.BuildContextObject());
		Assert.Equal("24", Keys["rft.volume"]);
		Assert.Equal("4", Keys["rft.issue"]);
	}

	/// <summary>Leaves competing serial numbers and incomplete volume labels in notes only.</summary>
	/// <param name="Designation">A designation without a clear issue within a volume.</param>
	[Theory]
	[InlineData("№ 129 - № 4")]
	[InlineData("№ 129 - Vol. 24")]
	[InlineData("№ 129 - Vol. 24 Issue 4 supplement")]
	public void IncompleteDualNumberingDoesNotGuessAnIssue(string Designation)
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("{{Infobox PublicationIssue Publication=Example |#| Issue=" + Designation + "}}"));
		const string Url = "https://en.example.test/example";
		PublicationHead Head = new(Url, "Example", null, "Magazedia", new PublicationShareImage(Url, "Cover"), string.Empty);
		string Ris = PublicationCitation.ForIssue(Head, Facts).Ris;
		Assert.Contains("N1  - " + Designation, Ris);
		Assert.DoesNotContain("IS  - ", Ris);
		Assert.DoesNotContain("VL  - ", Ris);
	}

	/// <summary>Protects the edition-specific RIS output and a revision permalink on a whole minute.</summary>
	[Fact]
	public void CitationsPreserveSeasonAndRevisionAtAWholeMinute()
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("""
			{{Infobox PublicationIssue Publication=[*Example*](/example) |#| Issue=Volume 3 - Issue 2 |#| CoverDate=Fall 2016}}
			"""));
		const string Url = "https://ja.example.test/issue";
		PublicationHead Head = new(Url, "Example No. 2", null, "Magazedia", new PublicationShareImage(Url, "Cover"), string.Empty);
		PublicationCitation IssueCitation = PublicationCitation.ForIssue(Head, Facts);
		Assert.Contains("JF  - Example\r\n", IssueCitation.Ris);
		Assert.Contains("VL  - 3\r\nIS  - 2\r\n", IssueCitation.Ris);
		Assert.Contains("Fall 2016", IssueCitation.Text);
		Assert.DoesNotContain("DA  - ", IssueCitation.Ris);

		ArticleRevision Revision = CreateRevision();
		string Timestamp = ArticleHistoryModel.FormatRevisionTimestamp(Revision.DateCreated);
		Assert.True(RevisionDateParser.TryParseRevisionDate(Timestamp, out DateTimeOffset Parsed));
		Assert.Equal(Revision.DateCreated, Parsed);
		PublicationCitation PageCitation = PublicationCitation.ForPage(Head, Revision, Url + "/revision/" + Timestamp);
		Assert.Contains("TY  - WEB\r\n", PageCitation.Ris);
		Assert.Contains("/revision/20261122120000\r\n", PageCitation.Ris);
	}

	/// <summary>Checks that the citation tags and COinS agree on the issue facts and preserve unknown precision.</summary>
	[Fact]
	public void IssueCitationUsesSharedFactsAndDoesNotInventADay()
	{
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("""
			{{Infobox PublicationIssue Publication=[*Example*](/example) |#| Issue=Volume 3 - Issue 2 |#| CoverDate=Fall 2016}}

			This sufficiently long paragraph belongs to the page body only.
			"""));
		PublicationFacts Parent = Assert.IsType<PublicationFacts>(Parse("""
			{{Infobox Publication Publisher=Example Press (2010–present) |#| ISSN=1084-662X}}
			"""));
		const string Url = "https://ja.example.test/issue";
		const string Title = "東京 & \"Example\" #2";
		PublicationHead Head = new(Url, Title, null, "Magazedia", new PublicationShareImage(Url, "Cover"), string.Empty);
		CitationMetadata Citation = CitationMetadata.Create(Head, CreateRevision(), Facts, Parent);
		Dictionary<string, string> Tags = Citation.GetMetaTags().ToDictionary(Tag => Tag.Name, Tag => Tag.Content);
		Assert.Equal(Title, Tags["citation_title"]);
		Assert.Equal(Title, Tags["DC.title"]);
		Assert.Equal("Example", Tags["citation_journal_title"]);
		Assert.Equal("Example", Tags["DC.source"]);
		Assert.DoesNotContain("citation_publisher", Tags.Keys);
		Assert.DoesNotContain("DC.publisher", Tags.Keys);
		Assert.Equal("3", Tags["citation_volume"]);
		Assert.Equal("2", Tags["citation_issue"]);
		Assert.Equal("2016", Tags["citation_publication_date"]);
		Assert.Equal("2016", Tags["citation_date"]);
		Assert.Equal("2016", Tags["DC.date"]);
		Assert.DoesNotContain("citation_language", Tags.Keys);
		Assert.DoesNotContain("DC.language", Tags.Keys);
		Assert.Equal("Text", Tags["DC.type"]);
		Assert.Equal(Url, Tags["citation_abstract_html_url"]);
		Assert.Equal(Url, Tags["citation_public_url"]);
		Assert.Equal(Url, Tags["DC.identifier"]);
		Assert.Equal("1084-662X", Tags["citation_issn"]);

		string Context = Citation.BuildContextObject();
		Assert.DoesNotContain(Facts.Lead!, Context);
		Assert.Contains(Uri.EscapeDataString(Title), Context);
		var Keys = QueryHelpers.ParseQuery(Context);
		Assert.Equal("Z39.88-2004", Keys["ctx_ver"]);
		Assert.Equal("info:ofi/fmt:kev:mtx:journal", Keys["rft_val_fmt"]);
		Assert.Equal("issue", Keys["rft.genre"]);
		Assert.Equal(Title, Keys["rft.atitle"]);
		Assert.Equal("Example", Keys["rft.jtitle"]);
		Assert.Equal("2016", Keys["rft.date"]);
		Assert.Equal("3", Keys["rft.volume"]);
		Assert.Equal("2", Keys["rft.issue"]);
		Assert.Equal(Url, Keys["rft_id"]);
	}

	/// <summary>Checks the stable permalink and date of the cited wiki revision.</summary>
	[Fact]
	public void PageCitationUsesTheRevisionPermalinkAndItsDate()
	{
		ArticleRevision Revision = CreateRevision();
		string Timestamp = ArticleHistoryModel.FormatRevisionTimestamp(Revision.DateCreated);
		Assert.True(RevisionDateParser.TryParseRevisionDate(Timestamp, out DateTimeOffset Parsed));
		Assert.Equal(Revision.DateCreated, Parsed);

		const string Url = "https://ja.example.test/example";
		PublicationHead Head = new(Url, "Example", null, "Magazedia", new PublicationShareImage(Url, "Cover"), string.Empty);
		PublicationFacts Facts = Assert.IsType<PublicationFacts>(Parse("{{Infobox Publication Publisher=Example Press}}"));
		CitationMetadata Citation = CitationMetadata.Create(Head, Revision, Facts);
		Dictionary<string, string> Tags = Citation.GetMetaTags().ToDictionary(Tag => Tag.Name, Tag => Tag.Content);
		string Permalink = Url + "/revision/20261122120000";
		Assert.Equal(Permalink, Tags["citation_public_url"]);
		Assert.Equal(Permalink, Tags["citation_abstract_html_url"]);
		Assert.Equal(Permalink, Tags["DC.identifier"]);
		Assert.DoesNotContain("citation_journal_title", Tags.Keys);
		Assert.Equal("Magazedia", Tags["citation_publisher"]);
		Assert.Equal("2026/11/22", Tags["citation_publication_date"]);
		Assert.Equal("2026-11-22", Tags["DC.date"]);
		Assert.DoesNotContain("citation_volume", Tags.Keys);
		Assert.DoesNotContain("citation_issue", Tags.Keys);
		Assert.DoesNotContain("citation_issn", Tags.Keys);
	}

	/// <summary>Protects calendar precision and rejects ambiguous cover dates.</summary>
	/// <param name="Input">The date as written in the infobox.</param>
	/// <param name="Expected">The supported ISO date, if any.</param>
	[Theory]
	[InlineData("1980-03-08", "1980-03-08")]
	[InlineData("March 1980", "1980-03")]
	[InlineData("1980-03", "1980-03")]
	[InlineData("1980", "1980")]
	[InlineData("Spring/Summer 1980", "1980")]
	[InlineData("Winter 1984–85", null)]
	[InlineData("1980-13", null)]
	[InlineData("1981-02-29", null)]
	[InlineData("0000", null)]
	public void CitationDatesPreservePrecision(string Input, string? Expected) =>
		Assert.Equal(Expected, CitationMetadata.NormalizeDate(Input));

	/// <summary>Prevents examples, conflicting subject types and multiple main boxes from creating a false record.</summary>
	/// <param name="Source">The article markup to classify.</param>
	[Theory]
	[InlineData("```markdown\n{{Infobox Publication ISSN=1084-662X}}\n```")]
	[InlineData("{{Eyebrow Magazine}}\n{{Infobox PublicationIssue Issue=7}}")]
	[InlineData("{{Infobox Publication ISSN=1084-662X}}\n{{Infobox Publication ISSN=1085-9241}}")]
	public void AmbiguousSourceDoesNotCreateACatalogueRecord(string Source) => Assert.Null(Parse(Source));

	/// <summary>Runs the same infobox and eyebrow configuration as Magazedia.</summary>
	/// <param name="Source">The fixture article's markup.</param>
	/// <returns>Its extracted publication facts when present.</returns>
	private static PublicationFacts? Parse(string Source)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new InfoboxExtension()).Use(new EyebrowExtension()).Build();
		MarkdownDocument Document = Markdown.Parse(Source, Pipeline);
		InfoboxExtension.Enrich(Document, TestInfoboxSchemas.Catalog, 1, "ja");
		EyebrowExtension.Enrich(Document);
		return PublicationFacts.Extract(Document);
	}

	/// <summary>Provides an article revision whose date and language describe only the wiki entry.</summary>
	/// <returns>A fixed Japanese wiki revision.</returns>
	private static ArticleRevision CreateRevision() => new()
	{
		Culture = "ja", Title = "Example", UrlSlug = "example", Text = string.Empty, RevisionReason = string.Empty,
		DateCreated = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero)
	};
}
