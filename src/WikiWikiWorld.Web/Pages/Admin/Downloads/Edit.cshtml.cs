using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Admin.Downloads;

/// <summary>
/// Creates or edits one download record (<c>/wiki:admin/downloads/Edit</c>): <c>?id=</c> edits a record, deleted or not;
/// without it the page creates one, optionally prefilled from a member's submission with <c>?fromqueue=</c>. The page also
/// lists the articles citing the record, its notes, and deletes or restores it.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Downloads">Reads and changes download records.</param>
[Authorize(Policy = nameof(Permission.ManageDownloads))]
public sealed class EditModel(SiteResolverService SiteResolverService, DownloadAdminService Downloads) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the result of the last action (kept across the redirect).</summary>
	[TempData]
	public string? SuccessMessage { get; set; }

	/// <summary>Gets or sets why the last action was refused.</summary>
	public string? ErrorMessage { get; set; }

	/// <summary>Gets or sets the record being edited; <see langword="null"/> when creating.</summary>
	[BindProperty(SupportsGet = true, Name = "id")]
	public long? Id { get; set; }

	/// <summary>Gets or sets the member submission a new record is made from, if any.</summary>
	[BindProperty(SupportsGet = true, Name = "fromqueue")]
	public long? FromQueueId { get; set; }

	/// <summary>Gets or sets the entered hash (creating only).</summary>
	[BindProperty]
	public string? HashSha256 { get; set; }

	/// <summary>Gets or sets the display filename.</summary>
	[BindProperty]
	public string? Filename { get; set; }

	/// <summary>Gets or sets the original filename.</summary>
	[BindProperty]
	public string? OriginalFilename { get; set; }

	/// <summary>Gets or sets the MIME type.</summary>
	[BindProperty]
	public string? MimeType { get; set; } = "application/pdf";

	/// <summary>Gets or sets the size in bytes.</summary>
	[BindProperty]
	public long? FileSizeBytes { get; set; }

	/// <summary>Gets or sets the download address.</summary>
	[BindProperty]
	public string? DownloadUrl { get; set; }

	/// <summary>Gets or sets the scan quality, 1 to 5.</summary>
	[BindProperty]
	public int? Quality { get; set; }

	/// <summary>Gets or sets whether the file needs OCR: <c>true</c>, <c>false</c>, or empty for not known.</summary>
	[BindProperty]
	public string? NeedsOcr { get; set; }

	/// <summary>Gets or sets whether the file is the complete issue: <c>true</c>, <c>false</c>, or empty for not known.</summary>
	[BindProperty]
	public string? IsComplete { get; set; }

	/// <summary>Gets or sets the description for administrators.</summary>
	[BindProperty]
	public string? Description { get; set; }

	/// <summary>Gets or sets the copyright status row.</summary>
	[BindProperty]
	public long? CopyrightStatusId { get; set; }

	/// <summary>Gets or sets the download status row.</summary>
	[BindProperty]
	public long? DownloadUrlStatusId { get; set; }

	/// <summary>Gets or sets the text of a new note.</summary>
	[BindProperty]
	public string? NoteText { get; set; }

	/// <summary>Gets the record being edited, with its notes.</summary>
	public DownloadDetail? Detail { get; private set; }

	/// <summary>Gets the submission a new record is made from.</summary>
	public UploadQueueItem? FromQueue { get; private set; }

	/// <summary>Gets the status options.</summary>
	public DownloadLookups Lookups { get; private set; } = new() { Statuses = [], Copyrights = [] };

	/// <summary>Gets the articles citing the record's hash.</summary>
	public IReadOnlyList<DownloadUsage> UsedBy { get; private set; } = [];

	/// <summary>Gets a value indicating whether the page creates a record.</summary>
	public bool IsNew => Id is null;

	/// <summary>Loads the record or the blank (or prefilled) form.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page, or 404 when the record or submission does not exist.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		if (!await LoadAsync(CancellationToken)) return NotFound();
		if (Detail is { Record: DownloadUrl Record })
		{
			HashSha256 = Record.HashSha256;
			Filename = Record.Filename;
			OriginalFilename = Record.OriginalFilename;
			MimeType = Record.MimeType;
			FileSizeBytes = Record.FileSizeBytes;
			DownloadUrl = Record.DownloadUrls;
			Quality = Record.Quality;
			NeedsOcr = Record.NeedsOcr?.ToString().ToLowerInvariant();
			IsComplete = Record.IsComplete?.ToString().ToLowerInvariant();
			Description = Record.Description;
			CopyrightStatusId = Record.CopyrightStatusId;
			DownloadUrlStatusId = Record.DownloadUrlStatusId;
		}
		else if (FromQueue is not null)
		{
			DownloadUrl = FromQueue.DownloadUrl;
			Description = FromQueue.SubmitterNotes;
			DownloadUrlStatusId = Lookups.Statuses.FirstOrDefault(s => s.Code == "RECEIVED")?.Id;
		}
		return Page();
	}

	/// <summary>Creates the record, or saves changes to it.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect to the saved record, or the form with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostSaveAsync(CancellationToken CancellationToken)
	{
		Guid? UserId = PermissionService.GetUserId(User);
		if (UserId is null) return Challenge();
		if (!await LoadAsync(CancellationToken)) return NotFound();

		DownloadInput Input = new()
		{
			HashSha256 = HashSha256,
			Filename = Filename,
			OriginalFilename = OriginalFilename,
			MimeType = MimeType,
			FileSizeBytes = FileSizeBytes ?? 0,
			DownloadUrl = DownloadUrl,
			Quality = Quality,
			NeedsOcr = ParseTriState(NeedsOcr),
			IsComplete = ParseTriState(IsComplete),
			Description = Description,
			CopyrightStatusId = CopyrightStatusId,
			DownloadUrlStatusId = DownloadUrlStatusId
		};
		DownloadOutcome Outcome = IsNew
			? await Downloads.CreateAsync(SiteId, Input, FromQueue?.SubmittedByUserId ?? UserId.Value, CancellationToken)
			: await Downloads.UpdateAsync(Id!.Value, Input, CancellationToken);
		return Outcome switch
		{
			DownloadChanged Changed => Saved(Changed, IsNew ? "{0} was added." : "{0} was saved."),
			DownloadRefused Refused => Refuse(Refused),
			null => throw new InvalidOperationException("Saving a download returned no outcome.")
		};
	}

	/// <summary>Deletes the record; articles citing it show "not available" until it is restored.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect back to the record.</returns>
	public async Task<IActionResult> OnPostDeleteAsync(CancellationToken CancellationToken) =>
		await ActAsync(Downloads.DeleteAsync, "{0} was deleted.", CancellationToken);

	/// <summary>Restores a deleted record, unless another active record now has its hash.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect back to the record.</returns>
	public async Task<IActionResult> OnPostRestoreAsync(CancellationToken CancellationToken) =>
		await ActAsync(Downloads.RestoreAsync, "{0} was restored.", CancellationToken);

	/// <summary>Adds a note to the record.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect back to the record, or the page with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostNoteAsync(CancellationToken CancellationToken)
	{
		Guid? UserId = PermissionService.GetUserId(User);
		if (UserId is null) return Challenge();
		if (Id is null) return BadRequest();
		return await ActAsync((RecordId, Token) => Downloads.AddNoteAsync(RecordId, UserId.Value, Culture, NoteText, Token),
			"Your note on {0} was added.", CancellationToken);
	}

	// Success formats, listed for scripts/localization.py:
	// l10n: "{0} was added.", "{0} was saved.", "{0} was deleted.", "{0} was restored.", "Your note on {0} was added."

	/// <summary>Runs a record action, then redirects back to the record with its outcome (post/redirect/get).</summary>
	/// <param name="Action">The service call, given the record id.</param>
	/// <param name="SuccessFormat">The English success message with <c>{0}</c> for the filename; translated here.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect, the page with a refusal, or 400 when no record was named.</returns>
	private async Task<IActionResult> ActAsync(Func<long, CancellationToken, Task<DownloadOutcome>> Action, string SuccessFormat,
		CancellationToken CancellationToken)
	{
		if (Id is not long RecordId) return BadRequest();
		DownloadOutcome Outcome = await Action(RecordId, CancellationToken);
		if (Outcome is DownloadRefused)
		{
			if (!await LoadAsync(CancellationToken)) return NotFound();
			ResetFormFromRecord();
		}
		return Outcome switch
		{
			DownloadChanged Changed => Saved(Changed, SuccessFormat),
			DownloadRefused Refused => Refuse(Refused),
			null => throw new InvalidOperationException("A download action returned no outcome.")
		};
	}

	/// <summary>Stores a success message and redirects to the record.</summary>
	/// <param name="Changed">The changed record.</param>
	/// <param name="SuccessFormat">The English success message with <c>{0}</c> for the filename.</param>
	/// <returns>The redirect.</returns>
	private RedirectToPageResult Saved(DownloadChanged Changed, string SuccessFormat)
	{
		SuccessMessage = SharedResource.Format(SuccessFormat, Changed.Filename);
		return RedirectToPage(new { id = Changed.Id });
	}

	/// <summary>Shows the form again, keeping what was entered, with the reason the change was refused.</summary>
	/// <param name="Refused">The refusal.</param>
	/// <returns>The page.</returns>
	private PageResult Refuse(DownloadRefused Refused)
	{
		ErrorMessage = Refused.Message;
		return Page();
	}

	/// <summary>Fills the form fields from the stored record, after an action other than saving was refused.</summary>
	private void ResetFormFromRecord()
	{
		if (Detail is not { Record: DownloadUrl Record }) return;
		HashSha256 = Record.HashSha256;
		Filename = Record.Filename;
		OriginalFilename = Record.OriginalFilename;
		MimeType = Record.MimeType;
		FileSizeBytes = Record.FileSizeBytes;
		DownloadUrl = Record.DownloadUrls;
		Quality = Record.Quality;
		NeedsOcr = Record.NeedsOcr?.ToString().ToLowerInvariant();
		IsComplete = Record.IsComplete?.ToString().ToLowerInvariant();
		Description = Record.Description;
		CopyrightStatusId = Record.CopyrightStatusId;
		DownloadUrlStatusId = Record.DownloadUrlStatusId;
	}

	/// <summary>Loads the lookups, the record (with its usage) or the source submission.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns><see langword="false"/> when the named record or submission does not exist on this site.</returns>
	private async Task<bool> LoadAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		Lookups = await Downloads.GetLookupsAsync(CancellationToken);
		if (Id is long RecordId)
		{
			Detail = await Downloads.GetAsync(RecordId, CancellationToken);
			if (Detail is null) return false;
			UsedBy = (await Downloads.GetUsageAsync(CancellationToken)).GetValueOrDefault(Detail.Record.HashSha256) ?? [];
			return true;
		}
		if (FromQueueId is long QueueId)
		{
			FromQueue = await Downloads.GetQueueItemAsync(QueueId, CancellationToken);
			if (FromQueue is null) return false;
		}
		return true;
	}

	/// <summary>Reads a yes/no/unknown select value.</summary>
	/// <param name="Value"><c>true</c>, <c>false</c>, or anything else for not known.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	private static bool? ParseTriState(string? Value) => Value switch
	{
		"true" => true,
		"false" => false,
		_ => null
	};
}
