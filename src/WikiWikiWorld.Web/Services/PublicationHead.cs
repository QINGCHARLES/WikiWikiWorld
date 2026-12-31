using System.Text.Json;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>Metadata for a public Magazedia article, ready to render in the document head.</summary>
/// <param name="CanonicalUrl">The permanent URL of this language edition.</param>
/// <param name="Title">The plain encyclopedia article title.</param>
/// <param name="Description">The plain summary shared by search and link previews.</param>
/// <param name="SiteName">The encyclopedia name for previews.</param>
/// <param name="Image">The selected social image and its description.</param>
/// <param name="JsonLd">The HTML-safe serialized page and publication records.</param>
public sealed record PublicationHead(string CanonicalUrl, string Title, string? Description, string SiteName,
	PublicationShareImage Image, string JsonLd)
{
	/// <summary>Gets the embedded citation for the article or its original issue.</summary>
	public CitationMetadata? Citation { get; init; }
}

/// <summary>An image for use in a social link preview.</summary>
/// <param name="Url">An absolute HTTPS image URL on the wiki.</param>
/// <param name="AltText">A description of the image shown in the card.</param>
/// <param name="WidthPixels">The known width of a prepared social image.</param>
/// <param name="HeightPixels">The known height of a prepared social image.</param>
public sealed record PublicationShareImage(string Url, string AltText, int? WidthPixels = null, int? HeightPixels = null);

/// <summary>A canonical alternate language edition of a publication article.</summary>
/// <param name="Culture">The alternate article's language tag.</param>
/// <param name="Url">The alternate article's canonical URL.</param>
public sealed record PublicationAlternate(string Culture, string Url);

/// <summary>Builds public article previews and publication metadata from the parsed article.</summary>
/// <param name="Context">The current site's article context.</param>
/// <param name="PipelineFactory">The wiki Markdown parser.</param>
/// <param name="InfoboxSchemas">The site's declared infobox types and field schemas.</param>
/// <param name="LanguageService">The current article translation groups.</param>
/// <param name="ShareImageCache">The generator and cache for crawler-friendly artwork.</param>
public sealed partial class PublicationHeadBuilder(WikiWikiWorldDbContext Context, IMarkdownPipelineFactory PipelineFactory,
	InfoboxSchemaCatalog InfoboxSchemas, ArticleLanguageService LanguageService, PublicationShareImageCache ShareImageCache)
{
	/// <summary>Builds the head metadata for a current article with a publication subject.</summary>
	/// <param name="Revision">The current article revision.</param>
	/// <param name="Rendered">Facts and artwork from the existing article render.</param>
	/// <param name="Facts">The publication subject and its validated field candidates.</param>
	/// <param name="Site">The configured site serving the article.</param>
	/// <param name="Request">The request's resolved host, scheme and port.</param>
	/// <param name="CancellationToken">Cancels article lookups and share image generation.</param>
	/// <returns>Metadata for the encyclopedia page and its subject.</returns>
	public async Task<PublicationHead> BuildAsync(ArticleRevision Revision, RenderedArticle Rendered, PublicationFacts Facts,
		SiteInfo Site, HttpRequest Request, CancellationToken CancellationToken)
	{
		string RootDomain = SiteCultureHelper.GetRootDomain(Site, Request.Host.Host);
		string Origin = SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Request.Scheme, Request.Host.Port, Revision.Culture);
		Uri Canonical = new(Origin + ArticleUrlHelper.BuildArticlePath(Revision));
		string Title = DisplayTitleHelper.ToPlainText(null, Revision.Title);
		string? Description = string.IsNullOrWhiteSpace(Rendered.MetaDescription)
			? Facts.Lead ?? DescribeIssue(Facts)
			: Rendered.MetaDescription.Trim();
		(string Id, string Title, PublicationFacts Facts)? Parent = await ResolveParentAsync(Revision, Facts, Canonical, CancellationToken);
		PublicationShareImage Image = await SelectImageAsync(Canonical, Rendered, Facts.Cover, Facts.IsIssue, Title, Site, CancellationToken);
		string JsonLd = BuildJsonLd(Revision, Facts, Canonical, Title, Description, Site.SiteName, Parent?.Id,
			Site.SiteId == MagazediaIdentity.SiteId, Parent?.Title);
		PublicationHead Head = new(Canonical.AbsoluteUri, Title, Description, Site.SiteName, Image, JsonLd);
		return Head with { Citation = CitationMetadata.Create(Head, Revision, Facts, Parent?.Facts, Parent?.Title) };
	}

	/// <summary>Builds a preview for a current encyclopedia article without publication-specific facts.</summary>
	/// <param name="Revision">The article revision whose URL and title will be shared.</param>
	/// <param name="Rendered">The resolved descriptions and artwork from the existing parse.</param>
	/// <param name="Site">The configured wiki serving this page.</param>
	/// <param name="Request">The request on the canonical public host.</param>
	/// <param name="CancellationToken">Cancels resolving the preview artwork.</param>
	/// <returns>A shareable article preview for the resolved site.</returns>
	public async Task<SharePreview> BuildArticlePreviewAsync(ArticleRevision Revision, RenderedArticle Rendered,
		SiteInfo Site, HttpRequest Request, CancellationToken CancellationToken)
	{
		Uri Canonical = new(new UriBuilder(Request.Scheme, Request.Host.Host, Request.Host.Port ?? -1).Uri,
			ArticleUrlHelper.BuildArticlePath(Revision));
		string Title = DisplayTitleHelper.ToPlainText(null, Revision.Title);
		string Description = string.IsNullOrWhiteSpace(Rendered.MetaDescription)
			? Rendered.ShareLead ?? SharePreview.SiteDescription(Site) : Rendered.MetaDescription.Trim();
		bool IsIssue = Rendered.Eyebrow is { } Eyebrow && EyebrowExtension.IsPublicationIssue(Eyebrow);
		PublicationShareImage Image = await SelectImageAsync(Canonical, Rendered, Rendered.ShareCover, IsIssue, Title, Site, CancellationToken);
		return new SharePreview(Canonical.AbsoluteUri, Title, Description, Site.SiteName, Image, "article");
	}

	/// <summary>Builds the preview and structured data for one page of a category's members.</summary>
	/// <remarks>The picture is the category's own header image, or the site's card; a member's cover is never chosen for it.</remarks>
	/// <param name="Revision">The current category revision.</param>
	/// <param name="Rendered">The category's description and header image.</param>
	/// <param name="CanonicalUrl">The page's permanent URL, with its page number after the first page.</param>
	/// <param name="Site">The configured site serving the category.</param>
	/// <param name="Request">The request on the canonical public host.</param>
	/// <param name="CancellationToken">Cancels share image generation.</param>
	/// <returns>The share preview, and HTML-safe JSON-LD describing the page as a collection within the site.</returns>
	public async Task<(SharePreview Preview, string JsonLd)> BuildCategoryAsync(ArticleRevision Revision, RenderedArticle Rendered,
		string CanonicalUrl, SiteInfo Site, HttpRequest Request, CancellationToken CancellationToken)
	{
		SharePreview Preview = await BuildArticlePreviewAsync(Revision, Rendered, Site, Request, CancellationToken)
			with { CanonicalUrl = CanonicalUrl, Type = "website" };
		string HomeUrl = new Uri(new Uri(CanonicalUrl), "/").AbsoluteUri;
		string BreadcrumbId = CanonicalUrl + "#breadcrumb";
		Dictionary<string, object> Page = new()
		{
			["@type"] = "CollectionPage", ["@id"] = CanonicalUrl, ["url"] = CanonicalUrl, ["name"] = Preview.Title,
			["inLanguage"] = Revision.Culture,
			["dateModified"] = Revision.DateCreated.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
			["isPartOf"] = new Dictionary<string, string>
			{
				["@type"] = "WebSite", ["@id"] = HomeUrl + "#website", ["url"] = HomeUrl, ["name"] = Site.SiteName
			},
			["publisher"] = Site.SiteId == MagazediaIdentity.SiteId
				? MagazediaIdentity.PublisherReference(Site.SiteName)
				: new Dictionary<string, string> { ["@type"] = "Organization", ["name"] = Site.SiteName },
			["breadcrumb"] = new Dictionary<string, string> { ["@id"] = BreadcrumbId }
		};
		if (!string.IsNullOrWhiteSpace(Rendered.MetaDescription)) Page["description"] = Rendered.MetaDescription.Trim();
		// The default encoder escapes <, > and &, so the result is safe inside <script type="application/ld+json">.
		string JsonLd = JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["@context"] = "https://schema.org",
			["@graph"] = new object[] { Page, BuildBreadcrumbs(BreadcrumbId, [(Site.SiteName, HomeUrl), (Preview.Title, CanonicalUrl)]) }
		});
		return (Preview, JsonLd);
	}

	/// <summary>Summarizes a sparse issue using the publication name and printed designation in the article.</summary>
	/// <param name="Facts">The issue's visible fields, which may use the article's language.</param>
	/// <returns>A short description when the article supplies both a publication and a designation.</returns>
	private static string? DescribeIssue(PublicationFacts Facts)
	{
		if (!Facts.IsIssue || Facts.Single("Publication")?.Value is not { } Publication) return null;
		string? Designation = Facts.Single("CoverDate")?.Value ?? Facts.Single("Issue")?.Value;
		return Designation is null ? null : $"{Publication} · {Designation}";
	}

	/// <summary>Resolves an issue's explicit parent link within the same site and culture.</summary>
	/// <param name="Revision">The current issue revision.</param>
	/// <param name="Facts">The source infobox facts.</param>
	/// <param name="Canonical">The issue's absolute canonical address.</param>
	/// <param name="CancellationToken">Cancels the parent query.</param>
	/// <returns>The parent periodical identity, title and facts when the destination describes a current publication.</returns>
	private async Task<(string Id, string Title, PublicationFacts Facts)?> ResolveParentAsync(ArticleRevision Revision, PublicationFacts Facts, Uri Canonical,
		CancellationToken CancellationToken)
	{
		if (!Facts.IsIssue || Facts.Single("Publication")?.Link is not { } Link
			|| !Uri.TryCreate(Canonical, Link, out Uri? Target)
			|| Target.GetLeftPart(UriPartial.Authority) != Canonical.GetLeftPart(UriPartial.Authority)
			|| Target.UserInfo.Length > 0 || Target.Query.Length > 0 || Target.Fragment.Length > 0)
		{
			return null;
		}
		string Slug = Uri.UnescapeDataString(Target.AbsolutePath.Trim('/'));
		if (Slug.Length == 0 || Slug.Contains('/') || Slug.Contains('\\') || ArticleUrlHelper.HasFileNamespacePrefix(Slug))
			return null;

		var Parent = await Context.ArticleRevisions.AsNoTracking()
			.Where(Item => Item.SiteId == Revision.SiteId && Item.Culture == Revision.Culture && Item.IsCurrent
				&& Item.Type == ArticleType.Article && Item.UrlSlug == Slug && Item.CanonicalArticleId != Revision.CanonicalArticleId)
			.Select(Item => new { Item.UrlSlug, Item.Title, Item.Text }).FirstOrDefaultAsync(CancellationToken);
		if (Parent is null) return null;

		MarkdownDocument Document = Markdown.Parse(Parent.Text, PipelineFactory.GetPipeline());
		EyebrowExtension.Enrich(Document);
		InfoboxExtension.Enrich(Document, InfoboxSchemas, Revision.SiteId, Revision.Culture);
		if (PublicationFacts.Extract(Document) is not { IsIssue: false } ParentFacts) return null;
		string Id = new Uri(Canonical, ArticleUrlHelper.BuildArticlePath(Parent.UrlSlug, ArticleType.Article) + "#periodical").AbsoluteUri;
		return (Id, DisplayTitleHelper.ToPlainText(null, Parent.Title), ParentFacts);
	}

	/// <summary>Produces reciprocal links from the article's active translation group.</summary>
	/// <param name="Revision">The current article.</param>
	/// <param name="Site">The site's configured culture origins.</param>
	/// <param name="Request">The scheme and port to apply to those origins.</param>
	/// <param name="CancellationToken">Cancels the translation lookup.</param>
	/// <returns>Public language alternates, or an empty list where no translations qualify.</returns>
	public async Task<IReadOnlyList<PublicationAlternate>> GetAlternatesAsync(ArticleRevision Revision, SiteInfo Site,
		HttpRequest Request, CancellationToken CancellationToken)
	{
		if (Revision.Culture.StartsWith("xx-", StringComparison.OrdinalIgnoreCase)) return [];
		string RootDomain = SiteCultureHelper.GetRootDomain(Site, Request.Host.Host);
		IReadOnlyList<string> Cultures = SiteCultureHelper.GetCultures(Site, RootDomain);
		IReadOnlyList<ArticleLanguageEntry> Entries = await LanguageService.GetLanguagesAsync(Revision.CanonicalArticleId, CancellationToken);
		List<PublicationAlternate> Alternates = [.. Entries.Where(Entry => Entry.Type == ArticleType.Article
			&& Cultures.Contains(Entry.Culture, StringComparer.OrdinalIgnoreCase)
			&& !Entry.Culture.StartsWith("xx-", StringComparison.OrdinalIgnoreCase))
			.Select(Entry => new PublicationAlternate(Entry.Culture,
				new Uri(SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Request.Scheme, Request.Host.Port, Entry.Culture)
					+ ArticleUrlHelper.BuildArticlePath(Entry.UrlSlug, Entry.Type)).AbsoluteUri))];
		if (Alternates.Count == 0) return [];
		string Origin = SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Request.Scheme, Request.Host.Port, Revision.Culture);
		Alternates.Add(new PublicationAlternate(Revision.Culture, new Uri(Origin + ArticleUrlHelper.BuildArticlePath(Revision)).AbsoluteUri));
		return [.. Alternates.OrderBy(Alternate => Alternate.Culture, StringComparer.OrdinalIgnoreCase)];
	}

	/// <summary>Chooses the first available JPEG rendition from the cover and article header: the cover first for an
	/// issue, whose cover is its picture, and the header first for a publication, whose header is chosen to represent
	/// the whole title. The site's own card is the last resort.</summary>
	/// <param name="Canonical">The article's URL, used to expand asset paths.</param>
	/// <param name="Rendered">The resolved header and its descriptions.</param>
	/// <param name="FrontCover">The resolved first cover, if any.</param>
	/// <param name="IsIssue">Whether this page's cover takes precedence over its header.</param>
	/// <param name="Title">The article title used in fallback descriptions.</param>
	/// <param name="Site">The site whose brand card is the final fallback.</param>
	/// <param name="CancellationToken">Cancels card generation for this request.</param>
	/// <returns>A crawler-accessible JPEG card.</returns>
	private async Task<PublicationShareImage> SelectImageAsync(Uri Canonical, RenderedArticle Rendered, CoverCarouselImage? FrontCover,
		bool IsIssue, string Title, SiteInfo Site, CancellationToken CancellationToken)
	{
		string? HeaderAlt = string.IsNullOrWhiteSpace(Rendered.HeaderImageAltText)
			? Rendered.HeaderImageFileDescription : Rendered.HeaderImageAltText;
		(string? Path, string Alt, bool IsCover, string? Focus) Header = (Rendered.HeaderImage, HeaderAlt ?? Title, false, Rendered.HeaderImageFocus);
		(string? Path, string Alt, bool IsCover, string? Focus) Cover = (FrontCover?.ImageUrl, FrontCover?.AltText ?? Title, true, null);
		var (First, Second) = IsIssue ? (Cover, Header) : (Header, Cover);
		return await ShareImageCache.GetAsync(Canonical, First.Path, First.Alt, First.IsCover, First.Focus, CancellationToken)
			?? await ShareImageCache.GetAsync(Canonical, Second.Path, Second.Alt, Second.IsCover, Second.Focus, CancellationToken)
			?? SharePreview.SiteImage(Canonical, Site);
	}

	/// <summary>Serializes the wiki page and its primary subject as independent Schema.org records.</summary>
	/// <param name="Revision">The wiki revision, whose timestamp describes the page.</param>
	/// <param name="Facts">The bibliographic facts describing the subject.</param>
	/// <param name="Canonical">The canonical URL of the wiki page.</param>
	/// <param name="Title">The plain title displayed for the article and subject.</param>
	/// <param name="Description">The page's search summary.</param>
	/// <param name="SiteName">The publisher of the encyclopedia page.</param>
	/// <param name="Parent">The verified parent periodical ID, if known.</param>
	/// <param name="IsMagazedia">
	/// Whether the page is on Magazedia, whose publisher then points at the organization the home page describes in full
	/// (<see cref="MagazediaIdentity.OrganizationId"/>); other sites name their publisher only.
	/// </param>
	/// <param name="ParentTitle">
	/// The parent periodical's plain title. With <paramref name="Parent"/>, an issue page also gets a
	/// <c>BreadcrumbList</c> of periodical then issue, which search engines can show in place of the bare URL.
	/// </param>
	/// <returns>HTML-safe JSON-LD for a script data block.</returns>
	internal static string BuildJsonLd(ArticleRevision Revision, PublicationFacts Facts, Uri Canonical, string Title,
		string? Description, string SiteName, string? Parent, bool IsMagazedia = false, string? ParentTitle = null)
	{
		string PageId = Canonical.AbsoluteUri;
		string SubjectId = PageId + (Facts.IsIssue ? "#issue" : "#periodical");
		Dictionary<string, object> Page = new()
		{
			["@type"] = "WebPage", ["@id"] = PageId, ["url"] = PageId, ["name"] = Title,
			["inLanguage"] = Revision.Culture, ["dateModified"] = Revision.DateCreated.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
			["mainEntity"] = new Dictionary<string, string> { ["@id"] = SubjectId },
			["publisher"] = IsMagazedia
				? MagazediaIdentity.PublisherReference(SiteName)
				: new Dictionary<string, string> { ["@type"] = "Organization", ["name"] = SiteName }
		};
		if (Description is not null) Page["description"] = Description;
		Dictionary<string, object> Subject = new()
		{
			["@type"] = Facts.IsIssue ? "PublicationIssue" : "Periodical", ["@id"] = SubjectId, ["name"] = Title
		};
		if (Facts.IsIssue)
		{
			if (Facts.Cover is { } Cover) Subject["image"] = new Uri(Canonical, Cover.ImageUrl).AbsoluteUri;
			(string? Volume, string? Number, _) = GetIssueDetails(Facts);
			if (Number is not null) Subject["issueNumber"] = Number;
			if (Parent is not null)
			{
				Subject["isPartOf"] = Volume is not null
					? new Dictionary<string, object>
					{
						["@type"] = "PublicationVolume", ["volumeNumber"] = Volume,
						["isPartOf"] = new Dictionary<string, string> { ["@id"] = Parent }
					}
					: new Dictionary<string, string> { ["@id"] = Parent };
			}
			if (GetReleaseDate(Facts) is { } Date)
			{
				Subject["datePublished"] = Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			}
		}
		else
		{
			string[] Issns = GetIssns(Facts);
			if (Issns.Length > 0) Subject["issn"] = Issns;
			string[] Languages = [.. Facts.Fields.Where(Fact => Fact.Key.Equals("Language", StringComparison.OrdinalIgnoreCase))
				.Select(Fact => FindLanguage(Fact.Value)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
			if (Languages.Length > 0) Subject["inLanguage"] = Languages;
			if (Uri.TryCreate(Facts.Single("Website")?.Link, UriKind.Absolute, out Uri? Website)
				&& Website.Scheme is "https" or "http" && Website.Host.Length > 0 && Website.UserInfo.Length == 0)
			{
				Subject["url"] = Website.AbsoluteUri;
			}
			if (Facts.Single("Publisher")?.Value is { } Publisher)
			{
				Publisher = PublisherYears().Replace(Publisher, string.Empty).Trim();
				if (Publisher.Length > 0 && !Publisher.Contains('('))
					Subject["publisher"] = new Dictionary<string, string> { ["@type"] = "Organization", ["name"] = Publisher };
			}
		}
		if (Facts.Single("Editor")?.Value is { } Editor && Editor.IndexOfAny(['(', ';', ',', '/']) < 0)
			Subject["editor"] = new Dictionary<string, string> { ["@type"] = "Person", ["name"] = Editor };

		List<Dictionary<string, object>> Graph = [Page, Subject];
		if (Facts.IsIssue && Parent is not null && !string.IsNullOrWhiteSpace(ParentTitle))
		{
			string BreadcrumbId = PageId + "#breadcrumb";
			Page["breadcrumb"] = new Dictionary<string, string> { ["@id"] = BreadcrumbId };
			Graph.Add(BuildBreadcrumbs(BreadcrumbId, [(ParentTitle, new Uri(Parent).GetLeftPart(UriPartial.Query)), (Title, PageId)]));
		}
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["@context"] = "https://schema.org", ["@graph"] = Graph
		});
	}

	/// <summary>Builds a Schema.org breadcrumb trail, numbering its steps from 1 in the order given.</summary>
	/// <param name="Id">The trail's node ID, which the page's <c>breadcrumb</c> property points at.</param>
	/// <param name="Steps">The trail from the outermost page to the current one, each with its plain name and absolute URL.</param>
	/// <returns>A <c>BreadcrumbList</c> node for the JSON-LD graph.</returns>
	private static Dictionary<string, object> BuildBreadcrumbs(string Id, IReadOnlyList<(string Name, string Url)> Steps) => new()
	{
		["@type"] = "BreadcrumbList", ["@id"] = Id,
		["itemListElement"] = Steps.Select((Step, Index) => new Dictionary<string, object>
		{
			["@type"] = "ListItem", ["position"] = Index + 1, ["name"] = Step.Name, ["item"] = Step.Url
		}).ToArray()
	};

	/// <summary>Collects the stored serial identifiers at the same validation level for citations and structured data.</summary>
	/// <param name="Facts">The facts from the publication or issue.</param>
	/// <returns>The unique serial identifiers with valid checksums.</returns>
	internal static string[] GetIssns(PublicationFacts Facts) =>
		[.. Facts.Fields.Where(Fact => Fact.Key.Equals("ISSN", StringComparison.OrdinalIgnoreCase))
			.Select(Fact => Issn().Match(Fact.Value)).Where(Match => Match.Success)
			.Select(Match => Match.Groups[1].Value.ToUpperInvariant()).Where(IsValidIssn).Distinct(StringComparer.Ordinal)];

	/// <summary>Reads structured numbering and the cover date without changing the printed designation.</summary>
	/// <param name="Facts">The issue's visible fields. A separate issue field takes precedence, even if ambiguous.</param>
	/// <returns>The volume, issue and cover date, leaving unrecognized dates intact for normal date validation.</returns>
	internal static (string? Volume, string? Number, string? CoverDate) GetIssueDetails(PublicationFacts Facts)
	{
		string? CoverDate = Facts.Single("CoverDate")?.Value;
		Match Match;
		if (Facts.Single("Issue")?.Value is { } Designation)
		{
			Match = IssueNumber().Match(Designation);
			if (!Match.Success)
			{
				Match = SerialAndVolumeIssue().Match(Designation);
			}
		}
		else
		{
			// Older imports put the complete designation in CoverDate. Never read a bare year as an issue.
			if (CoverDate is null || Facts.Fields.Any(x => x.Key.Equals("Issue", StringComparison.OrdinalIgnoreCase)))
				return (null, null, CoverDate);

			Match = NumberedCoverDate().Match(CoverDate);
			if (Match.Success)
			{
				CoverDate = Match.Groups["date"].Success ? Match.Groups["date"].Value : null;
			}
		}
		if (!Match.Success) return (null, null, CoverDate);
		return (Match.Groups["volume"].Success ? Match.Groups["volume"].Value : null, Match.Groups["issue"].Value, CoverDate);
	}

	/// <summary>Recognizes explicitly labelled numbers in a combined cover designation, with an optional dated suffix.</summary>
	/// <returns>A matcher that excludes alternate numbering labels and keeps compact issue ranges together.</returns>
	[GeneratedRegex(@"^(?:Vol\. (?<volume>[0-9]+)(?: - |,? ))?(?:№|Issue|No\.) (?<issue>[0-9]+(?:[-/][0-9]+)?)(?: - (?<date>(?!.*\b(?:Issue|Vol|No|Number)\b)(?:[A-Za-z0-9 ,./–-]*[ ,/-])?[12][0-9]{3}))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex NumberedCoverDate();

	/// <summary>Gets an independently entered, precise release date shared by the documented formats.</summary>
	/// <param name="Facts">The issue's visible facts.</param>
	/// <returns>The full release date, or null for absent, imprecise or differing dates.</returns>
	internal static DateOnly? GetReleaseDate(PublicationFacts Facts)
	{
		string? Print = Facts.Single("PrintPublicationDate")?.Value;
		string? Digital = Facts.Single("ElectronicPublicationDate")?.Value;
		string? Release = Print ?? Digital;
		return (Print is null || Digital is null || Print == Digital)
			&& DateOnly.TryParseExact(Release, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly Date)
			? Date : null;
	}

	/// <summary>Converts a known language name or code without inferring the magazine language from the wiki.</summary>
	/// <param name="Value">The authored language name.</param>
	/// <returns>A recognized neutral language code or null.</returns>
	private static string? FindLanguage(string Value) =>
		CultureInfo.GetCultures(CultureTypes.NeutralCultures).FirstOrDefault(Culture => Culture.Name.Length > 0
			&& (Culture.Name.Equals(Value, StringComparison.OrdinalIgnoreCase)
				|| Culture.EnglishName.Equals(Value, StringComparison.OrdinalIgnoreCase)
				|| Culture.NativeName.Equals(Value, StringComparison.OrdinalIgnoreCase)))?.Name;

	/// <summary>Checks the modulo-eleven ISSN checksum, including check digit X.</summary>
	/// <param name="Value">An ISSN in canonical hyphenated form.</param>
	/// <returns>Whether the identifier passes the check-digit calculation.</returns>
	private static bool IsValidIssn(string Value)
	{
		string Digits = Value.Replace("-", string.Empty, StringComparison.Ordinal);
		int Sum = 0;
		for (int i = 0; i < Digits.Length; i++)
		{
			Sum += (Digits[i] == 'X' ? 10 : Digits[i] - '0') * (8 - i);
		}
		return Sum % 11 == 0;
	}

	/// <summary>Recognizes a printed issue identifier and its optional volume.</summary>
	/// <returns>A matcher for numeric, combined and explicitly labelled issue numbers.</returns>
	[GeneratedRegex(@"^(?:(?:vol(?:ume)?\.?\s+)(?<volume>[0-9]+)\s*(?:[,–-]\s*)?)?(?:(?:issue|no\.?|number|№|#)\s*)?(?<issue>[0-9]+(?:\s*[-–/]\s*[0-9]+)?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex IssueNumber();

	/// <summary>Requires both labels before interpreting a second numbering scheme on the same issue.</summary>
	/// <returns>A matcher that captures the volume and its issue, leaving the overall number in the original designation.</returns>
	[GeneratedRegex(@"^№\s*[0-9]+\s+-\s+Vol\.\s+(?<volume>[0-9]+)\s+Issue\s+(?<issue>[0-9]+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex SerialAndVolumeIssue();

	/// <summary>Captures an ISSN without its optional medium label.</summary>
	/// <returns>A matcher for one hyphenated ISSN with an optional parenthetical qualifier.</returns>
	[GeneratedRegex(@"^([0-9]{4}-[0-9]{3}[0-9Xx])(?:\s+\([^()]+\))?$")]
	private static partial Regex Issn();

	/// <summary>Identifies a publisher's trailing range of active years.</summary>
	/// <returns>A matcher for a date suffix outside the publisher's name.</returns>
	[GeneratedRegex(@"\s+\([0-9]{4}(?:[–-](?:[0-9]{4}|present))?\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex PublisherYears();
}
