using Microsoft.AspNetCore.Authorization;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Pages.Admin;

/// <summary>
/// The review queue for members' upload submissions from <c>/wiki:upload</c> (<c>/wiki:admin/upload-queue</c>), in every language of
/// the site, one status at a time: move a submission through the workflow, keep reviewer notes, give a reason when
/// rejecting, and open the download form prefilled from it.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Downloads">Reads and reviews submissions.</param>
[Authorize(Policy = nameof(Permission.ManageDownloads))]
public sealed class UploadQueueModel(SiteResolverService SiteResolverService, DownloadAdminService Downloads) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the result of the last action (kept across the redirect).</summary>
	[TempData]
	public string? SuccessMessage { get; set; }

	/// <summary>Gets or sets why the last action was refused (kept across the redirect).</summary>
	[TempData]
	public string? ErrorMessage { get; set; }

	/// <summary>Gets or sets the status being listed; the first status (Submitted) when not given.</summary>
	[BindProperty(SupportsGet = true, Name = "status")]
	public long? StatusId { get; set; }

	/// <summary>Gets or sets the 1-based page.</summary>
	[BindProperty(SupportsGet = true, Name = "pagenumber")]
	public int PageNumber { get; set; } = 1;

	/// <summary>Gets the workflow statuses, in order.</summary>
	public IReadOnlyList<DownloadLookup> Statuses { get; private set; } = [];

	/// <summary>Gets the page of submissions.</summary>
	public UploadQueuePage Queue { get; private set; } = new([], 0, new Dictionary<long, int>());

	/// <summary>Gets current-edition covers for the visible rows that reference an illustrated article.</summary>
	internal IReadOnlyDictionary<DownloadUsage, CoverArticleLookup.Image> Covers { get; private set; } =
		new Dictionary<DownloadUsage, CoverArticleLookup.Image>();

	/// <summary>Gets the number of pages in the listed status.</summary>
	public int PageCount { get; private set; } = 1;

	/// <summary>Loads the submissions in the selected status.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		Statuses = await Downloads.GetQueueStatusesAsync(CancellationToken);
		if (Statuses.Count == 0) return Page();
		if (StatusId is null || !Statuses.Any(s => s.Id == StatusId)) StatusId = Statuses[0].Id;
		Queue = await Downloads.ListQueueAsync(StatusId.Value, PageNumber, CancellationToken);
		PageCount = Math.Max(1, (int)Math.Ceiling((double)Queue.TotalCount / DownloadAdminService.PageSize));
		if (PageNumber > PageCount || PageNumber < 1)
		{
			PageNumber = Math.Clamp(PageNumber, 1, PageCount);
			Queue = await Downloads.ListQueueAsync(StatusId.Value, PageNumber, CancellationToken);
		}
		Covers = await Downloads.GetCoversAsync(Queue.Items.Select(i => i.Article).OfType<DownloadUsage>(),
			SiteId, Culture, CancellationToken);
		return Page();
	}

	// l10n: "Submission #{0} was updated."

	/// <summary>Records a review of one submission and returns to the status it was listed under.</summary>
	/// <param name="Id">The submission.</param>
	/// <param name="NewStatusId">The status to give it.</param>
	/// <param name="ReviewerNotes">Notes for reviewers.</param>
	/// <param name="RejectionReason">The reason shown to the member when rejecting.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect back to the list with the outcome.</returns>
	public async Task<IActionResult> OnPostReviewAsync(long Id, long NewStatusId, string? ReviewerNotes, string? RejectionReason,
		CancellationToken CancellationToken)
	{
		Guid? UserId = PermissionService.GetUserId(User);
		if (UserId is null) return Challenge();
		switch (await Downloads.ReviewQueueItemAsync(Id, NewStatusId, ReviewerNotes, RejectionReason, UserId.Value, CancellationToken))
		{
			case DownloadChanged:
				SuccessMessage = SharedResource.Format("Submission #{0} was updated.", Id);
				break;
			case DownloadRefused Refused:
				ErrorMessage = Refused.Message;
				break;
			case null:
				throw new InvalidOperationException("Reviewing a submission returned no outcome.");
		}
		return RedirectToPage(new { status = StatusId, pagenumber = PageNumber > 1 ? (int?)PageNumber : null });
	}
}
