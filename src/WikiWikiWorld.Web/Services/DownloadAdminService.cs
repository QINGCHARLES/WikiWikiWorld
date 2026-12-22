using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>A download record was created, changed, deleted, restored or annotated.</summary>
/// <param name="Id">The record's identifier.</param>
/// <param name="Filename">The record's display filename, for the confirmation message.</param>
public sealed record DownloadChanged(long Id, string Filename);

/// <summary>A download or queue change was refused, with a message for the administrator.</summary>
/// <param name="Message">Why, already translated.</param>
public sealed record DownloadRefused(string Message);

/// <summary>The outcome of a change made through <see cref="DownloadAdminService"/>.</summary>
public union DownloadOutcome(DownloadChanged, DownloadRefused);

/// <summary>One option of a lookup table (download status, copyright status, queue status or copyright exemption).</summary>
/// <param name="Id">The row identifier.</param>
/// <param name="Code">The stored code, such as <c>VERIFIED</c>.</param>
public sealed record DownloadLookup(long Id, string Code);

/// <summary>The lookup tables the admin forms and filters offer.</summary>
public sealed record DownloadLookups
{
	/// <summary>Gets the download statuses (<c>DownloadUrlStatus</c>), by id.</summary>
	public required IReadOnlyList<DownloadLookup> Statuses { get; init; }

	/// <summary>Gets the copyright statuses (<c>CopyrightStatus</c>), by id.</summary>
	public required IReadOnlyList<DownloadLookup> Copyrights { get; init; }
}

/// <summary>The values an administrator enters for a download record. Not sealed: the API's body adds the uploader.</summary>
public record DownloadInput
{
	/// <summary>Gets the SHA-256 of the file as 64 hexadecimal digits; used only when creating, because articles cite it.</summary>
	public string? HashSha256 { get; init; }

	/// <summary>Gets the filename shown in the box.</summary>
	public string? Filename { get; init; }

	/// <summary>Gets the file's original filename; the display filename is used when it is blank.</summary>
	public string? OriginalFilename { get; init; }

	/// <summary>Gets the MIME type, such as <c>application/pdf</c>.</summary>
	public string? MimeType { get; init; }

	/// <summary>Gets the file size in bytes.</summary>
	public long FileSizeBytes { get; init; }

	/// <summary>Gets the absolute http or https address the download button opens.</summary>
	public string? DownloadUrl { get; init; }

	/// <summary>Gets the scan quality from 1 (poor) to 5 (best), if assessed.</summary>
	public int? Quality { get; init; }

	/// <summary>Gets whether the file still needs OCR, if known.</summary>
	public bool? NeedsOcr { get; init; }

	/// <summary>Gets whether the file holds the complete issue, if known.</summary>
	public bool? IsComplete { get; init; }

	/// <summary>Gets an optional description for administrators.</summary>
	public string? Description { get; init; }

	/// <summary>Gets the copyright status row, if set.</summary>
	public long? CopyrightStatusId { get; init; }

	/// <summary>Gets the download status row, if set.</summary>
	public long? DownloadUrlStatusId { get; init; }
}

/// <summary>A download record as listed on <c>/wiki:admin/downloads</c>.</summary>
/// <param name="Id">The record identifier.</param>
/// <param name="HashSha256">The file hash articles cite.</param>
/// <param name="Filename">The display filename.</param>
/// <param name="FileSizeBytes">The file size in bytes.</param>
/// <param name="StatusCode">The download status code, if set.</param>
/// <param name="CopyrightCode">The copyright status code, if set.</param>
/// <param name="DateCreated">When the record was created.</param>
/// <param name="DateDeleted">When it was deleted, if it was.</param>
public sealed record DownloadListItem(long Id, string HashSha256, string Filename, long FileSizeBytes, string? StatusCode,
	string? CopyrightCode, DateTimeOffset DateCreated, DateTimeOffset? DateDeleted)
{
	/// <summary>Gets the credited account for the admin pane, without changing the API list response.</summary>
	internal string? UploadedByUserName { get; init; }
}

/// <summary>One page of download records.</summary>
/// <param name="Items">The records on this page, newest first.</param>
/// <param name="TotalCount">The number of matching records across all pages.</param>
public sealed record DownloadPage(IReadOnlyList<DownloadListItem> Items, int TotalCount);

/// <summary>A current article on this site whose text has <c>{{DownloadsBox &lt;hash&gt;}}</c>.</summary>
/// <param name="Culture">The article's language code.</param>
/// <param name="UrlSlug">The article's slug.</param>
/// <param name="Type">The article type, for its path.</param>
/// <param name="Title">The article title.</param>
public sealed record DownloadUsage(string Culture, string UrlSlug, ArticleType Type, string Title)
{
	/// <summary>Gets the article's primary cover for the admin preview, when one is declared.</summary>
	internal string? CoverSlug { get; init; }
}

/// <summary>A note an administrator left on a download record.</summary>
/// <param name="UserName">The author's username, if the account still exists.</param>
/// <param name="Text">The note.</param>
/// <param name="DateCreated">When it was written.</param>
public sealed record DownloadNoteView(string? UserName, string Text, DateTimeOffset DateCreated);

/// <summary>A download record with everything the edit page shows.</summary>
public sealed record DownloadDetail
{
	/// <summary>Gets the stored record.</summary>
	public required DownloadUrl Record { get; init; }

	/// <summary>Gets the username shown as "Provided by" in the box, if the account exists.</summary>
	public string? UploadedByUserName { get; init; }

	/// <summary>Gets the notes, newest first.</summary>
	public required IReadOnlyList<DownloadNoteView> Notes { get; init; }
}

/// <summary>A member's upload submission as the review page shows it. Passwords are included for reviewers only.</summary>
public sealed record UploadQueueItem
{
	/// <summary>Gets the submission identifier.</summary>
	public required long Id { get; init; }

	/// <summary>Gets the language the member submitted from.</summary>
	public required string Culture { get; init; }

	/// <summary>Gets the address the member offered.</summary>
	public required string DownloadUrl { get; init; }

	/// <summary>Gets the transfer-service password, if given.</summary>
	public string? SitePassword { get; init; }

	/// <summary>Gets the archive password, if given.</summary>
	public string? ArchivePassword { get; init; }

	/// <summary>Gets the copyright exemption code the member chose.</summary>
	public string? ExemptionCode { get; init; }

	/// <summary>Gets the current status identifier.</summary>
	public required long StatusId { get; init; }

	/// <summary>Gets the current status code.</summary>
	public string? StatusCode { get; init; }

	/// <summary>Gets the member's notes.</summary>
	public string? SubmitterNotes { get; init; }

	/// <summary>Gets the reviewer's notes.</summary>
	public string? ReviewerNotes { get; init; }

	/// <summary>Gets the rejection reason, when rejected.</summary>
	public string? RejectionReason { get; init; }

	/// <summary>Gets the submitting member's username, if the account exists.</summary>
	public string? SubmittedBy { get; init; }

	/// <summary>Gets the submitting member's account id, which becomes "Provided by" on a record made from it.</summary>
	public required Guid SubmittedByUserId { get; init; }

	/// <summary>Gets the username of the reviewer who last changed it, if any.</summary>
	public string? LastUpdatedBy { get; init; }

	/// <summary>Gets when it was submitted.</summary>
	public required DateTimeOffset DateCreated { get; init; }

	/// <summary>Gets when its status last changed, if it has.</summary>
	public DateTimeOffset? DateStatusChanged { get; init; }

	/// <summary>Gets the article it was submitted from, in its language, if it still exists.</summary>
	public DownloadUsage? Article { get; init; }
}

/// <summary>One page of upload submissions, with the count in each status.</summary>
/// <param name="Items">The submissions on this page, oldest first.</param>
/// <param name="TotalCount">The number in the selected status across all pages.</param>
/// <param name="CountsByStatus">The number of submissions in each status, by status id.</param>
public sealed record UploadQueuePage(IReadOnlyList<UploadQueueItem> Items, int TotalCount, IReadOnlyDictionary<long, int> CountsByStatus);

/// <summary>
/// Manages download records (what <c>{{DownloadsBox &lt;hash&gt;}}</c> shows), their notes, and members' upload
/// submissions, for <c>/wiki:admin/downloads</c> and <c>/wiki:admin/upload-queue</c>. Callers enforce
/// <c>Permission.ManageDownloads</c>.
/// </summary>
/// <remarks>
/// Records are scoped to the request's site by the context's site filter; upload submissions are shown for every language of
/// the site. Download records are never physically deleted: deleting sets <c>DateDeleted</c>, which hides the record from
/// articles at once and can be undone. A hash is unique among a site's active records, enforced here and by the
/// <c>UX_DownloadUrls_SiteId_HashSha256_Active</c> index.
/// </remarks>
/// <param name="Context">The request's database context.</param>
public sealed partial class DownloadAdminService(WikiWikiWorldDbContext Context)
{
	/// <summary>The number of records or submissions on one admin page.</summary>
	public const int PageSize = 50;

	/// <summary>The longest note, reviewer note, rejection reason or description accepted, in characters.</summary>
	public const int MaxNoteLength = 2000;

	/// <summary>The longest filename, MIME type or address accepted, in characters.</summary>
	public const int MaxFieldLength = 1000;

	/// <summary>The queue status code that needs a reason shown to the member.</summary>
	public const string RejectedQueueStatus = "REJECTED";

	// Refusal messages, listed for scripts/localization.py:
	// l10n: "Enter the file's SHA-256 as 64 hexadecimal digits.", "Another active download already has this hash: {0}."
	// l10n: "Enter a filename.", "Enter the MIME type, such as application/pdf.", "Enter the file size in bytes."
	// l10n: "Enter an http or https download address.", "Quality must be from 1 to 5.", "Choose a listed status."
	// l10n: "Choose a listed copyright status.", "Keep it under {0} characters.", "That download no longer exists."
	// l10n: "That download is not deleted.", "That download is already deleted.", "Write a note first."
	// l10n: "That submission no longer exists.", "Give the member a reason for rejecting it."

	/// <summary>Loads the download and copyright statuses for forms and filters.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>Both lookups, ordered by id.</returns>
	public async Task<DownloadLookups> GetLookupsAsync(CancellationToken CancellationToken) => new()
	{
		Statuses = await Context.DownloadUrlStatuses.AsNoTracking().OrderBy(s => s.Id)
			.Select(s => new DownloadLookup(s.Id, s.Status)).ToListAsync(CancellationToken),
		Copyrights = await Context.CopyrightStatuses.AsNoTracking().OrderBy(s => s.Id)
			.Select(s => new DownloadLookup(s.Id, s.Status)).ToListAsync(CancellationToken)
	};

	/// <summary>Lists one page of this site's downloads with their uploader names, newest first.</summary>
	/// <param name="Search">Text to find in the filename or original filename, or the start of a hash.</param>
	/// <param name="StatusId">Only records with this download status, when set.</param>
	/// <param name="Deleted">List deleted records instead of active ones.</param>
	/// <param name="PageNumber">The 1-based page; clamped by the caller.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page and the total number of matches.</returns>
	public async Task<DownloadPage> ListAsync(string? Search, long? StatusId, bool Deleted, int PageNumber,
		CancellationToken CancellationToken)
	{
		IQueryable<DownloadUrl> Query = Deleted
			? Context.DownloadUrls.IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter]).Where(d => d.DateDeleted != null)
			: Context.DownloadUrls;
		if (!string.IsNullOrWhiteSpace(Search))
		{
			string Term = Search.Trim();
			string Pattern = $"%{Term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
			string HashPrefix = Term.ToLowerInvariant();
			Query = Query.Where(d => EF.Functions.Like(d.Filename, Pattern, "\\")
				|| EF.Functions.Like(d.OriginalFilename, Pattern, "\\")
				|| d.HashSha256.StartsWith(HashPrefix));
		}
		if (StatusId is long Status)
			Query = Query.Where(d => d.DownloadUrlStatusId == Status);

		int Total = await Query.CountAsync(CancellationToken);
		List<DownloadListItem> Items = await Query
			.OrderByDescending(d => d.DateCreated).ThenByDescending(d => d.Id)
			.Skip((Math.Max(1, PageNumber) - 1) * PageSize).Take(PageSize)
			.Select(d => new DownloadListItem(d.Id, d.HashSha256, d.Filename, d.FileSizeBytes,
				Context.DownloadUrlStatuses.Where(s => s.Id == d.DownloadUrlStatusId).Select(s => s.Status).FirstOrDefault(),
				Context.CopyrightStatuses.Where(s => s.Id == d.CopyrightStatusId).Select(s => s.Status).FirstOrDefault(),
				d.DateCreated, d.DateDeleted)
			{
				// The deleted downloads view disables the soft-delete filter for the whole query.
				UploadedByUserName = Context.Users.Where(u => u.Id == d.UploadedByUserId && u.DateDeleted == null)
					.Select(u => u.UserName).FirstOrDefault()
			})
			.ToListAsync(CancellationToken);
		return new DownloadPage(Items, Total);
	}

	/// <summary>
	/// Finds which current articles on this site, in any language, show which download, by reading their
	/// <c>{{DownloadsBox}}</c> lines. Hashes are lowercased; text after the hash (such as old <c>Hash=</c> forms) is
	/// matched as written, so a malformed box is reported under what it actually cites.
	/// </summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The articles citing each hash.</returns>
	public async Task<IReadOnlyDictionary<string, IReadOnlyList<DownloadUsage>>> GetUsageAsync(CancellationToken CancellationToken)
	{
		var Articles = await Context.ArticleRevisions.AsNoTracking()
			.IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter])
			.Where(a => a.IsCurrent && a.Text.Contains("{{DownloadsBox"))
			.Select(a => new { a.Culture, a.UrlSlug, a.Type, a.Title, a.Text })
			.ToListAsync(CancellationToken);

		Dictionary<string, List<DownloadUsage>> Usage = new(StringComparer.Ordinal);
		foreach (var Article in Articles)
		{
			DownloadUsage Reference = new(Article.Culture, Article.UrlSlug, Article.Type, Article.Title)
			{
				CoverSlug = ArticleCoverReference.Extract(Article.Text)
			};
			foreach (Match Box in DownloadsBoxLine().Matches(Article.Text))
			{
				string Hash = Box.Groups["Hash"].Value.Trim().ToLowerInvariant();
				if (!Usage.TryGetValue(Hash, out List<DownloadUsage>? Users)) Usage[Hash] = Users = [];
				if (!Users.Any(u => u.Culture == Article.Culture && u.UrlSlug == Article.UrlSlug))
				{
					Users.Add(Reference);
				}
			}
		}
		return Usage.ToDictionary(p => p.Key, p => (IReadOnlyList<DownloadUsage>)p.Value, StringComparer.Ordinal);
	}

	/// <summary>Gets the hashes of this site's active records, to spot articles citing a hash no record has.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The lowercase hashes.</returns>
	public async Task<HashSet<string>> GetActiveHashesAsync(CancellationToken CancellationToken) =>
		[with(StringComparer.Ordinal), .. await Context.DownloadUrls.AsNoTracking().Select(d => d.HashSha256).ToListAsync(CancellationToken)];

	/// <summary>Loads one record, deleted or not, with its uploader and notes.</summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The record, or <see langword="null"/> when this site has none with that id.</returns>
	public async Task<DownloadDetail?> GetAsync(long Id, CancellationToken CancellationToken)
	{
		DownloadUrl? Record = await Context.DownloadUrls.AsNoTracking()
			.IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter])
			.FirstOrDefaultAsync(d => d.Id == Id, CancellationToken);
		if (Record is null) return null;

		string? Uploader = await Context.Users.AsNoTracking().Where(u => u.Id == Record.UploadedByUserId)
			.Select(u => u.UserName).FirstOrDefaultAsync(CancellationToken);
		List<DownloadNoteView> Notes = await Context.DownloadUrlNotes.AsNoTracking()
			.Where(n => n.DownloadUrlId == Id)
			.OrderByDescending(n => n.DateCreated).ThenByDescending(n => n.Id)
			.Select(n => new DownloadNoteView(
				Context.Users.Where(u => u.Id == n.UserId).Select(u => u.UserName).FirstOrDefault(), n.Text, n.DateCreated))
			.ToListAsync(CancellationToken);
		return new DownloadDetail { Record = Record, UploadedByUserName = Uploader, Notes = Notes };
	}

	/// <summary>Creates a download record for this site.</summary>
	/// <param name="SiteId">The current site.</param>
	/// <param name="Input">The entered values, including the hash.</param>
	/// <param name="UploadedByUserId">The account shown publicly as "Provided by": the submitter when made from a submission,
	/// otherwise the administrator.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The new record, or why it was refused.</returns>
	public async Task<DownloadOutcome> CreateAsync(int SiteId, DownloadInput Input, Guid UploadedByUserId, CancellationToken CancellationToken)
	{
		string Hash = (Input.HashSha256 ?? string.Empty).Trim().ToLowerInvariant();
		if (!Sha256Hex().IsMatch(Hash))
			return new DownloadRefused(SharedResource.Text("Enter the file's SHA-256 as 64 hexadecimal digits."));
		if (await ValidateAsync(Input, CancellationToken) is DownloadRefused Invalid) return Invalid;
		if (await FindActiveWithHashAsync(Hash, ExceptId: null, CancellationToken) is string Existing)
			return new DownloadRefused(SharedResource.Format("Another active download already has this hash: {0}.", Existing));

		string Filename = Input.Filename!.Trim();
		DownloadUrl Record = new()
		{
			SiteId = SiteId,
			HashSha256 = Hash,
			Filename = Filename,
			OriginalFilename = string.IsNullOrWhiteSpace(Input.OriginalFilename) ? Filename : Input.OriginalFilename.Trim(),
			MimeType = Input.MimeType!.Trim(),
			FileSizeBytes = Input.FileSizeBytes,
			DownloadUrls = Input.DownloadUrl!.Trim(),
			Quality = Input.Quality,
			NeedsOcr = Input.NeedsOcr,
			IsComplete = Input.IsComplete,
			Description = NullIfBlank(Input.Description),
			FilenameChanged = false,
			NeedsRedeployment = false,
			CopyrightStatusId = Input.CopyrightStatusId,
			DownloadUrlStatusId = Input.DownloadUrlStatusId,
			UploadedByUserId = UploadedByUserId,
			DateCreated = DateTimeOffset.UtcNow
		};
		Context.DownloadUrls.Add(Record);
		try
		{
			await Context.SaveChangesAsync(CancellationToken);
		}
		catch (DbUpdateException Error) when (Error.InnerException is SqliteException { SqliteErrorCode: 19 })
		{
			Context.Entry(Record).State = EntityState.Detached;
			return new DownloadRefused(SharedResource.Format("Another active download already has this hash: {0}.", Hash));
		}
		return new DownloadChanged(Record.Id, Filename);
	}

	/// <summary>
	/// Changes a record's details. The hash never changes, because articles cite it; <c>FilenameChanged</c> and
	/// <c>NeedsRedeployment</c> are left as they are. A new address clears <c>DateLinkChecked</c> and
	/// <c>DateLinkOnline</c>, which described the old one.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="Input">The entered values; its hash is ignored.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <param name="UploadedByUserId">The account to show as "Provided by" from now on; <see langword="null"/> leaves it unchanged.</param>
	/// <returns>The changed record, or why it was refused.</returns>
	public async Task<DownloadOutcome> UpdateAsync(long Id, DownloadInput Input, CancellationToken CancellationToken,
		Guid? UploadedByUserId = null)
	{
		if (await ValidateAsync(Input, CancellationToken) is DownloadRefused Invalid) return Invalid;
		string Filename = Input.Filename!.Trim();
		string OriginalFilename = string.IsNullOrWhiteSpace(Input.OriginalFilename) ? Filename : Input.OriginalFilename.Trim();
		string MimeType = Input.MimeType!.Trim();
		string Address = Input.DownloadUrl!.Trim();
		string? Description = NullIfBlank(Input.Description);
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		int Changed = await Context.DownloadUrls.IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter])
			.Where(d => d.Id == Id)
			.ExecuteUpdateAsync(Set =>
			{
				// SET expressions read the row's old values, so these compare the stored address before it is replaced.
				Set.SetProperty(d => d.DateLinkChecked, d => d.DownloadUrls == Address ? d.DateLinkChecked : null)
					.SetProperty(d => d.DateLinkOnline, d => d.DownloadUrls == Address ? d.DateLinkOnline : null)
					.SetProperty(d => d.Filename, Filename)
					.SetProperty(d => d.OriginalFilename, OriginalFilename)
					.SetProperty(d => d.MimeType, MimeType)
					.SetProperty(d => d.FileSizeBytes, Input.FileSizeBytes)
					.SetProperty(d => d.DownloadUrls, Address)
					.SetProperty(d => d.Quality, Input.Quality)
					.SetProperty(d => d.NeedsOcr, Input.NeedsOcr)
					.SetProperty(d => d.IsComplete, Input.IsComplete)
					.SetProperty(d => d.Description, Description)
					.SetProperty(d => d.CopyrightStatusId, Input.CopyrightStatusId)
					.SetProperty(d => d.DownloadUrlStatusId, Input.DownloadUrlStatusId)
					.SetProperty(d => d.DateModified, Now);
				if (UploadedByUserId is Guid Uploader)
					Set.SetProperty(d => d.UploadedByUserId, Uploader);
			}, CancellationToken);
		return Changed == 1
			? new DownloadChanged(Id, Filename)
			: new DownloadRefused(SharedResource.Text("That download no longer exists."));
	}

	/// <summary>
	/// Records the result of checking a record's address with its host, now: <c>DateLinkChecked</c> moves every time, and
	/// <c>DateLinkOnline</c> moves only when the file was found online. A check is not an edit, so <c>DateModified</c> is
	/// left alone. Deleted records can be checked too.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="Online">Whether the host reported the file online.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The checked record, or why it was refused.</returns>
	public async Task<DownloadOutcome> RecordLinkCheckAsync(long Id, bool Online, CancellationToken CancellationToken)
	{
		DownloadUrl? Record = await Context.DownloadUrls.AsNoTracking().IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter])
			.FirstOrDefaultAsync(d => d.Id == Id, CancellationToken);
		if (Record is null) return new DownloadRefused(SharedResource.Text("That download no longer exists."));
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		await Context.DownloadUrls.IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter]).Where(d => d.Id == Id)
			.ExecuteUpdateAsync(Set =>
			{
				Set.SetProperty(d => d.DateLinkChecked, Now);
				if (Online)
					Set.SetProperty(d => d.DateLinkOnline, Now);
			}, CancellationToken);
		return new DownloadChanged(Id, Record.Filename);
	}

	/// <summary>Deletes a record: its box shows "not available" from the next page rendered. It can be restored.</summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The deleted record, or why it was refused.</returns>
	public async Task<DownloadOutcome> DeleteAsync(long Id, CancellationToken CancellationToken)
	{
		DownloadUrl? Record = await Context.DownloadUrls.AsNoTracking().IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter])
			.FirstOrDefaultAsync(d => d.Id == Id, CancellationToken);
		if (Record is null) return new DownloadRefused(SharedResource.Text("That download no longer exists."));
		if (Record.DateDeleted is not null) return new DownloadRefused(SharedResource.Text("That download is already deleted."));
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		await Context.DownloadUrls.Where(d => d.Id == Id)
			.ExecuteUpdateAsync(Set => Set.SetProperty(d => d.DateDeleted, Now).SetProperty(d => d.DateModified, Now), CancellationToken);
		return new DownloadChanged(Id, Record.Filename);
	}

	/// <summary>Restores a deleted record, unless another active record now has its hash.</summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The restored record, or why it was refused.</returns>
	public async Task<DownloadOutcome> RestoreAsync(long Id, CancellationToken CancellationToken)
	{
		DownloadUrl? Record = await Context.DownloadUrls.AsNoTracking().IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter])
			.FirstOrDefaultAsync(d => d.Id == Id, CancellationToken);
		if (Record is null) return new DownloadRefused(SharedResource.Text("That download no longer exists."));
		if (Record.DateDeleted is null) return new DownloadRefused(SharedResource.Text("That download is not deleted."));
		if (await FindActiveWithHashAsync(Record.HashSha256, Id, CancellationToken) is string Existing)
			return new DownloadRefused(SharedResource.Format("Another active download already has this hash: {0}.", Existing));
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		try
		{
			await Context.DownloadUrls.IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter]).Where(d => d.Id == Id)
				.ExecuteUpdateAsync(Set => Set.SetProperty(d => d.DateDeleted, (DateTimeOffset?)null).SetProperty(d => d.DateModified, Now),
					CancellationToken);
		}
		catch (SqliteException Error) when (Error.SqliteErrorCode == 19)
		{
			return new DownloadRefused(SharedResource.Format("Another active download already has this hash: {0}.", Record.HashSha256));
		}
		return new DownloadChanged(Id, Record.Filename);
	}

	/// <summary>Adds an administrator's note to a record, deleted or not.</summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="UserId">The author.</param>
	/// <param name="Culture">The language the note is written in (the admin page's culture).</param>
	/// <param name="Text">The note.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The annotated record, or why it was refused.</returns>
	public async Task<DownloadOutcome> AddNoteAsync(long Id, Guid UserId, string Culture, string? Text, CancellationToken CancellationToken)
	{
		string Note = (Text ?? string.Empty).Trim();
		if (Note.Length == 0) return new DownloadRefused(SharedResource.Text("Write a note first."));
		if (Note.Length > MaxNoteLength) return new DownloadRefused(SharedResource.Format("Keep it under {0} characters.", MaxNoteLength));
		DownloadUrl? Record = await Context.DownloadUrls.AsNoTracking().IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter])
			.FirstOrDefaultAsync(d => d.Id == Id, CancellationToken);
		if (Record is null) return new DownloadRefused(SharedResource.Text("That download no longer exists."));
		Context.DownloadUrlNotes.Add(new DownloadUrlNote
		{
			DownloadUrlId = Id,
			UserId = UserId,
			Culture = Culture,
			Text = Note,
			DateCreated = DateTimeOffset.UtcNow
		});
		await Context.SaveChangesAsync(CancellationToken);
		return new DownloadChanged(Id, Record.Filename);
	}

	/// <summary>Loads the queue statuses, in workflow order.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The statuses by id.</returns>
	public async Task<IReadOnlyList<DownloadLookup>> GetQueueStatusesAsync(CancellationToken CancellationToken) =>
		await Context.PublicationUploadQueueStatuses.AsNoTracking().OrderBy(s => s.Id)
			.Select(s => new DownloadLookup(s.Id, s.Code)).ToListAsync(CancellationToken);

	/// <summary>Resolves thumbnails for the visible page, keeping cover slugs within their language edition.</summary>
	/// <param name="Articles">Articles associated with the visible downloads or submissions.</param>
	/// <param name="SiteId">The current site.</param>
	/// <param name="Culture">The edition whose artwork is available in the current request.</param>
	/// <param name="CancellationToken">Cancels the batched artwork lookup.</param>
	/// <returns>Images by article, omitting cross-edition and missing covers so the UI can use a file icon.</returns>
	internal async Task<IReadOnlyDictionary<DownloadUsage, CoverArticleLookup.Image>> GetCoversAsync(
		IEnumerable<DownloadUsage> Articles, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		Dictionary<DownloadUsage, string> Slugs = Articles.Where(a => a.Culture == Culture && a.CoverSlug is not null)
			.Distinct().ToDictionary(a => a, a => SlugHelper.NormalizeReference(a.CoverSlug!));
		Dictionary<string, CoverArticleLookup.Cover> Covers = await CoverArticleLookup.FindCoversAsync(
			Context, SiteId, Culture, [with(StringComparer.OrdinalIgnoreCase), .. Slugs.Values], CancellationToken);
		Dictionary<DownloadUsage, CoverArticleLookup.Image> Result = [];
		foreach ((DownloadUsage Article, string Slug) in Slugs)
		{
			if (Covers.GetValueOrDefault(Slug)?.Image is CoverArticleLookup.Image Image)
			{
				Result.Add(Article, Image);
			}
		}
		return Result;
	}

	/// <summary>Counts new submissions across every language of the current site without reading transfer details.</summary>
	/// <param name="CancellationToken">Cancels the count if the request ends.</param>
	/// <returns>Submissions still in the initial workflow state.</returns>
	public Task<int> CountSubmittedAsync(CancellationToken CancellationToken) =>
		Context.PublicationUploadQueue.IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter])
			.CountAsync(q => Context.PublicationUploadQueueStatuses.Any(s => s.Id == q.StatusId && s.Code == "SUBMITTED"), CancellationToken);

	/// <summary>Lists one page of this site's submissions in one status, in every language, oldest first.</summary>
	/// <param name="StatusId">The status to list.</param>
	/// <param name="PageNumber">The 1-based page.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page, its total, and the count in each status.</returns>
	public async Task<UploadQueuePage> ListQueueAsync(long StatusId, int PageNumber, CancellationToken CancellationToken)
	{
		IQueryable<PublicationUploadQueue> Site = Context.PublicationUploadQueue.AsNoTracking()
			.IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter]);
		Dictionary<long, int> Counts = await Site.GroupBy(q => q.StatusId)
			.Select(g => new { g.Key, Count = g.Count() })
			.ToDictionaryAsync(g => g.Key, g => g.Count, CancellationToken);
		List<long> Ids = await Site.Where(q => q.StatusId == StatusId)
			.OrderBy(q => q.DateCreated).ThenBy(q => q.Id)
			.Skip((Math.Max(1, PageNumber) - 1) * PageSize).Take(PageSize)
			.Select(q => q.Id).ToListAsync(CancellationToken);
		List<UploadQueueItem> Items = [];
		foreach (long Id in Ids)
		{
			if (await GetQueueItemAsync(Id, CancellationToken) is UploadQueueItem Item) Items.Add(Item);
		}
		return new UploadQueuePage(Items, Counts.GetValueOrDefault(StatusId), Counts);
	}

	/// <summary>Loads one submission of this site, in any language, with its people, status and article.</summary>
	/// <param name="Id">The submission identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The submission, or <see langword="null"/> when this site has none with that id.</returns>
	public async Task<UploadQueueItem?> GetQueueItemAsync(long Id, CancellationToken CancellationToken)
	{
		PublicationUploadQueue? Row = await Context.PublicationUploadQueue.AsNoTracking()
			.IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter])
			.FirstOrDefaultAsync(q => q.Id == Id, CancellationToken);
		if (Row is null) return null;

		DownloadUsage? Article = null;
		if (Row.CanonicalArticleId is Guid ArticleId)
		{
			Article = await Context.ArticleRevisions.AsNoTracking().IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter])
				.Where(a => a.CanonicalArticleId == ArticleId && a.Culture == Row.Culture && a.IsCurrent)
				.Select(a => new DownloadUsage(a.Culture, a.UrlSlug, a.Type, a.Title)
				{
					CoverSlug = ArticleCoverReference.Extract(a.Text)
				})
				.FirstOrDefaultAsync(CancellationToken);
		}

		return new UploadQueueItem
		{
			Id = Row.Id,
			Culture = Row.Culture,
			DownloadUrl = Row.DownloadUrl,
			SitePassword = Row.SitePassword,
			ArchivePassword = Row.ArchivePassword,
			ExemptionCode = await Context.PublicationUploadCopyrightExemptions.Where(e => e.Id == Row.CopyrightExemptionId)
				.Select(e => e.Code).FirstOrDefaultAsync(CancellationToken),
			StatusId = Row.StatusId,
			StatusCode = await Context.PublicationUploadQueueStatuses.Where(s => s.Id == Row.StatusId)
				.Select(s => s.Code).FirstOrDefaultAsync(CancellationToken),
			SubmitterNotes = Row.SubmitterNotes,
			ReviewerNotes = Row.ReviewerNotes,
			RejectionReason = Row.RejectionReason,
			SubmittedBy = await Context.Users.Where(u => u.Id == Row.SubmittedByUserId).Select(u => u.UserName).FirstOrDefaultAsync(CancellationToken),
			SubmittedByUserId = Row.SubmittedByUserId,
			LastUpdatedBy = Row.LastUpdatedByUserId is Guid Reviewer
				? await Context.Users.Where(u => u.Id == Reviewer).Select(u => u.UserName).FirstOrDefaultAsync(CancellationToken)
				: null,
			DateCreated = Row.DateCreated,
			DateStatusChanged = Row.DateStatusChanged,
			Article = Article
		};
	}

	/// <summary>
	/// Records a review of a submission: its status, the reviewer's notes, and (when rejecting) the reason for the member.
	/// <c>DateStatusChanged</c> moves only when the status does.
	/// </summary>
	/// <param name="Id">The submission identifier.</param>
	/// <param name="StatusId">The new status.</param>
	/// <param name="ReviewerNotes">Notes for reviewers.</param>
	/// <param name="RejectionReason">The reason shown to the member; required for REJECTED and cleared otherwise.</param>
	/// <param name="ReviewerId">The reviewing administrator.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The submission id as the changed item, or why it was refused.</returns>
	public async Task<DownloadOutcome> ReviewQueueItemAsync(long Id, long StatusId, string? ReviewerNotes, string? RejectionReason,
		Guid ReviewerId, CancellationToken CancellationToken)
	{
		PublicationUploadQueue? Row = await Context.PublicationUploadQueue.AsNoTracking()
			.IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter])
			.FirstOrDefaultAsync(q => q.Id == Id, CancellationToken);
		if (Row is null) return new DownloadRefused(SharedResource.Text("That submission no longer exists."));
		string? StatusCode = await Context.PublicationUploadQueueStatuses.Where(s => s.Id == StatusId)
			.Select(s => s.Code).FirstOrDefaultAsync(CancellationToken);
		if (StatusCode is null) return new DownloadRefused(SharedResource.Text("Choose a listed status."));
		string? Notes = NullIfBlank(ReviewerNotes);
		string? Reason = StatusCode == RejectedQueueStatus ? NullIfBlank(RejectionReason) : null;
		if (StatusCode == RejectedQueueStatus && Reason is null)
			return new DownloadRefused(SharedResource.Text("Give the member a reason for rejecting it."));
		if (Notes?.Length > MaxNoteLength || Reason?.Length > MaxNoteLength)
			return new DownloadRefused(SharedResource.Format("Keep it under {0} characters.", MaxNoteLength));

		DateTimeOffset? StatusChanged = StatusId == Row.StatusId ? Row.DateStatusChanged : DateTimeOffset.UtcNow;
		await Context.PublicationUploadQueue.IgnoreQueryFilters([WikiWikiWorldDbContext.CultureFilter])
			.Where(q => q.Id == Id)
			.ExecuteUpdateAsync(Set => Set
				.SetProperty(q => q.StatusId, StatusId)
				.SetProperty(q => q.ReviewerNotes, Notes)
				.SetProperty(q => q.RejectionReason, Reason)
				.SetProperty(q => q.LastUpdatedByUserId, ReviewerId)
				.SetProperty(q => q.DateStatusChanged, StatusChanged), CancellationToken);
		return new DownloadChanged(Id, Row.DownloadUrl);
	}

	/// <summary>Checks the fields shared by create and edit, including that chosen statuses exist.</summary>
	/// <param name="Input">The entered values.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A refusal, or <see langword="null"/> when the values are acceptable.</returns>
	private async Task<DownloadRefused?> ValidateAsync(DownloadInput Input, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(Input.Filename)) return new(SharedResource.Text("Enter a filename."));
		if (string.IsNullOrWhiteSpace(Input.MimeType) || !Input.MimeType.Contains('/', StringComparison.Ordinal))
			return new(SharedResource.Text("Enter the MIME type, such as application/pdf."));
		if (Input.FileSizeBytes <= 0) return new(SharedResource.Text("Enter the file size in bytes."));
		if (!DownloadsBoxExtension.IsWebAddress(Input.DownloadUrl)) return new(SharedResource.Text("Enter an http or https download address."));
		if (new[] { Input.Filename, Input.OriginalFilename, Input.MimeType, Input.DownloadUrl }.Any(v => v?.Trim().Length > MaxFieldLength))
			return new(SharedResource.Format("Keep it under {0} characters.", MaxFieldLength));
		if (Input.Description?.Trim().Length > MaxNoteLength)
			return new(SharedResource.Format("Keep it under {0} characters.", MaxNoteLength));
		if (Input.Quality is < 1 or > 5) return new(SharedResource.Text("Quality must be from 1 to 5."));
		if (Input.DownloadUrlStatusId is long Status && !await Context.DownloadUrlStatuses.AnyAsync(s => s.Id == Status, CancellationToken))
			return new(SharedResource.Text("Choose a listed status."));
		if (Input.CopyrightStatusId is long Copyright && !await Context.CopyrightStatuses.AnyAsync(s => s.Id == Copyright, CancellationToken))
			return new(SharedResource.Text("Choose a listed copyright status."));
		return null;
	}

	/// <summary>Finds another active record on this site with the same hash.</summary>
	/// <param name="Hash">The lowercase hash.</param>
	/// <param name="ExceptId">A record to ignore (the one being restored), if any.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>That record's filename, or <see langword="null"/> when there is none.</returns>
	private Task<string?> FindActiveWithHashAsync(string Hash, long? ExceptId, CancellationToken CancellationToken) =>
		Context.DownloadUrls.AsNoTracking()
			.Where(d => d.HashSha256 == Hash && d.Id != ExceptId)
			.Select(d => d.Filename).FirstOrDefaultAsync(CancellationToken);

	/// <summary>Trims a value and turns an empty one into <see langword="null"/>.</summary>
	/// <param name="Value">The entered value.</param>
	/// <returns>The trimmed value, or <see langword="null"/>.</returns>
	private static string? NullIfBlank(string? Value) => string.IsNullOrWhiteSpace(Value) ? null : Value.Trim();

	/// <summary>Matches a lowercase SHA-256 in hexadecimal.</summary>
	/// <returns>The compiled pattern.</returns>
	[GeneratedRegex("^[0-9a-f]{64}$")]
	private static partial Regex Sha256Hex();

	/// <summary>Matches a <c>{{DownloadsBox …}}</c> directive and captures what it cites.</summary>
	/// <returns>The compiled pattern.</returns>
	[GeneratedRegex(@"\{\{DownloadsBox\s+(?<Hash>[^}\r\n]+?)\s*\}\}")]
	private static partial Regex DownloadsBoxLine();
}
