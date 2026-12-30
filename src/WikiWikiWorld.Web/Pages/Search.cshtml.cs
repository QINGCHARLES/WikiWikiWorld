namespace WikiWikiWorld.Web.Pages;

/// <summary>
/// Page model for the full search results page and the header typeahead's suggestion fragment.
/// </summary>
/// <param name="Context">The database context, for the covers of downloadable issues.</param>
/// <param name="SearchService">Runs the ranked article search.</param>
/// <param name="DownloadCatalogue">Lists the articles that offer a download.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class SearchModel(
	WikiWikiWorldDbContext Context,
	ArticleSearchService SearchService,
	DownloadCatalogue DownloadCatalogue,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>The results listed on one page.</summary>
	private const int ResultsPerPage = 50;

	/// <summary>The covers shown on one page with the downloads filter on; fills rows of two, three, four and six.</summary>
	private const int DownloadsPerPage = 24;

	/// <summary>The downloadable issues the typeahead shows above its other suggestions.</summary>
	private const int SuggestedDownloads = 3;

	/// <summary>The other suggestions shown when there are downloads above them.</summary>
	private const int SuggestionsBelowDownloads = 5;

	private IReadOnlyDictionary<string, DownloadableArticle> Catalogue = new Dictionary<string, DownloadableArticle>();

	/// <summary>
	/// Gets or sets the search query, bound from the lowercase <c>q</c> query-string parameter.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string? Q { get; set; }

	/// <summary>
	/// Gets the results to list: title matches first, then body matches. Empty on the results page while
	/// <see cref="DownloadsOnly"/> is on.
	/// </summary>
	public IReadOnlyList<ArticleSearchResult> SearchResults { get; private set; } = [];

	/// <summary>Gets the matching articles with a download: this page's, or the typeahead's first few.</summary>
	public IReadOnlyList<DownloadSearchResult> Downloads { get; private set; } = [];

	/// <summary>Gets how many matching articles have a download, on every page of results.</summary>
	public int DownloadCount { get; private set; }

	/// <summary>Gets how many results the current list has, on every page.</summary>
	public int ResultCount { get; private set; }

	/// <summary>Gets whether only articles with a download are listed (query <c>downloads=1</c>, as on the home page).</summary>
	public bool DownloadsOnly { get; private set; }

	/// <summary>Gets the page of results shown, from 1.</summary>
	public int PageNumber { get; private set; } = 1;

	/// <summary>Gets the number of pages; 1 when everything fits.</summary>
	public int PageCount { get; private set; } = 1;

	/// <summary>Gets the covers of this page's <see cref="Downloads"/> by file slug.</summary>
	public IReadOnlyDictionary<string, CoverImage> Covers { get; private set; } = new Dictionary<string, CoverImage>();

	/// <summary>
	/// Runs the full search for one page of results. A short first page gives the exact total without a second scan.
	/// </summary>
	/// <param name="Downloads">When <c>1</c> or <c>true</c> (query <c>downloads</c>), lists only articles with a download.</param>
	/// <param name="PageNumber">The page of results (query <c>pagenumber</c>); out-of-range values show the nearest page.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>A task that completes when the results are loaded.</returns>
	public async Task OnGetAsync(string? Downloads, int PageNumber, CancellationToken CancellationToken)
	{
		// Every search has its own address, so indexing them would give search engines endless thin pages.
		AllowSearchEngineIndexingOfPage = false;
		DownloadsOnly = IndexModel.IsTruthyQueryFlag(Downloads);
		if (string.IsNullOrWhiteSpace(Q))
		{
			return;
		}

		Catalogue = await DownloadCatalogue.GetAsync(SiteId, Culture, CancellationToken);
		IReadOnlyList<DownloadSearchResult> AllDownloads = ArticleSearchService.SearchDownloads(Q, Catalogue.Values);
		DownloadCount = AllDownloads.Count;
		IReadOnlyList<ArticleSearchResult>? FirstPage = null;
		if (!DownloadsOnly && PageNumber <= 1)
		{
			FirstPage = await SearchService.SearchAsync(Q, CancellationToken, Take: ResultsPerPage);
			if (FirstPage.Count < ResultsPerPage)
			{
				SearchResults = FirstPage;
				ResultCount = FirstPage.Count;
				return;
			}
		}

		ResultCount = DownloadsOnly ? DownloadCount : await SearchService.CountAsync(Q, CancellationToken);
		int PageSize = DownloadsOnly ? DownloadsPerPage : ResultsPerPage;
		PageCount = Math.Max(1, (ResultCount + PageSize - 1) / PageSize);
		this.PageNumber = Math.Clamp(PageNumber, 1, PageCount);
		int Skip = (this.PageNumber - 1) * PageSize;
		if (!DownloadsOnly)
		{
			SearchResults = FirstPage ?? await SearchService.SearchAsync(Q, CancellationToken, Skip, PageSize);
			return;
		}

		this.Downloads = [.. AllDownloads.Skip(Skip).Take(PageSize)];
		Covers = await CoverImageLookup.LoadAsync(
			Context, SiteId, Culture, [.. this.Downloads.Select(d => d.Article.CoverSlug).OfType<string>()], CancellationToken);
	}

	/// <summary>
	/// Returns the typeahead fragment (<c>#search-suggestions</c>) for Datastar to patch into the header: issues with a
	/// download first, then the other suggestions without repeating them.
	/// </summary>
	/// <param name="CancellationToken">A cancellation token, cancelled when the reader types again.</param>
	/// <returns>The <c>_SearchSuggestions</c> partial; it renders empty for queries shorter than two characters.</returns>
	public async Task<PartialViewResult> OnGetSuggestionsAsync(CancellationToken CancellationToken)
	{
		Catalogue = await DownloadCatalogue.GetAsync(SiteId, Culture, CancellationToken);
		IReadOnlyList<DownloadSearchResult> AllDownloads = ArticleSearchService.SearchDownloads(Q, Catalogue.Values);
		DownloadCount = AllDownloads.Count;
		SearchResults = await SearchService.SuggestAsync(Q, CancellationToken);
		// Issues that only mention the query must not come before a magazine of that name ("wired"), so they lead
		// only when no title matches at all.
		bool HasTitleMatch = SearchResults.Any(r => r.IsTitleMatch);
		Downloads = [.. AllDownloads.Where(d => d.Snippet is null || !HasTitleMatch).Take(SuggestedDownloads)];
		if (Downloads.Count > 0)
		{
			SearchResults = [.. SearchResults
				.Where(r => r.Type != ArticleType.Article || !Downloads.Any(d => d.Article.UrlSlug == r.UrlSlug))
				.Take(SuggestionsBelowDownloads)];
		}

		return Partial("_SearchSuggestions", this);
	}

	/// <summary>Names the formats a result can be downloaded in.</summary>
	/// <param name="Result">A search result.</param>
	/// <returns>Formats such as "PDF, ZIP", or <see langword="null"/> when it has no download.</returns>
	public string? DownloadFormats(ArticleSearchResult Result) =>
		Result.Type == ArticleType.Article && Catalogue.TryGetValue(Result.UrlSlug, out DownloadableArticle? Article) ? Article.Formats : null;

	/// <summary>Builds the address of a page of these results.</summary>
	/// <param name="DownloadsOnly">Whether to list only articles with a download.</param>
	/// <param name="PageNumber">The page, left out of the address when it is the first.</param>
	/// <returns>A root-relative URL such as <c>/Search?q=cinefex&amp;downloads=1&amp;pagenumber=2</c>.</returns>
	public string ResultsUrl(bool DownloadsOnly, int PageNumber = 1) =>
		string.Create(CultureInfo.InvariantCulture,
			$"/Search?q={Uri.EscapeDataString(Q?.Trim() ?? string.Empty)}{(DownloadsOnly ? "&downloads=1" : string.Empty)}{(PageNumber > 1 ? $"&pagenumber={PageNumber}" : string.Empty)}");

	/// <summary>
	/// Highlights the search term in text by wrapping it with mark tags.
	/// </summary>
	/// <param name="Text">The plain text to display.</param>
	/// <returns>Encoded HTML with each occurrence of <see cref="Q"/> marked.</returns>
	public string HighlightTerm(string? Text) => ArticleSearchService.Highlight(Text, Q);
}
