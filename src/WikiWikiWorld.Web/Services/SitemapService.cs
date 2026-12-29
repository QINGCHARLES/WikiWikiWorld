using System.Runtime.CompilerServices;
using System.Xml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Describes a top-level content section in the HTML and XML sitemaps.
/// </summary>
/// <param name="Slug">The lowercase URL segment identifying the section.</param>
/// <param name="Title">The user-facing heading for the section.</param>
/// <param name="Description">A brief description of the entries in the section.</param>
/// <param name="ArticleType">The backing <see cref="WikiWikiWorld.Data.Models.ArticleType"/>.</param>
/// <param name="IncludeInXml">Whether entries in this section are included in XML sitemaps for search engines.</param>
public sealed record SitemapSectionInfo(
	string Slug,
	string Title,
	string Description,
	ArticleType ArticleType,
	bool IncludeInXml = true);

/// <summary>
/// Represents an initial-character bucket within an HTML sitemap section.
/// </summary>
/// <param name="Slug">The lowercase URL segment for the bucket (<c>a</c>–<c>z</c>, <c>0-9</c>, or <c>other</c>).</param>
/// <param name="Label">The user-facing label for the bucket.</param>
/// <param name="HasEntries">Whether the bucket currently contains at least one entry.</param>
public sealed record SitemapBucketLink(string Slug, string Label, bool HasEntries);

/// <summary>
/// Summarizes one content section on the HTML sitemap hub page.
/// </summary>
/// <param name="Section">The section metadata.</param>
/// <param name="TotalCount">The total number of current entries in this section.</param>
/// <param name="Buckets">The ordered initial-character buckets and their availability.</param>
public sealed record SitemapHubSection(
	SitemapSectionInfo Section,
	int TotalCount,
	IReadOnlyList<SitemapBucketLink> Buckets);

/// <summary>
/// Represents a static utility link displayed on the HTML sitemap hub and, unless excluded, in the XML sitemap.
/// </summary>
/// <param name="Label">The user-facing link text.</param>
/// <param name="Path">The relative path on the current host.</param>
/// <param name="IncludeInXml">Whether search engines are told about it; <see langword="false"/> for pages that are <c>noindex</c> or missing.</param>
public sealed record SitemapStaticLink(string Label, string Path, bool IncludeInXml = true);

/// <summary>
/// Represents a link to another language edition of the current site.
/// </summary>
/// <param name="CultureCode">The culture code.</param>
/// <param name="DisplayName">The localized endonym for the language.</param>
/// <param name="Url">The absolute URL to the language edition.</param>
public sealed record SitemapCultureLink(string CultureCode, string DisplayName, string Url);

/// <summary>
/// Contains the full data needed to render the <c>/info:sitemap</c> hub page.
/// </summary>
/// <param name="StaticLinks">Site-wide utility and policy links.</param>
/// <param name="CultureLinks">Other language editions configured for the current site.</param>
/// <param name="Sections">Content sections with counts and bucket availability.</param>
/// <param name="TotalContentCount">The sum of all content entries across sections.</param>
public sealed record HtmlSitemapHub(
	IReadOnlyList<SitemapStaticLink> StaticLinks,
	IReadOnlyList<SitemapCultureLink> CultureLinks,
	IReadOnlyList<SitemapHubSection> Sections,
	int TotalContentCount);

/// <summary>
/// Represents a single article link within an HTML sitemap section page.
/// </summary>
/// <param name="Title">The plain-text display title.</param>
/// <param name="Path">The canonical site-relative URL path.</param>
public sealed record HtmlSitemapEntry(string Title, string Path);

/// <summary>
/// Contains one paginated slice of entries for an HTML sitemap section or bucket view.
/// </summary>
/// <param name="Section">The resolved section metadata.</param>
/// <param name="ActiveBucket">The active bucket, or <see langword="null"/> when showing all entries in the section.</param>
/// <param name="Buckets">All buckets in the section and whether each has entries.</param>
/// <param name="Entries">The entries on the current page.</param>
/// <param name="PageNumber">The 1-based current page number.</param>
/// <param name="TotalPages">The total number of pages for the current filter (at least 1).</param>
/// <param name="TotalItems">The total number of matching entries for the current filter.</param>
public sealed record HtmlSitemapSectionPage(
	SitemapSectionInfo Section,
	SitemapBucketLink? ActiveBucket,
	IReadOnlyList<SitemapBucketLink> Buckets,
	IReadOnlyList<HtmlSitemapEntry> Entries,
	int PageNumber,
	int TotalPages,
	int TotalItems);

/// <summary>
/// Defines operations for generating scalable XML and HTML sitemaps.
/// </summary>
public interface ISitemapService
{
	/// <summary>
	/// Generates the root XML sitemap (<c>/sitemap.xml</c>): either a single <c>&lt;urlset&gt;</c>
	/// or a <c>&lt;sitemapindex&gt;</c> when total URLs exceed the per-file protocol limit.
	/// </summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The sitemap XML string.</returns>
	Task<string> GenerateSitemapAsync(CancellationToken CancellationToken = default);

	/// <summary>
	/// Generates the static-pages XML <c>&lt;urlset&gt;</c> (<c>/sitemaps/static.xml</c>).
	/// </summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The XML string, or <see langword="null"/> on culture-selector root domains.</returns>
	Task<string?> GenerateStaticSitemapAsync(CancellationToken CancellationToken = default);

	/// <summary>
	/// Generates a chunked XML <c>&lt;urlset&gt;</c> for a specific content section and 1-based page number
	/// (<c>/sitemaps/{section}-{page}.xml</c>).
	/// </summary>
	/// <param name="SectionSlug">The section slug (for example, <c>articles</c>).</param>
	/// <param name="PageNumber">The 1-based chunk number.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The XML string, or <see langword="null"/> when the section or chunk does not exist.</returns>
	Task<string?> GenerateSectionSitemapAsync(string SectionSlug, int PageNumber, CancellationToken CancellationToken = default);

	/// <summary>
	/// Loads the cached hub summary for <c>/info:sitemap</c>.
	/// </summary>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="Culture">The current culture code.</param>
	/// <param name="Scheme">The request scheme.</param>
	/// <param name="Host">The request host name.</param>
	/// <param name="Port">The optional request port.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The HTML sitemap hub data.</returns>
	Task<HtmlSitemapHub> GetHtmlHubAsync(int SiteId, string Culture, string Scheme, string Host, int? Port, CancellationToken CancellationToken = default);

	/// <summary>
	/// Loads one paginated page of entries for <c>/info:sitemap/{section}</c> or <c>/info:sitemap/{section}/{bucket}</c>.
	/// </summary>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="Culture">The current culture code.</param>
	/// <param name="SectionSlug">The section slug.</param>
	/// <param name="BucketSlug">The optional initial bucket slug.</param>
	/// <param name="PageNumber">The 1-based page number.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The section page data, or <see langword="null"/> when the section, bucket, or page number is invalid or out of range.</returns>
	Task<HtmlSitemapSectionPage?> GetHtmlSectionPageAsync(
		int SiteId,
		string Culture,
		string SectionSlug,
		string? BucketSlug,
		int PageNumber,
		CancellationToken CancellationToken = default);
}

/// <summary>
/// Generates index-backed XML sitemaps (with automatic <c>&lt;sitemapindex&gt;</c> chunking)
/// and sectioned, paginated HTML sitemaps.
/// </summary>
public sealed class SitemapService : ISitemapService
{
	/// <summary>
	/// Maximum URLs permitted in a single XML sitemap file per the Sitemaps protocol.
	/// </summary>
	public const int DefaultMaxXmlUrlsPerFile = 50_000;

	/// <summary>
	/// Number of links displayed per HTML sitemap page.
	/// </summary>
	public const int HtmlPageSize = 200;

	private const string SitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

	/// <summary>Google's image sitemap extension, which lets a page's entry name the images on it.</summary>
	private const string ImageNamespace = "http://www.google.com/schemas/sitemap-image/1.1";

	/// <summary>The most images the image sitemap extension allows in one page's entry.</summary>
	private const int MaxImagesPerUrl = 1_000;

	// Saving an article does not evict these caches, so the duration is how long a new article can be missing.
	private static readonly TimeSpan XmlCacheDuration = TimeSpan.FromHours(1);
	private static readonly TimeSpan HtmlCacheDuration = TimeSpan.FromHours(1);

	// Section titles, descriptions and link labels are English translation keys; pages show them through L[...].
	// l10n: "Articles", "Encyclopedia articles and publication entries", "Categories", "Topic and index category pages", "Info Pages", "Reference, guide, and policy pages", "Redirects", "Redirect pages pointing to canonical articles"
	// l10n: "Home", "HTML Sitemap", "Search", "Recent Changes", "Copyright & DMCA", "Terms of Use", "Privacy Policy", "Other"
	private static readonly IReadOnlyList<SitemapSectionInfo> OrderedSections =
	[
		new("articles", "Articles", "Encyclopedia articles and publication entries", ArticleType.Article),
		new("categories", "Categories", "Topic and index category pages", ArticleType.Category),
		new("info", "Info Pages", "Reference, guide, and policy pages", ArticleType.Info),
		new("redirects", "Redirects", "Redirect pages pointing to canonical articles", ArticleType.Redirect, IncludeInXml: false)
	];

	private static readonly IReadOnlyList<SitemapStaticLink> StaticUtilityLinks =
	[
		new("Home", "/"),
		new("HTML Sitemap", "/info:sitemap"),
		new("Search", "/search:", IncludeInXml: false),
		new("Recent Changes", "/firehose:", IncludeInXml: false),
		new("Copyright & DMCA", "/dmca:", IncludeInXml: false),
		// Only sites with a copyright agent have this page, so it is left for search engines to find from the footer.
		new("Terms of Use", "/terms:", IncludeInXml: false),
		new("Privacy Policy", "/privacy-policy:")
	];

	private static readonly IReadOnlyList<(string Slug, string Label)> BucketDefinitions = BuildBucketDefinitions();

	private readonly WikiWikiWorldDbContext Context;
	private readonly SiteResolverService SiteResolver;
	private readonly IMemoryCache MemoryCache;
	private readonly IHttpContextAccessor HttpContextAccessor;
	private readonly SiteConfiguration SiteConfiguration;
	private readonly int MaxXmlUrlsPerFile;

	/// <summary>Uncompressed UTF-8 limit for each sitemap, including its document wrapper.</summary>
	internal const int DefaultMaxXmlSizeBytes = 50 * 1024 * 1024;
	private readonly int MaxXmlSizeBytes;

	/// <summary>
	/// Initializes a new instance of the <see cref="SitemapService"/> class.
	/// </summary>
	/// <param name="Context">The database context.</param>
	/// <param name="SiteResolver">The site resolver service.</param>
	/// <param name="MemoryCache">The memory cache.</param>
	/// <param name="HttpContextAccessor">The HTTP context accessor.</param>
	/// <param name="SiteConfigurationOptions">The configured site definitions.</param>
	public SitemapService(
		WikiWikiWorldDbContext Context,
		SiteResolverService SiteResolver,
		IMemoryCache MemoryCache,
		IHttpContextAccessor HttpContextAccessor,
		IOptions<SiteConfiguration> SiteConfigurationOptions)
		: this(Context, SiteResolver, MemoryCache, HttpContextAccessor, SiteConfigurationOptions, DefaultMaxXmlUrlsPerFile)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="SitemapService"/> class with a custom XML chunk size for testing.
	/// </summary>
	/// <param name="Context">The database context.</param>
	/// <param name="SiteResolver">The site resolver service.</param>
	/// <param name="MemoryCache">The memory cache.</param>
	/// <param name="HttpContextAccessor">The HTTP context accessor.</param>
	/// <param name="SiteConfigurationOptions">The configured site definitions.</param>
	/// <param name="MaxXmlUrlsPerFile">The maximum number of URLs per XML sitemap file.</param>
	/// <param name="MaxXmlSizeBytes">Uncompressed document limit, reduced for byte-boundary tests.</param>
	internal SitemapService(
		WikiWikiWorldDbContext Context,
		SiteResolverService SiteResolver,
		IMemoryCache MemoryCache,
		IHttpContextAccessor HttpContextAccessor,
		IOptions<SiteConfiguration> SiteConfigurationOptions,
		int MaxXmlUrlsPerFile,
		int MaxXmlSizeBytes = DefaultMaxXmlSizeBytes)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(MaxXmlUrlsPerFile, 1);

		this.Context = Context;
		this.SiteResolver = SiteResolver;
		this.MemoryCache = MemoryCache;
		this.HttpContextAccessor = HttpContextAccessor;
		this.SiteConfiguration = SiteConfigurationOptions.Value;
		this.MaxXmlUrlsPerFile = MaxXmlUrlsPerFile;
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxXmlSizeBytes);
		this.MaxXmlSizeBytes = MaxXmlSizeBytes;
	}

	/// <summary>
	/// Resolves section metadata for a route slug.
	/// </summary>
	/// <param name="SectionSlug">The incoming section route slug.</param>
	/// <returns>The matching section metadata, or <see langword="null"/> if unknown.</returns>
	public static SitemapSectionInfo? FindSection(string? SectionSlug)
	{
		if (string.IsNullOrWhiteSpace(SectionSlug))
		{
			return null;
		}

		return OrderedSections.FirstOrDefault(S => S.Slug.Equals(SectionSlug, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Resolves bucket metadata for a route slug.
	/// </summary>
	/// <param name="BucketSlug">The incoming bucket route slug.</param>
	/// <returns>The matching bucket slug and display label, or <see langword="null"/> if unknown.</returns>
	public static (string Slug, string Label)? FindBucket(string? BucketSlug)
	{
		if (string.IsNullOrWhiteSpace(BucketSlug))
		{
			return null;
		}

		foreach ((string Slug, string Label) Bucket in BucketDefinitions)
		{
			if (Bucket.Slug.Equals(BucketSlug, StringComparison.OrdinalIgnoreCase))
			{
				return Bucket;
			}
		}

		return null;
	}

	/// <inheritdoc/>
	public async Task<string> GenerateSitemapAsync(CancellationToken CancellationToken = default)
	{
		string BaseUrl = GetBaseUrl();

		try
		{
			(int SiteId, string Culture, bool IsCultureSelectorRootDomain) = SiteResolver.ResolveSiteAndCultureWithRootCheck();
			if (IsCultureSelectorRootDomain)
			{
				return BuildRootUrlSetXml(BaseUrl);
			}

			string CacheKey = $"Sitemap_Xml_Root_{SiteId}_{Culture}_{BaseUrl}_{MaxXmlUrlsPerFile}_{MaxXmlSizeBytes}";
			// An index can gain a page after a single edit. Replace the previous cache entry
			// rather than retaining an entire XML document for each revision.
			var Edition = await Context.ArticleRevisions.AsNoTracking()
				.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent)
				.GroupBy(r => r.SiteId)
				.Select(g => new { Count = g.Count(), Latest = g.Max(r => r.Id) })
				.SingleOrDefaultAsync(CancellationToken);
			(int Count, int Latest) Version = (Edition?.Count ?? 0, Edition?.Latest ?? 0);
			if (MemoryCache.TryGetValue(CacheKey, out ((int, int) Version, string Xml) Cached) && Cached.Version == Version)
			{
				return Cached.Xml;
			}

			Dictionary<ArticleType, int> CountsByType = await GetArticleCountsByTypeAsync(SiteId, Culture, IncludeNonXmlSections: false, CancellationToken);
			int TotalUrlCount = StaticUtilityLinks.Count(x => x.IncludeInXml) + CountsByType.Values.Sum();
			string? GeneratedXml = TotalUrlCount <= MaxXmlUrlsPerFile
				? await BuildSingleUrlSetXmlAsync(SiteId, Culture, BaseUrl, CancellationToken)
				: null;
			if (GeneratedXml is null)
			{
				Dictionary<ArticleType, int> Pages = [];
				foreach (SitemapSectionInfo Section in OrderedSections.Where(x => x.IncludeInXml && CountsByType.ContainsKey(x.ArticleType)))
				{
					int Count = 0;
					await foreach (string _ in SectionDocumentsAsync(SiteId, Culture, BaseUrl, Section.ArticleType, CancellationToken))
					{
						Count++;
					}

					Pages.Add(Section.ArticleType, Count);
				}

				GeneratedXml = BuildSitemapIndexXml(BaseUrl, Pages);
			}

			MemoryCache.Set(CacheKey, (Version, GeneratedXml), new MemoryCacheEntryOptions
			{
				AbsoluteExpirationRelativeToNow = XmlCacheDuration,
				Priority = CacheItemPriority.Normal
			});

			return GeneratedXml;
		}
		catch (InvalidOperationException)
		{
			return BuildRootUrlSetXml(BaseUrl);
		}
	}

	/// <inheritdoc/>
	public Task<string?> GenerateStaticSitemapAsync(CancellationToken CancellationToken = default)
	{
		CancellationToken.ThrowIfCancellationRequested();
		string BaseUrl = GetBaseUrl();

		try
		{
			(int SiteId, string Culture, bool IsCultureSelectorRootDomain) = SiteResolver.ResolveSiteAndCultureWithRootCheck();
			if (IsCultureSelectorRootDomain)
			{
				return Task.FromResult<string?>(null);
			}

			string CacheKey = $"Sitemap_Xml_Static_{SiteId}_{Culture}_{BaseUrl}";
			if (MemoryCache.TryGetValue(CacheKey, out string? CachedXml) && CachedXml is not null)
			{
				return Task.FromResult<string?>(CachedXml);
			}

			string GeneratedXml = BuildStaticUrlSetXml(BaseUrl);
			MemoryCache.Set(CacheKey, GeneratedXml, new MemoryCacheEntryOptions
			{
				AbsoluteExpirationRelativeToNow = XmlCacheDuration,
				Priority = CacheItemPriority.Normal
			});

			return Task.FromResult<string?>(GeneratedXml);
		}
		catch (InvalidOperationException)
		{
			return Task.FromResult<string?>(null);
		}
	}

	/// <inheritdoc/>
	public async Task<string?> GenerateSectionSitemapAsync(string SectionSlug, int PageNumber, CancellationToken CancellationToken = default)
	{
		SitemapSectionInfo? Section = FindSection(SectionSlug);
		if (Section is null || !Section.IncludeInXml || PageNumber < 1)
		{
			return null;
		}

		string BaseUrl = GetBaseUrl();

		try
		{
			(int SiteId, string Culture, bool IsCultureSelectorRootDomain) = SiteResolver.ResolveSiteAndCultureWithRootCheck();
			if (IsCultureSelectorRootDomain)
			{
				return null;
			}

			// Every page needs at least one entry. Reject impossible page numbers before
			// loading image references or serializing earlier documents.
			if (PageNumber > 1 && PageNumber > await Context.ArticleRevisions.CountAsync(
				r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == Section.ArticleType, CancellationToken))
			{
				return null;
			}

			await foreach (string Document in SectionDocumentsAsync(SiteId, Culture, BaseUrl, Section.ArticleType, CancellationToken))
			{
				if (--PageNumber == 0)
					return Document;
			}

			return null;
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	/// <inheritdoc/>
	public async Task<HtmlSitemapHub> GetHtmlHubAsync(
		int SiteId,
		string Culture,
		string Scheme,
		string Host,
		int? Port,
		CancellationToken CancellationToken = default)
	{
		IReadOnlyList<SitemapHubSection> Sections = await GetCachedHubSectionsAsync(SiteId, Culture, CancellationToken);
		IReadOnlyList<SitemapCultureLink> CultureLinks = BuildCultureLinks(SiteId, Culture, Scheme, Host, Port);
		int TotalContentCount = Sections.Sum(S => S.TotalCount);

		return new HtmlSitemapHub(StaticUtilityLinks, CultureLinks, Sections, TotalContentCount);
	}

	/// <inheritdoc/>
	public async Task<HtmlSitemapSectionPage?> GetHtmlSectionPageAsync(
		int SiteId,
		string Culture,
		string SectionSlug,
		string? BucketSlug,
		int PageNumber,
		CancellationToken CancellationToken = default)
	{
		SitemapSectionInfo? Section = FindSection(SectionSlug);
		if (Section is null || PageNumber < 1)
		{
			return null;
		}

		SitemapBucketLink? ActiveBucket = null;
		string? NormalizedBucket = null;

		if (!string.IsNullOrWhiteSpace(BucketSlug))
		{
			(string Slug, string Label)? MatchedBucket = FindBucket(BucketSlug);
			if (MatchedBucket is null)
			{
				return null;
			}

			NormalizedBucket = MatchedBucket.Value.Slug;
		}

		IReadOnlyList<SitemapHubSection> HubSections = await GetCachedHubSectionsAsync(SiteId, Culture, CancellationToken);
		IReadOnlyList<SitemapBucketLink> SectionBuckets = HubSections
			.FirstOrDefault(S => S.Section.ArticleType == Section.ArticleType)?.Buckets
			?? BuildEmptyBuckets();

		if (NormalizedBucket is not null)
		{
			ActiveBucket = SectionBuckets.First(B => B.Slug == NormalizedBucket);
		}

		IQueryable<ArticleRevision> FilteredQuery = ApplyBucketFilter(
			Context.ArticleRevisions
				.AsNoTracking()
				.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == Section.ArticleType),
			NormalizedBucket);

		int TotalItems = await FilteredQuery.CountAsync(CancellationToken);
		int TotalPages = Math.Max(1, (TotalItems + HtmlPageSize - 1) / HtmlPageSize);
		if (PageNumber > TotalPages)
		{
			return null;
		}

		List<HtmlRawProjection> RawEntries = TotalItems == 0
			? []
			: await FilteredQuery
				.OrderBy(r => EF.Functions.Collate(r.Title, "NOCASE"))
				.ThenBy(r => r.Id)
				.Skip((PageNumber - 1) * HtmlPageSize)
				.Take(HtmlPageSize)
				.Select(r => new HtmlRawProjection(r.UrlSlug, r.Title, r.Type))
				.ToListAsync(CancellationToken);

		List<HtmlSitemapEntry> Entries =
		[
			.. RawEntries.Select(Entry => new HtmlSitemapEntry(
				Entry.Title,
				ArticleUrlHelper.BuildArticlePath(Entry.UrlSlug, Entry.Type)))
		];

		return new HtmlSitemapSectionPage(
			Section,
			ActiveBucket,
			SectionBuckets,
			Entries,
			PageNumber,
			TotalPages,
			TotalItems);
	}

	/// <summary>
	/// Queries and caches section counts and per-bucket existence flags for a site and culture.
	/// </summary>
	/// <param name="SiteId">The site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>Ordered section summaries.</returns>
	private async Task<IReadOnlyList<SitemapHubSection>> GetCachedHubSectionsAsync(int SiteId, string Culture, CancellationToken CancellationToken)
	{
		string CacheKey = $"Sitemap_Html_Hub_{SiteId}_{Culture}";
		if (MemoryCache.TryGetValue(CacheKey, out IReadOnlyList<SitemapHubSection>? CachedSections) && CachedSections is not null)
		{
			return CachedSections;
		}

		Dictionary<ArticleType, int> CountsByType = await GetArticleCountsByTypeAsync(SiteId, Culture, IncludeNonXmlSections: true, CancellationToken);
		List<SitemapHubSection> Sections = new(OrderedSections.Count);

		foreach (SitemapSectionInfo Section in OrderedSections)
		{
			int Count = CountsByType.GetValueOrDefault(Section.ArticleType, 0);
			IReadOnlyList<SitemapBucketLink> Buckets = Count > 0
				? await ProbeBucketsAsync(SiteId, Culture, Section.ArticleType, CancellationToken)
				: BuildEmptyBuckets();

			Sections.Add(new SitemapHubSection(Section, Count, Buckets));
		}

		IReadOnlyList<SitemapHubSection> ReadonlySections = Sections.AsReadOnly();
		MemoryCache.Set(CacheKey, ReadonlySections, new MemoryCacheEntryOptions
		{
			AbsoluteExpirationRelativeToNow = HtmlCacheDuration,
			Priority = CacheItemPriority.Normal
		});

		return ReadonlySections;
	}

	/// <summary>
	/// Probes each initial-character bucket using index-backed <c>ANY</c> seeks on <c>IX_ArticleRevisions_Sitemap_Html</c>.
	/// </summary>
	/// <param name="SiteId">The site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="Type">The article type.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The bucket list with existence flags.</returns>
	private async Task<IReadOnlyList<SitemapBucketLink>> ProbeBucketsAsync(
		int SiteId,
		string Culture,
		ArticleType Type,
		CancellationToken CancellationToken)
	{
		IQueryable<ArticleRevision> BaseQuery = Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == Type);

		List<SitemapBucketLink> Results = new(BucketDefinitions.Count);
		foreach ((string Slug, string Label) Bucket in BucketDefinitions)
		{
			bool HasEntries = await ApplyBucketFilter(BaseQuery, Bucket.Slug).AnyAsync(CancellationToken);
			Results.Add(new SitemapBucketLink(Bucket.Slug, Bucket.Label, HasEntries));
		}

		return Results.AsReadOnly();
	}

	/// <summary>
	/// Counts current indexable articles grouped by <see cref="ArticleType"/> using <c>IX_ArticleRevisions_Sitemap_Xml</c>.
	/// </summary>
	/// <param name="SiteId">The site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="IncludeNonXmlSections">Whether sections excluded from XML sitemaps (such as redirects) are included in the counts.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>Counts keyed by <see cref="ArticleType"/>.</returns>
	private async Task<Dictionary<ArticleType, int>> GetArticleCountsByTypeAsync(
		int SiteId,
		string Culture,
		bool IncludeNonXmlSections,
		CancellationToken CancellationToken)
	{
		IQueryable<ArticleRevision> Query = Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type != ArticleType.User && r.Type != ArticleType.File);

		if (!IncludeNonXmlSections)
		{
			Query = Query.Where(r => r.Type != ArticleType.Redirect
				&& !(r.Type == ArticleType.Category && MaintenanceCategories.Slugs.Contains(r.UrlSlug)));
		}

		var Rows = await Query
			.GroupBy(r => r.Type)
			.Select(g => new { Type = g.Key, Count = g.Count() })
			.ToListAsync(CancellationToken);

		return Rows.ToDictionary(R => R.Type, R => R.Count);
	}

	/// <summary>
	/// Attempts a single XML <c>&lt;urlset&gt;</c> containing static utility links and all current indexable articles (excluding user, file, redirect, and maintenance category pages).
	/// </summary>
	/// <param name="SiteId">The site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="BaseUrl">The scheme and host prefix.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The document or null when an index is required.</returns>
	private async Task<string?> BuildSingleUrlSetXmlAsync(int SiteId, string Culture, string BaseUrl, CancellationToken CancellationToken)
	{
		List<XmlArticleProjection> Entries = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId
				&& r.Culture == Culture
				&& r.IsCurrent
				&& r.Type != ArticleType.User
				&& r.Type != ArticleType.File
				&& r.Type != ArticleType.Redirect
				&& !(r.Type == ArticleType.Category && MaintenanceCategories.Slugs.Contains(r.UrlSlug)))
			.OrderBy(r => r.Id)
			.Select(r => new XmlArticleProjection(r.Id, r.UrlSlug, r.Type, r.DateCreated))
			.ToListAsync(CancellationToken);
		ILookup<int, string> CoverUrls = await LoadCoverUrlsAsync(SiteId, Culture, Range: null, CancellationToken);

		if (Entries.Count + StaticUtilityLinks.Count(x => x.IncludeInXml) > MaxXmlUrlsPerFile)
			return null;

		(string Xml, int Consumed) = WritePage(BaseUrl, Entries, CoverUrls, 0, IncludeStatic: true);
		return Consumed == Entries.Count ? Xml : null;
	}

	/// <summary>
	/// Reads current revisions in ID order. Both the index and section handlers use the same
	/// page breaks so a large set of covers cannot push a URL out of the index.
	/// </summary>
	/// <param name="SiteId">Site owning the edition.</param>
	/// <param name="Culture">Edition language.</param>
	/// <param name="BaseUrl">Public origin used in the serialized locations.</param>
	/// <param name="Type">Section to enumerate.</param>
	/// <param name="CancellationToken">Request cancellation.</param>
	/// <returns>Complete XML documents in section page order.</returns>
	private async IAsyncEnumerable<string> SectionDocumentsAsync(int SiteId, string Culture, string BaseUrl,
		ArticleType Type, [EnumeratorCancellation] CancellationToken CancellationToken)
	{
		int LastId = 0;
		while (true)
		{
			List<XmlArticleProjection> Items = await Context.ArticleRevisions.AsNoTracking()
				.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == Type && r.Id > LastId
					&& !(r.Type == ArticleType.Category && MaintenanceCategories.Slugs.Contains(r.UrlSlug)))
				.OrderBy(r => r.Id)
				.Take(MaxXmlUrlsPerFile)
				.Select(r => new XmlArticleProjection(r.Id, r.UrlSlug, r.Type, r.DateCreated))
				.ToListAsync(CancellationToken);
			if (Items.Count == 0)
				yield break;

			LastId = Items[^1].Id;
			ILookup<int, string> Covers = Type == ArticleType.Article
				? await LoadCoverUrlsAsync(SiteId, Culture, new(Items[0].Id, LastId), CancellationToken)
				: Array.Empty<string>().ToLookup(_ => 0);
			int Start = 0;
			while (Start < Items.Count)
			{
				CancellationToken.ThrowIfCancellationRequested();
				(string Xml, int Consumed) = WritePage(BaseUrl, Items, Covers, Start, IncludeStatic: false);
				Start += Consumed;
				yield return Xml;
			}

			if (Items.Count < MaxXmlUrlsPerFile)
				yield break;
		}
	}

	/// <summary>
	/// Loads the covers that current articles show in a <c>{{CoverCarousel}}</c>, so image search can find each one from
	/// its issue's sitemap entry. Covers in a publication's grid are left out: each belongs to its own issue's entry.
	/// </summary>
	/// <param name="SiteId">The site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="Range">The revisions in one sitemap chunk, or <see langword="null"/> for the whole edition.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>Site-relative URLs of the original images by article revision ID; covers with no current image are absent.</returns>
	private async Task<ILookup<int, string>> LoadCoverUrlsAsync(int SiteId, string Culture, XmlChunkBoundary? Range, CancellationToken CancellationToken)
	{
		IQueryable<ArticleRevision> Articles = Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == ArticleType.Article);
		if (Range is not null)
		{
			Articles = Articles.Where(r => r.Id >= Range.StartIdInclusive && r.Id <= Range.EndIdInclusive);
		}

		var References = await Articles
			.SelectMany(r => r.References, (r, Reference) => new { r.Id, Reference.Kind, Reference.TargetSlug })
			.Where(x => x.Kind == ArticleReferenceKind.CoverCarousel)
			.Select(x => new { x.Id, x.TargetSlug })
			.ToListAsync(CancellationToken);
		if (References.Count == 0)
		{
			return Array.Empty<string>().ToLookup(_ => 0);
		}

		// Joined in memory: every file article in the edition is read once, rather than looked up once per cover.
		var Files = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == ArticleType.File && r.CanonicalFileId != null)
			.Join(Context.FileRevisions.Where(f => f.IsCurrent == true && f.Type == FileType.Image2D),
				r => r.CanonicalFileId, f => (Guid?)f.CanonicalFileId,
				(r, f) => new { r.UrlSlug, f.CanonicalFileId, f.Id, f.Filename })
			.ToListAsync(CancellationToken);
		Dictionary<string, string> UrlsBySlug = [with(StringComparer.OrdinalIgnoreCase)];
		foreach (var File in Files)
		{
			UrlsBySlug[File.UrlSlug] = ImageUrlHelper.BuildImageUrl(SiteId, File.CanonicalFileId, File.Id, File.Filename);
		}

		return References
			.Where(x => UrlsBySlug.ContainsKey(x.TargetSlug))
			.ToLookup(x => x.Id, x => UrlsBySlug[x.TargetSlug]);
	}

	/// <summary>
	/// Builds a <c>&lt;sitemapindex&gt;</c> pointing to <c>/sitemaps/static.xml</c> and per-section chunk files.
	/// </summary>
	/// <param name="BaseUrl">The scheme and host prefix.</param>
	/// <param name="Pages">Number of complete XML documents per section.</param>
	/// <returns>The serialized XML sitemap index document.</returns>
	private static string BuildSitemapIndexXml(string BaseUrl, IReadOnlyDictionary<ArticleType, int> Pages)
	{
		return WriteXml((Writer, _) =>
		{
			Writer.WriteStartElement("sitemapindex", SitemapNamespace);
			WriteSitemapLocElement(Writer, $"{BaseUrl}/sitemaps/static.xml");

			foreach (SitemapSectionInfo Section in OrderedSections)
			{
				int ChunkCount = Pages.GetValueOrDefault(Section.ArticleType);
				for (int Chunk = 1; Chunk <= ChunkCount; Chunk++)
				{
					WriteSitemapLocElement(Writer, $"{BaseUrl}/sitemaps/{Section.Slug}-{Chunk.ToString(CultureInfo.InvariantCulture)}.xml");
				}
			}

			Writer.WriteEndElement();
		});
	}

	/// <summary>
	/// Builds the minimal XML <c>&lt;urlset&gt;</c> for culture-selector root domains.
	/// </summary>
	/// <param name="BaseUrl">The base URL.</param>
	/// <returns>The serialized XML document.</returns>
	private static string BuildRootUrlSetXml(string BaseUrl)
	{
		return WriteXml((Writer, _) =>
		{
			Writer.WriteStartElement("urlset", SitemapNamespace);
			WriteStaticUrlElement(Writer, BaseUrl, "/");
			Writer.WriteEndElement();
		});
	}

	/// <summary>
	/// Builds the XML <c>&lt;urlset&gt;</c> for static utility routes.
	/// </summary>
	/// <param name="BaseUrl">The base URL.</param>
	/// <returns>The serialized XML document.</returns>
	private static string BuildStaticUrlSetXml(string BaseUrl)
	{
		return WriteXml((Writer, _) =>
		{
			Writer.WriteStartElement("urlset", SitemapNamespace);
			foreach (SitemapStaticLink StaticLink in StaticUtilityLinks.Where(Link => Link.IncludeInXml))
			{
				WriteStaticUrlElement(Writer, BaseUrl, StaticLink.Path);
			}

			Writer.WriteEndElement();
		});
	}

	/// <summary>
	/// Writes whole URL elements, measuring the actual escaped UTF-8 output including images.
	/// </summary>
	/// <param name="BaseUrl">The public origin.</param>
	/// <param name="Entries">Revision batch in ID order.</param>
	/// <param name="CoverUrls">Images indexed by revision ID.</param>
	/// <param name="Start">First unconsumed entry in this batch.</param>
	/// <param name="IncludeStatic">Whether this is a single-document root candidate.</param>
	/// <returns>The document and number of article entries included.</returns>
	/// <exception cref="InvalidDataException">A single URL cannot fit in its own document.</exception>
	private (string Xml, int Consumed) WritePage(string BaseUrl, IReadOnlyList<XmlArticleProjection> Entries,
		ILookup<int, string> CoverUrls, int Start, bool IncludeStatic)
	{
		int Consumed = 0;
		string Xml = WriteXml((Writer, Buffer) =>
		{
			WriteUrlSetStart(Writer);
			if (IncludeStatic)
			{
				foreach (SitemapStaticLink Link in StaticUtilityLinks.Where(x => x.IncludeInXml))
				{
					WriteStaticUrlElement(Writer, BaseUrl, Link.Path);
				}
			}

			Writer.Flush();
			for (int i = Start; i < Entries.Count; i++)
			{
				long Before = Buffer.Position;
				XmlArticleProjection Entry = Entries[i];
				WriteArticleUrlElement(Writer, BaseUrl, Entry, CoverUrls[Entry.Id]);
				Writer.Flush();
				if (Buffer.Length + "</urlset>"u8.Length > MaxXmlSizeBytes)
				{
					if (Consumed == 0 && !IncludeStatic)
					{
						throw new InvalidDataException("A single sitemap entry exceeds the document size limit.");
					}

					// The writer is back at the parent after the complete child. Remove only
					// that child and start the next document with the same revision.
					Buffer.SetLength(Before);
					break;
				}

				Consumed++;
			}

			Writer.WriteEndElement();
		});
		return (Xml, Consumed);
	}

	/// <summary>
	/// Applies an optional initial-character bucket range filter using <c>COLLATE NOCASE</c> index bounds.
	/// </summary>
	/// <param name="Query">The base query.</param>
	/// <param name="BucketSlug">The normalized bucket slug, or <see langword="null"/>.</param>
	/// <returns>The filtered query.</returns>
	internal static IQueryable<ArticleRevision> ApplyBucketFilter(IQueryable<ArticleRevision> Query, string? BucketSlug)
	{
		if (string.IsNullOrEmpty(BucketSlug))
		{
			return Query;
		}

		if (BucketSlug == "0-9")
		{
			return Query.Where(r =>
				string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), "0") >= 0
				&& string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), ":") < 0);
		}

		if (BucketSlug == "other")
		{
			return Query.Where(r =>
				string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), "0") < 0
				|| (string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), ":") >= 0
					&& string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), "a") < 0)
				|| string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), "{") >= 0);
		}

		char Letter = char.ToLowerInvariant(BucketSlug[0]);
		string RangeStart = Letter.ToString();
		string RangeEnd = ((char)(Letter + 1)).ToString();

		return Query.Where(r =>
			string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), RangeStart) >= 0
			&& string.Compare(EF.Functions.Collate(r.Title, "NOCASE"), RangeEnd) < 0);
	}

	/// <summary>
	/// Builds links to the site's other language editions for the HTML sitemap hub.
	/// </summary>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="CurrentCulture">The current culture code.</param>
	/// <param name="Scheme">The request scheme.</param>
	/// <param name="Host">The request host name.</param>
	/// <param name="Port">The optional request port.</param>
	/// <returns>Ordered language links excluding the current culture.</returns>
	private IReadOnlyList<SitemapCultureLink> BuildCultureLinks(int SiteId, string CurrentCulture, string Scheme, string Host, int? Port)
	{
		SiteInfo? Site = SiteConfiguration.Sites.FirstOrDefault(S => S.SiteId == SiteId);
		if (Site is null || Site.Domains.Count == 0)
		{
			return [];
		}

		try
		{
			string RootDomain = SiteCultureHelper.GetRootDomain(Site, Host);
			return
			[
				.. SiteCultureHelper.GetCultures(Site, RootDomain)
					.Where(Code => !Code.Equals(CurrentCulture, StringComparison.OrdinalIgnoreCase))
					.Select(Code => new SitemapCultureLink(
						Code,
						SiteCultureHelper.GetDisplayName(Code),
						$"{SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Scheme, Port, Code)}/info:sitemap"))
					.OrderBy(Link => Link.DisplayName, StringComparer.OrdinalIgnoreCase)
			];
		}
		catch (InvalidOperationException)
		{
			return [];
		}
	}

	/// <summary>
	/// Gets the scheme and host prefix from the current HTTP context.
	/// </summary>
	/// <returns>The base URL without a trailing slash.</returns>
	/// <exception cref="InvalidOperationException">Thrown when HTTP context is not available.</exception>
	private string GetBaseUrl()
	{
		HttpContext? Context = HttpContextAccessor.HttpContext;
		if (Context is null)
		{
			throw new InvalidOperationException("HTTP context is not available for sitemap generation.");
		}

		HttpRequest Request = Context.Request;
		return $"{Request.Scheme}://{Request.Host}";
	}

	/// <summary>
	/// Writes a UTF-8 XML document string using a low-allocation <see cref="XmlWriter"/>.
	/// </summary>
	/// <param name="WriteBody">Callback emitting the root element and children.</param>
	/// <returns>The serialized XML document.</returns>
	private static string WriteXml(Action<XmlWriter, MemoryStream> WriteBody)
	{
		using MemoryStream Buffer = new();
		XmlWriterSettings Settings = new()
		{
			Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
			Indent = false,
			OmitXmlDeclaration = false
		};

		using (XmlWriter Writer = XmlWriter.Create(Buffer, Settings))
		{
			Writer.WriteStartDocument();
			WriteBody(Writer, Buffer);
			Writer.WriteEndDocument();
		}

		return Encoding.UTF8.GetString(Buffer.GetBuffer(), 0, (int)Buffer.Length);
	}

	/// <summary>
	/// Writes a single <c>&lt;sitemap&gt;&lt;loc&gt;...&lt;/loc&gt;&lt;/sitemap&gt;</c> element.
	/// </summary>
	/// <param name="Writer">The XML writer.</param>
	/// <param name="Location">The absolute chunk sitemap URL.</param>
	private static void WriteSitemapLocElement(XmlWriter Writer, string Location)
	{
		Writer.WriteStartElement("sitemap", SitemapNamespace);
		Writer.WriteElementString("loc", SitemapNamespace, Location);
		Writer.WriteEndElement();
	}

	/// <summary>
	/// Writes a <c>&lt;url&gt;</c> element for a static utility path without a <c>lastmod</c> timestamp.
	/// </summary>
	/// <param name="Writer">The XML writer.</param>
	/// <param name="BaseUrl">The base URL.</param>
	/// <param name="Path">The relative path.</param>
	private static void WriteStaticUrlElement(XmlWriter Writer, string BaseUrl, string Path)
	{
		Writer.WriteStartElement("url", SitemapNamespace);
		Writer.WriteElementString("loc", SitemapNamespace, $"{BaseUrl}{Path}");
		Writer.WriteEndElement();
	}

	/// <summary>
	/// Opens a <c>&lt;urlset&gt;</c> that declares the image extension once, rather than on every image element.
	/// </summary>
	/// <param name="Writer">The XML writer.</param>
	private static void WriteUrlSetStart(XmlWriter Writer)
	{
		Writer.WriteStartElement("urlset", SitemapNamespace);
		Writer.WriteAttributeString("xmlns", "image", null, ImageNamespace);
	}

	/// <summary>
	/// Writes a <c>&lt;url&gt;</c> element with <c>loc</c>, ISO-8601 <c>lastmod</c> and any covers for an article entry.
	/// </summary>
	/// <param name="Writer">The XML writer.</param>
	/// <param name="BaseUrl">The base URL.</param>
	/// <param name="Entry">The projected article entry.</param>
	/// <param name="CoverUrls">Site-relative URLs of the covers the article shows; empty when it has none.</param>
	private static void WriteArticleUrlElement(XmlWriter Writer, string BaseUrl, XmlArticleProjection Entry, IEnumerable<string> CoverUrls)
	{
		Writer.WriteStartElement("url", SitemapNamespace);
		Writer.WriteElementString("loc", SitemapNamespace, $"{BaseUrl}{ArticleUrlHelper.BuildArticlePath(Entry.UrlSlug, Entry.Type)}");
		Writer.WriteElementString("lastmod", SitemapNamespace, Entry.DateCreated.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));
		foreach (string CoverUrl in CoverUrls.Distinct(StringComparer.Ordinal).Take(MaxImagesPerUrl))
		{
			Writer.WriteStartElement("image", "image", ImageNamespace);
			Writer.WriteElementString("image", "loc", ImageNamespace, $"{BaseUrl}{CoverUrl}");
			Writer.WriteEndElement();
		}

		Writer.WriteEndElement();
	}

	/// <summary>
	/// Builds the ordered static bucket list (<c>a</c>–<c>z</c>, <c>0-9</c>, <c>other</c>).
	/// </summary>
	/// <returns>All bucket definitions.</returns>
	private static IReadOnlyList<(string Slug, string Label)> BuildBucketDefinitions()
	{
		List<(string Slug, string Label)> Buckets = new(28);
		for (char Letter = 'a'; Letter <= 'z'; Letter++)
		{
			Buckets.Add((Letter.ToString(), char.ToUpperInvariant(Letter).ToString()));
		}

		Buckets.Add(("0-9", "0–9"));
		Buckets.Add(("other", "Other"));
		return Buckets.AsReadOnly();
	}

	/// <summary>
	/// Builds an empty bucket list with <see cref="SitemapBucketLink.HasEntries"/> set to <see langword="false"/>.
	/// </summary>
	/// <returns>The empty bucket links.</returns>
	private static IReadOnlyList<SitemapBucketLink> BuildEmptyBuckets() =>
		[.. BucketDefinitions.Select(B => new SitemapBucketLink(B.Slug, B.Label, false))];

	/// <summary>
	/// Lightweight SQL projection for XML sitemap entries.
	/// </summary>
	/// <param name="Id">The current revision's ID, which its cover references are stored under.</param>
	/// <param name="UrlSlug">The article URL slug.</param>
	/// <param name="Type">The article type.</param>
	/// <param name="DateCreated">The creation/last-updated timestamp.</param>
	private sealed record XmlArticleProjection(int Id, string UrlSlug, ArticleType Type, DateTimeOffset DateCreated);

	/// <summary>
	/// Lightweight SQL projection for HTML sitemap entries.
	/// </summary>
	/// <param name="UrlSlug">The article URL slug.</param>
	/// <param name="Title">The canonical title, listed as-is; display titles are only for the article header.</param>
	/// <param name="Type">The article type.</param>
	private sealed record HtmlRawProjection(string UrlSlug, string Title, ArticleType Type);

	/// <summary>
	/// Inclusive <c>Id</c> bounds for one XML chunk file.
	/// </summary>
	/// <param name="StartIdInclusive">The first revision ID in the chunk.</param>
	/// <param name="EndIdInclusive">The last revision ID in the chunk.</param>
	private sealed record XmlChunkBoundary(int StartIdInclusive, int EndIdInclusive);
}
