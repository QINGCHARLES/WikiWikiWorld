using Microsoft.AspNetCore.Authorization;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Pages.Admin.Downloads;

/// <summary>
/// The list of this site's download records (<c>/wiki:admin/downloads</c>): what each <c>{{DownloadsBox &lt;hash&gt;}}</c>
/// shows, with search, a status filter, deleted records, and which articles cite each one.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Downloads">Reads download records and their use in articles.</param>
[Authorize(Policy = nameof(Permission.ManageDownloads))]
public sealed class IndexModel(SiteResolverService SiteResolverService, DownloadAdminService Downloads) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the result of the last action on another page (kept across the redirect).</summary>
	[TempData]
	public string? SuccessMessage { get; set; }

	/// <summary>Gets or sets text to find in filenames, or the start of a hash.</summary>
	[BindProperty(SupportsGet = true, Name = "q")]
	public string? Search { get; set; }

	/// <summary>Gets or sets the download status to filter by, if any.</summary>
	[BindProperty(SupportsGet = true, Name = "status")]
	public long? StatusId { get; set; }

	/// <summary>Gets or sets whether to list deleted records instead of active ones.</summary>
	[BindProperty(SupportsGet = true, Name = "deleted")]
	public bool ShowDeleted { get; set; }

	/// <summary>Gets or sets the 1-based page.</summary>
	[BindProperty(SupportsGet = true, Name = "pagenumber")]
	public int PageNumber { get; set; } = 1;

	/// <summary>Gets the page of records.</summary>
	public IReadOnlyList<DownloadListItem> Items { get; private set; } = [];

	/// <summary>Gets the number of matching records across all pages.</summary>
	public int TotalCount { get; private set; }

	/// <summary>Gets current-edition covers for the visible rows that reference an illustrated article.</summary>
	internal IReadOnlyDictionary<DownloadUsage, CoverArticleLookup.Image> Covers { get; private set; } =
		new Dictionary<DownloadUsage, CoverArticleLookup.Image>();

	/// <summary>Gets the number of pages.</summary>
	public int PageCount { get; private set; } = 1;

	/// <summary>Gets the download statuses for the filter.</summary>
	public IReadOnlyList<DownloadLookup> Statuses { get; private set; } = [];

	/// <summary>Gets the articles citing each hash, across all of this site's languages.</summary>
	public IReadOnlyDictionary<string, IReadOnlyList<DownloadUsage>> Usage { get; private set; } =
		new Dictionary<string, IReadOnlyList<DownloadUsage>>();

	/// <summary>
	/// Gets hashes that current articles cite but no active record has, so their boxes say "not available".
	/// Only filled on the first page of the unfiltered active list.
	/// </summary>
	public IReadOnlyList<KeyValuePair<string, IReadOnlyList<DownloadUsage>>> Unmatched { get; private set; } = [];

	/// <summary>Loads the page of records, the status filter options and article usage.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		Statuses = (await Downloads.GetLookupsAsync(CancellationToken)).Statuses;
		DownloadPage Result = await Downloads.ListAsync(Search, StatusId, ShowDeleted, PageNumber, CancellationToken);
		TotalCount = Result.TotalCount;
		PageCount = Math.Max(1, (int)Math.Ceiling((double)TotalCount / DownloadAdminService.PageSize));
		if (PageNumber > PageCount || PageNumber < 1)
		{
			PageNumber = Math.Clamp(PageNumber, 1, PageCount);
			Result = await Downloads.ListAsync(Search, StatusId, ShowDeleted, PageNumber, CancellationToken);
		}
		Items = Result.Items;
		Usage = await Downloads.GetUsageAsync(CancellationToken);

		if (!ShowDeleted && StatusId is null && string.IsNullOrWhiteSpace(Search) && PageNumber == 1)
		{
			HashSet<string> Known = await Downloads.GetActiveHashesAsync(CancellationToken);
			Unmatched = [.. Usage.Where(p => !Known.Contains(p.Key)).OrderBy(p => p.Key, StringComparer.Ordinal)];
		}
		Covers = await Downloads.GetCoversAsync(Items.SelectMany(i => Usage.GetValueOrDefault(i.HashSha256) ?? []),
			SiteId, Culture, CancellationToken);
		return Page();
	}
}
