using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;

namespace WikiWikiWorld.Web.Controllers.Api;

/// <summary>
/// Lets an administrator's API client manage the download records <c>{{DownloadsBox &lt;hash&gt;}}</c> shows, as
/// <c>/wiki:admin/downloads</c> does. A record's hash never changes, because articles cite it: to replace a file, create a
/// record with the new hash, point the articles' boxes at it through <c>PUT api/article/{slug}</c>, then delete the old one.
/// </summary>
/// <param name="SiteResolverService">Resolves the site a new record belongs to.</param>
/// <param name="Downloads">Reads and changes download records with the same rules as the admin pages.</param>
/// <param name="UserManager">Finds the account named as a record's uploader.</param>
[Route("api/downloads")]
[ApiController]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = nameof(Permission.ManageDownloads))]
public sealed class DownloadApiController(SiteResolverService SiteResolverService, DownloadAdminService Downloads,
	UserManager<User> UserManager) : ControllerBase
{
	/// <summary>
	/// Lists one page of this site's download records, newest first.
	/// </summary>
	/// <param name="Search">Text in the filename or original filename, or the start of a hash.</param>
	/// <param name="Deleted">List deleted records instead of active ones.</param>
	/// <param name="Page">The 1-based page of 50 records.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page and the total number of matching records.</returns>
	[HttpGet]
	[ProducesResponseType<DownloadPage>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	public async Task<DownloadPage> ListAsync([FromQuery] string? Search, [FromQuery] bool Deleted, [FromQuery] int Page,
		CancellationToken CancellationToken) =>
		await Downloads.ListAsync(Search, StatusId: null, Deleted, Math.Max(1, Page), CancellationToken);

	/// <summary>
	/// Gets one record, deleted or not, with the current articles whose boxes cite its hash.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the record; 404 when this site has no record with that id.</returns>
	[HttpGet("{Id:long}")]
	[ProducesResponseType<DownloadApiRecord>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> GetAsync(long Id, CancellationToken CancellationToken) =>
		await ReadAsync(Id, CancellationToken) is DownloadApiRecord Record ? Ok(Record) : NotFound("That download does not exist.");

	/// <summary>
	/// Creates a download record for this site. The account named by <see cref="DownloadApiInput.UploadedByUserName"/> is
	/// shown publicly as "Provided by"; without one, the caller is.
	/// </summary>
	/// <param name="Input">The record's values, including the file's SHA-256 as 64 hexadecimal digits.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>201 with the new record; 400 when a value is invalid, the uploader does not exist, or another active record already has the hash.</returns>
	[HttpPost]
	[Consumes("application/json")]
	[ProducesResponseType<DownloadApiRecord>(StatusCodes.Status201Created)]
	[ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	public async Task<IActionResult> CreateAsync(DownloadApiInput Input, CancellationToken CancellationToken)
	{
		Guid? UserId = PermissionService.GetUserId(User);
		if (UserId is null) return Unauthorized();
		Guid? UploaderId = await FindUploaderAsync(Input.UploadedByUserName);
		if (UploaderId == Guid.Empty) return BadRequest($"There is no account named {Input.UploadedByUserName!.Trim()}.");

		UseEnglishMessages();
		(int SiteId, string _) = SiteResolverService.ResolveSiteAndCulture();
		return await Downloads.CreateAsync(SiteId, Input, UploaderId ?? UserId.Value, CancellationToken) switch
		{
			DownloadChanged Changed => Created($"/api/downloads/{Changed.Id}", await ReadAsync(Changed.Id, CancellationToken)),
			DownloadRefused Refused => BadRequest(Refused.Message),
			null => throw new InvalidOperationException("CreateAsync returned no outcome.")
		};
	}

	/// <summary>
	/// Replaces a record's details with the values sent; fields left out are cleared. The hash cannot change: send the
	/// record's own hash or none. <see cref="DownloadApiInput.UploadedByUserName"/> changes "Provided by" when sent and
	/// leaves it unchanged when left out.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="Input">The record's values.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the changed record; 400 when a value is invalid, the hash differs or the uploader does not exist; 404 when there is no such record.</returns>
	[HttpPut("{Id:long}")]
	[Consumes("application/json")]
	[ProducesResponseType<DownloadApiRecord>(StatusCodes.Status200OK)]
	[ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UpdateAsync(long Id, DownloadApiInput Input, CancellationToken CancellationToken)
	{
		if (await Downloads.GetAsync(Id, CancellationToken) is not DownloadDetail Existing) return NotFound("That download does not exist.");
		if (!string.IsNullOrWhiteSpace(Input.HashSha256)
			&& !string.Equals(Input.HashSha256.Trim(), Existing.Record.HashSha256, StringComparison.OrdinalIgnoreCase))
		{
			return BadRequest("A download's hash cannot change, because articles cite it. Create a record with the new hash, point the articles' boxes at it, then delete this one.");
		}
		Guid? UploaderId = await FindUploaderAsync(Input.UploadedByUserName);
		if (UploaderId == Guid.Empty) return BadRequest($"There is no account named {Input.UploadedByUserName!.Trim()}.");

		UseEnglishMessages();
		return await Downloads.UpdateAsync(Id, Input, CancellationToken, UploaderId) switch
		{
			DownloadChanged Changed => Ok(await ReadAsync(Changed.Id, CancellationToken)),
			DownloadRefused Refused => BadRequest(Refused.Message),
			null => throw new InvalidOperationException("UpdateAsync returned no outcome.")
		};
	}

	/// <summary>
	/// Deletes a record: its boxes show "Download file not available" from the next page rendered. It can be restored.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the deleted record; 400 when it is already deleted; 404 when there is no such record.</returns>
	[HttpDelete("{Id:long}")]
	[ProducesResponseType<DownloadApiRecord>(StatusCodes.Status200OK)]
	[ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> DeleteAsync(long Id, CancellationToken CancellationToken)
	{
		if (await Downloads.GetAsync(Id, CancellationToken) is null) return NotFound("That download does not exist.");

		UseEnglishMessages();
		return await Downloads.DeleteAsync(Id, CancellationToken) switch
		{
			DownloadChanged Changed => Ok(await ReadAsync(Changed.Id, CancellationToken)),
			DownloadRefused Refused => BadRequest(Refused.Message),
			null => throw new InvalidOperationException("DeleteAsync returned no outcome.")
		};
	}

	/// <summary>
	/// Restores a deleted record, unless another active record now has its hash.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the restored record; 400 when it is not deleted or its hash is taken; 404 when there is no such record.</returns>
	[HttpPost("{Id:long}/restore")]
	[ProducesResponseType<DownloadApiRecord>(StatusCodes.Status200OK)]
	[ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> RestoreAsync(long Id, CancellationToken CancellationToken)
	{
		if (await Downloads.GetAsync(Id, CancellationToken) is null) return NotFound("That download does not exist.");

		UseEnglishMessages();
		return await Downloads.RestoreAsync(Id, CancellationToken) switch
		{
			DownloadChanged Changed => Ok(await ReadAsync(Changed.Id, CancellationToken)),
			DownloadRefused Refused => BadRequest(Refused.Message),
			null => throw new InvalidOperationException("RestoreAsync returned no outcome.")
		};
	}

	/// <summary>
	/// Records that a link checker just asked the host about the record's address. The server stamps the time, so
	/// <c>DateLinkChecked</c> moves on every check and <c>DateLinkOnline</c> only when the file was online.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="Input">What the host reported.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the record; 404 when there is no such record.</returns>
	[HttpPost("{Id:long}/link-check")]
	[Consumes("application/json")]
	[ProducesResponseType<DownloadApiRecord>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> RecordLinkCheckAsync(long Id, DownloadLinkCheckInput Input, CancellationToken CancellationToken)
	{
		UseEnglishMessages();
		return await Downloads.RecordLinkCheckAsync(Id, Input.Online, CancellationToken) switch
		{
			DownloadChanged Changed => Ok(await ReadAsync(Changed.Id, CancellationToken)),
			DownloadRefused => NotFound("That download does not exist."),
			null => throw new InvalidOperationException("RecordLinkCheckAsync returned no outcome.")
		};
	}

	/// <summary>
	/// Finds the account a request names as uploader. A leading <c>@</c> is ignored, and deleted accounts do not count.
	/// </summary>
	/// <param name="UserName">The username sent, if any.</param>
	/// <returns>The account's id; <see langword="null"/> when no name was sent; <see cref="Guid.Empty"/> when no such account exists.</returns>
	private async Task<Guid?> FindUploaderAsync(string? UserName)
	{
		if (string.IsNullOrWhiteSpace(UserName)) return null;
		User? Account = await UserManager.FindByNameAsync(UserName.Trim().TrimStart('@'));
		return Account is { DateDeleted: null } ? Account.Id : Guid.Empty;
	}

	/// <summary>
	/// Makes the service's refusal messages English. API responses are an English contract (PROJECT.md), and resource
	/// keys are the English text, so the invariant culture yields them unchanged.
	/// </summary>
	private static void UseEnglishMessages() => CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

	/// <summary>
	/// Loads a record with the articles citing its hash and shapes it for the API.
	/// </summary>
	/// <param name="Id">The record identifier.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The record, or <see langword="null"/> when this site has none with that id.</returns>
	private async Task<DownloadApiRecord?> ReadAsync(long Id, CancellationToken CancellationToken)
	{
		if (await Downloads.GetAsync(Id, CancellationToken) is not DownloadDetail Detail) return null;
		DownloadUrl Record = Detail.Record;
		IReadOnlyList<DownloadUsage> UsedBy = (await Downloads.GetUsageAsync(CancellationToken)).GetValueOrDefault(Record.HashSha256) ?? [];
		return new DownloadApiRecord
		{
			Id = Record.Id,
			HashSha256 = Record.HashSha256,
			Filename = Record.Filename,
			OriginalFilename = Record.OriginalFilename,
			MimeType = Record.MimeType,
			FileSizeBytes = Record.FileSizeBytes,
			DownloadUrl = Record.DownloadUrls,
			Quality = Record.Quality,
			NeedsOcr = Record.NeedsOcr,
			IsComplete = Record.IsComplete,
			Description = Record.Description,
			CopyrightStatusId = Record.CopyrightStatusId,
			DownloadUrlStatusId = Record.DownloadUrlStatusId,
			UploadedByUserName = Detail.UploadedByUserName,
			DateCreated = Record.DateCreated,
			DateModified = Record.DateModified,
			DateDeleted = Record.DateDeleted,
			DateLinkChecked = Record.DateLinkChecked,
			DateLinkOnline = Record.DateLinkOnline,
			UsedBy = [.. UsedBy.Select(Usage => new DownloadApiUsage(Usage.Culture, Usage.UrlSlug, Usage.Title))]
		};
	}
}

/// <summary>The body of <c>POST api/downloads</c> and <c>PUT api/downloads/{id}</c>: the admin form's values and the uploader.</summary>
public sealed record DownloadApiInput : DownloadInput
{
	/// <summary>
	/// Gets the username to show as "Provided by", such as <c>Magzilla</c>. On create, the caller is used when it is left
	/// out; on update, the uploader is left unchanged.
	/// </summary>
	public string? UploadedByUserName { get; init; }
}

/// <summary>The body of <c>POST api/downloads/{id}/link-check</c>: what the file's host reported.</summary>
public sealed record DownloadLinkCheckInput
{
	/// <summary>Gets whether the host reported the file online and downloadable.</summary>
	public required bool Online { get; init; }
}

/// <summary>A download record as the API returns it.</summary>
public sealed record DownloadApiRecord
{
	/// <summary>Gets the record identifier.</summary>
	public required long Id { get; init; }

	/// <summary>Gets the file's SHA-256, lowercase; articles cite it as <c>{{DownloadsBox &lt;hash&gt;}}</c>.</summary>
	public required string HashSha256 { get; init; }

	/// <summary>Gets the filename shown in the box.</summary>
	public required string Filename { get; init; }

	/// <summary>Gets the file's original filename.</summary>
	public required string OriginalFilename { get; init; }

	/// <summary>Gets the MIME type, such as <c>application/pdf</c>.</summary>
	public required string MimeType { get; init; }

	/// <summary>Gets the file size in bytes.</summary>
	public required long FileSizeBytes { get; init; }

	/// <summary>Gets the address the download button opens.</summary>
	public string? DownloadUrl { get; init; }

	/// <summary>Gets the scan quality from 1 (poor) to 5 (best), if assessed.</summary>
	public int? Quality { get; init; }

	/// <summary>Gets whether the file still needs OCR, if known.</summary>
	public bool? NeedsOcr { get; init; }

	/// <summary>Gets whether the file holds the complete issue, if known.</summary>
	public bool? IsComplete { get; init; }

	/// <summary>Gets the description for administrators, if any.</summary>
	public string? Description { get; init; }

	/// <summary>Gets the <c>CopyrightStatus</c> row, if set.</summary>
	public long? CopyrightStatusId { get; init; }

	/// <summary>Gets the <c>DownloadUrlStatus</c> row, if set; a <c>REJECTED</c> record is not offered in boxes.</summary>
	public long? DownloadUrlStatusId { get; init; }

	/// <summary>Gets the username shown as "Provided by", if the account still exists.</summary>
	public string? UploadedByUserName { get; init; }

	/// <summary>Gets when the record was created.</summary>
	public required DateTimeOffset DateCreated { get; init; }

	/// <summary>Gets when the record was last changed, if it was.</summary>
	public DateTimeOffset? DateModified { get; init; }

	/// <summary>Gets when the record was deleted, if it is.</summary>
	public DateTimeOffset? DateDeleted { get; init; }

	/// <summary>Gets when a link check last asked the host about the address, whatever it found; <see langword="null"/> when never.</summary>
	public DateTimeOffset? DateLinkChecked { get; init; }

	/// <summary>
	/// Gets when a link check last found the file online; <see langword="null"/> when none has. Earlier than
	/// <see cref="DateLinkChecked"/> means the file has been offline since.
	/// </summary>
	public DateTimeOffset? DateLinkOnline { get; init; }

	/// <summary>Gets the current articles, in any language, whose boxes cite this hash.</summary>
	public required IReadOnlyList<DownloadApiUsage> UsedBy { get; init; }
}

/// <summary>A current article whose <c>{{DownloadsBox}}</c> cites a record's hash.</summary>
/// <param name="Culture">The article's language code.</param>
/// <param name="UrlSlug">The article's slug.</param>
/// <param name="Title">The article title.</param>
public sealed record DownloadApiUsage(string Culture, string UrlSlug, string Title);
