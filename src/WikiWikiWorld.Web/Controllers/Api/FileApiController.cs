using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Security.Claims;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Web.Services;

namespace WikiWikiWorld.Web.Controllers.Api;

/// <summary>
/// API controller for file upload and metadata retrieval.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="FileUploadStorageService">The file upload storage service.</param>
/// <param name="CacheVersions">Invalidates cached references when a file replacement commits.</param>
[Route("api/file")]
[ApiController]
[Produces("application/json")]
public sealed class FileApiController(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService,
	FileUploadStorageService FileUploadStorageService,
	EditionCacheVersions CacheVersions) : ControllerBase
{
	/// <summary>
	/// Uploads a new image or MP4 revision and invalidates cached references in the file article’s edition after commit.
	/// </summary>
	/// <param name="UrlSlug">The URL slug of the article.</param>
	/// <param name="File">The replacement file, matching any current revision's media type.</param>
	/// <param name="Source">The optional source of the file.</param>
	/// <param name="RevisionReason">The optional reason for the revision.</param>
	/// <param name="Culture">The culture of the source/revision reason (required if either is provided).</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The CanonicalFileId of the newly created file revision, or 403 when the file's page is locked to roles the account lacks.</returns>
	[HttpPost("{UrlSlug}")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[Consumes("multipart/form-data")]
	[ProducesResponseType<FileUploadResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
	[ProducesResponseType(typeof(string), StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(typeof(string), StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UploadFile(
		string UrlSlug,
		[FromForm] IFormFile File,
		[FromForm] string? Source,
		[FromForm] string? RevisionReason,
		[FromForm] string? Culture,
		CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(UrlSlug))
		{
			return BadRequest("URL slug is required.");
		}

		// File slugs are stored without the "file:" namespace; accept the prefixed form and store the bare slug.
		UrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);

		if (File is null || File.Length == 0)
		{
			return BadRequest("No file was uploaded.");
		}

		if ((!string.IsNullOrWhiteSpace(Source) || !string.IsNullOrWhiteSpace(RevisionReason)) && string.IsNullOrWhiteSpace(Culture))
		{
			return BadRequest("Culture is required when providing a Source or RevisionReason.");
		}

		if (!FileUploadStorageService.CanStageUpload(File, out string ValidationError))
		{
			return BadRequest(ValidationError);
		}

		string? UserId = User.Claims.FirstOrDefault(C => C.Type == ClaimTypes.NameIdentifier)?.Value;
		if (!Guid.TryParse(UserId, out Guid ParsedUserId))
		{
			return Unauthorized("User ID not found in token.");
		}

		(int SiteId, string ResolvedCulture) = SiteResolverService.ResolveSiteAndCulture();

		ArticleRevisionsBySlugSpec Spec = new(UrlSlug, IsCurrent: true);
		ArticleRevision? CurrentArticle = await Context.EditionArticles.WithSpecification(Spec).FirstOrDefaultAsync(CancellationToken);

		if (CurrentArticle is null)
		{
			return NotFound("Article not found.");
		}

		if (CurrentArticle.Type != ArticleType.File || CurrentArticle.CanonicalFileId is null)
		{
			return BadRequest("Article is not a file article or is missing a canonical file ID.");
		}

		Guid CanonicalFileId = CurrentArticle.CanonicalFileId.Value;
		string FinalCulture = string.IsNullOrWhiteSpace(Culture) ? ResolvedCulture : Culture;
		string FinalRevisionReason = string.IsNullOrWhiteSpace(RevisionReason) ? "API upload" : RevisionReason;
		StagedFileUpload? StagedUpload = null;
		int NewRevisionId = 0;

		try
		{
			StagedUpload = await FileUploadStorageService.StageUploadedFileAsync(File, SiteId, CanonicalFileId, CancellationToken);

			IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

			FileUploadResponse Response = await Strategy.ExecuteAsync(async CT =>
			{
				await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

				await ArticleLockRules.EnsureMayEditAsync(Context, CurrentArticle.CanonicalArticleId, ParsedUserId, CT);

				FileRevision? CurrentFile = await Context.FileRevisions
					.Where(f => f.CanonicalFileId == CanonicalFileId && f.IsCurrent == true)
					.FirstOrDefaultAsync(CT);

				if (CurrentFile is not null)
				{
					if ((CurrentFile.Type == FileType.Video) != (StagedUpload.Type == FileType.Video))
					{
						throw new VideoUploadException("Replace the file with the same media type. Create a new File article for a different type.");
					}
					CurrentFile.IsCurrent = false;
					Context.FileRevisions.Update(CurrentFile);
				}

				FileRevision NewFile = new()
				{
					CanonicalFileId = CanonicalFileId,
					StagingUploadId = StagedUpload.StagingUploadId,
					Type = StagedUpload.Type,
					Filename = StagedUpload.OriginalFileName,
					MimeType = StagedUpload.ContentType,
					FileSizeBytes = StagedUpload.FileSizeBytes,
					ImageWidthPixels = StagedUpload.ImageWidthPixels > 0 ? StagedUpload.ImageWidthPixels : null,
					ImageHeightPixels = StagedUpload.ImageHeightPixels > 0 ? StagedUpload.ImageHeightPixels : null,
					Source = Source,
					RevisionReason = FinalRevisionReason,
					SourceAndRevisionReasonCulture = FinalCulture,
					CreatedByUserId = ParsedUserId,
					DateCreated = DateTimeOffset.UtcNow,
					IsCurrent = true
				};

				Context.FileRevisions.Add(NewFile);

				await Context.SaveChangesAsync(CT);

				await Transaction.CommitAsync(CT);
				CacheVersions.Invalidate(CurrentArticle.SiteId, CurrentArticle.Culture);

				// The revision id is assigned by SaveChanges; finalization (below) needs it
				// to place the file at its per-revision path.
				NewRevisionId = NewFile.Id;

				return new FileUploadResponse(
					CanonicalFileId,
					StagedUpload.OriginalFileName,
					StagedUpload.ContentType,
					StagedUpload.FileSizeBytes,
					StagedUpload.ImageWidthPixels > 0 ? StagedUpload.ImageWidthPixels : null,
					StagedUpload.ImageHeightPixels > 0 ? StagedUpload.ImageHeightPixels : null);
			}, CancellationToken);

			try
			{
				FileUploadStorageService.FinalizeStagedUpload(StagedUpload, SiteId, NewRevisionId);
			}
			catch (Exception Ex)
			{
				return StatusCode(StatusCodes.Status202Accepted, $"Upload metadata was saved, but file finalization is pending recovery: {Ex.Message}");
			}

			return Ok(Response);
		}
		catch (ArticleRevisionWorkflowException Failure) when (Failure.Kind == ArticleRevisionWorkflowFailureKind.Locked)
		{
			await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
			return StatusCode(StatusCodes.Status403Forbidden, Failure.Message);
		}
		catch (VideoUploadException Failure)
		{
			await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
			return BadRequest(Failure.Message);
		}
		catch (Exception)
		{
			await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
			throw;
		}
	}

	/// <summary>
	/// Gets metadata for the file article identified by the given slug.
	/// </summary>
	/// <remarks>
	/// Only the most recent (current) revision is returned; retrieving older
	/// revisions is not supported yet. The <see cref="FileMetadataResponse.Url"/>
	/// is populated for image and MP4 revisions.
	/// </remarks>
	/// <param name="UrlSlug">The URL slug of the file article.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The current file revision metadata.</returns>
	[HttpGet("{UrlSlug}")]
	[ProducesResponseType<FileMetadataResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> GetFileMetadata(string UrlSlug, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(UrlSlug))
		{
			return BadRequest("URL slug is required.");
		}

		ArticleRevisionsBySlugSpec Spec = new(ArticleUrlHelper.NormalizeLookupSlug(UrlSlug), IsCurrent: true);
		ArticleRevision? CurrentArticle = await Context.EditionArticles.WithSpecification(Spec).FirstOrDefaultAsync(CancellationToken);

		if (CurrentArticle is null || CurrentArticle.Type != ArticleType.File || CurrentArticle.CanonicalFileId is null)
		{
			return NotFound("File not found.");
		}

		FileRevision? FileRevision = await Context.FileRevisions
			.AsNoTracking()
			.Where(F => F.CanonicalFileId == CurrentArticle.CanonicalFileId.Value && F.IsCurrent == true)
			.FirstOrDefaultAsync(CancellationToken);

		if (FileRevision is null)
		{
			return NotFound("File not found.");
		}

		string? Url = FileRevision.Type == FileType.Image2D
			|| (FileRevision.Type == FileType.Video && VideoFileHelper.IsMp4(FileRevision.Filename))
			? ImageUrlHelper.BuildImageUrl(CurrentArticle.SiteId, FileRevision.CanonicalFileId, FileRevision.Id, FileRevision.Filename)
			: null;

		return Ok(new FileMetadataResponse(
			FileRevision.Filename,
			FileRevision.MimeType,
			FileRevision.FileSizeBytes,
			FileRevision.Type,
			FileRevision.Source,
			FileRevision.ImageWidthPixels,
			FileRevision.ImageHeightPixels,
			FileRevision.DateCreated,
			Url));
	}
}

/// <summary>
/// Response for a successful file upload.
/// </summary>
/// <param name="CanonicalFileId">The canonical file identifier.</param>
/// <param name="Filename">The original filename.</param>
/// <param name="MimeType">The MIME type.</param>
/// <param name="FileSizeBytes">The file size in bytes.</param>
/// <param name="ImageWidthPixels">The width of the image in pixels, if applicable.</param>
/// <param name="ImageHeightPixels">The height of the image in pixels, if applicable.</param>
public sealed record FileUploadResponse(Guid CanonicalFileId, string Filename, string MimeType, long FileSizeBytes, int? ImageWidthPixels, int? ImageHeightPixels);

/// <summary>
/// Response for file metadata retrieval. Describes only the most recent
/// (current) revision; older revisions are not exposed. Internal identifiers
/// (the database row id and the canonical file id) are deliberately omitted —
/// the slug is the public key for a file article.
/// </summary>
/// <param name="Filename">The filename.</param>
/// <param name="MimeType">The MIME type.</param>
/// <param name="FileSizeBytes">The file size in bytes.</param>
/// <param name="Type">The file type.</param>
/// <param name="Source">The file source, if any.</param>
/// <param name="ImageWidthPixels">The width of the image in pixels, if applicable.</param>
/// <param name="ImageHeightPixels">The height of the image in pixels, if applicable.</param>
/// <param name="DateCreated">The creation date.</param>
/// <param name="Url">
/// The site-relative URL for image and MP4 revisions. Other file types return <c>null</c>.
/// </param>
public sealed record FileMetadataResponse(
	string Filename,
	string MimeType,
	long FileSizeBytes,
	FileType Type,
	string? Source,
	int? ImageWidthPixels,
	int? ImageHeightPixels,
	DateTimeOffset DateCreated,
	string? Url);
