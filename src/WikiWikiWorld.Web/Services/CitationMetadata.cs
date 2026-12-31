using System.Text.RegularExpressions;
using WikiWikiWorld.Web.Pages.Article;

namespace WikiWikiWorld.Web.Services;

/// <summary>Bibliographic metadata for the citable work described by a publication page.</summary>
/// <param name="Title">The plain article title shared with the structured data.</param>
/// <param name="JournalTitle">The name of the publication, when known.</param>
/// <param name="Publisher">The publisher of the cited work, when known.</param>
/// <param name="Date">The ISO date at the precision supported by the source.</param>
/// <param name="Volume">The printed volume, when known.</param>
/// <param name="Issue">The printed issue number, when known.</param>
/// <param name="Language">The wiki entryâ€™s language, when citing the entry itself.</param>
/// <param name="Url">The issue's canonical address or the wiki entry's stable revision permalink.</param>
/// <param name="Issns">Validated serial identifiers already stored for the publication.</param>
public sealed partial record CitationMetadata(string Title, string? JournalTitle, string? Publisher, string? Date,
	string? Volume, string? Issue, string? Language, string Url, IReadOnlyList<string> Issns)
{
	/// <summary>Builds the citation from the same parsed facts and page identity that feed the structured data.</summary>
	/// <param name="Head">The article's canonical identity and display metadata.</param>
	/// <param name="Revision">The wiki's displayed revision.</param>
	/// <param name="Facts">The issue or publication facts parsed from the article.</param>
	/// <param name="ParentFacts">The verified parent publication's parsed facts, if available.</param>
	/// <param name="ParentTitle">The verified parent publication's title, if available.</param>
	/// <returns>A citation for either the original issue or the exact wiki entry.</returns>
	internal static CitationMetadata Create(PublicationHead Head, ArticleRevision Revision, PublicationFacts Facts,
		PublicationFacts? ParentFacts = null, string? ParentTitle = null)
	{
		if (Facts.IsIssue)
		{
			(string? Volume, string? Issue, string? CoverDate) = PublicationHeadBuilder.GetIssueDetails(Facts);
			string[] Issns = PublicationHeadBuilder.GetIssns(Facts);
			if (Issns.Length == 0 && ParentFacts is not null)
			{
				Issns = PublicationHeadBuilder.GetIssns(ParentFacts);
			}
			return new CitationMetadata(Head.Title, ParentTitle ?? Facts.Single("Publication")?.Value,
				null, GetIssueDate(Facts, CoverDate),
				Volume, Issue, null, Head.CanonicalUrl, Issns);
		}

		string RevisionPath = ArticleUrlHelper.BuildRevisionPath(Revision, ArticleHistoryModel.FormatRevisionTimestamp(Revision.DateCreated));
		string RevisionUrl = new Uri(new Uri(Head.CanonicalUrl), RevisionPath).AbsoluteUri;
		string RevisionDate = Revision.DateCreated.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		return new CitationMetadata(Head.Title, null, Head.SiteName, RevisionDate, null, null,
			Revision.Culture, RevisionUrl, []);
	}

	/// <summary>Enumerates the nonempty Highwire Press and Dublin Core tags for the document head.</summary>
	/// <returns>Tag names and unescaped values for Razor to encode as HTML attributes.</returns>
	public IEnumerable<(string Name, string Content)> GetMetaTags()
	{
		string? HighwireDate = Date?.Replace('-', '/');
		(string Name, string? Content)[] Tags =
		[
			("citation_title", Title), ("citation_journal_title", JournalTitle), ("citation_publisher", Publisher),
			("citation_publication_date", HighwireDate), ("citation_date", HighwireDate),
			("citation_volume", Volume), ("citation_issue", Issue), ("citation_language", Language),
			("citation_abstract_html_url", Url), ("citation_public_url", Url),
			("DC.title", Title), ("DC.publisher", Publisher), ("DC.date", Date), ("DC.type", "Text"),
			("DC.language", Language), ("DC.identifier", Url), ("DC.source", JournalTitle)
		];
		foreach ((string Name, string? Content) in Tags)
		{
			if (!string.IsNullOrWhiteSpace(Content)) yield return (Name, Content);
		}
		foreach (string Issn in Issns)
		{
			yield return ("citation_issn", Issn);
		}
	}

	/// <summary>Builds the OpenURL context object for a single COinS span.</summary>
	/// <returns>URL-encoded fields for Razor to encode as one HTML attribute.</returns>
	public string BuildContextObject()
	{
		(string Key, string? Value)[] Fields =
		[
			("ctx_ver", "Z39.88-2004"), ("rft_val_fmt", "info:ofi/fmt:kev:mtx:journal"), ("rft.genre", "issue"),
			("rft.atitle", Title), ("rft.jtitle", JournalTitle), ("rft.date", Date), ("rft.volume", Volume),
			("rft.issue", Issue), ("rft.issn", Issns.FirstOrDefault()), ("rft_id", Url)
		];
		return string.Join('&', Fields.Where(Field => !string.IsNullOrWhiteSpace(Field.Value))
			.Select(Field => $"{Field.Key}={Uri.EscapeDataString(Field.Value!)}"));
	}

	/// <summary>Uses an agreed release date, with the cover date as the fallback issue designation.</summary>
	/// <param name="Facts">The issue's explicitly authored dates.</param>
	/// <param name="CoverDate">The cover date without any explicit volume and issue prefix.</param>
	/// <returns>An ISO date at the recorded precision, or null for an unknown or ambiguous date.</returns>
	private static string? GetIssueDate(PublicationFacts Facts, string? CoverDate)
	{
		string? Print = Facts.Single("PrintPublicationDate")?.Value;
		string? Digital = Facts.Single("ElectronicPublicationDate")?.Value;
		string? PrintDate = NormalizeDate(Print);
		string? DigitalDate = NormalizeDate(Digital);
		string? ReleaseDate = Print is null ? DigitalDate : Digital is null || PrintDate == DigitalDate ? PrintDate : null;
		return ReleaseDate ?? NormalizeDate(CoverDate);
	}

	/// <summary>Normalizes calendar dates and keeps a single-year seasonal designation at year precision.</summary>
	/// <param name="Value">A visible date or cover designation.</param>
	/// <returns>A valid year, year and month, or complete date without an inferred day.</returns>
	internal static string? NormalizeDate(string? Value)
	{
		if (Value is null) return null;
		if (DateOnly.TryParseExact(Value, ["yyyy-MM-dd", "yyyy/MM/dd", "MMMM d, yyyy", "d MMMM yyyy"],
			CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly Day))
		{
			return Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		}
		if (DateTime.TryParseExact(Value, ["yyyy-MM", "yyyy/MM", "MMMM yyyy", "MMM yyyy"],
			CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime Month))
		{
			return Month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
		}
		Match YearMatch = YearOrSeason().Match(Value);
		string Year = YearMatch.Groups["year"].Value;
		return YearMatch.Success && Year != "0000" ? Year : null;
	}

	/// <summary>Recognizes year-only and same-year seasonal issue designations.</summary>
	/// <returns>A matcher that rejects year ranges as ambiguous.</returns>
	[GeneratedRegex(@"^(?:(?:Spring|Summer|Fall|Autumn|Winter)(?:\s*[/â€“-]\s*(?:Spring|Summer|Fall|Autumn|Winter))?\s+)?(?<year>[0-9]{4})$",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex YearOrSeason();
}
