using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Permanently deletes the newest revision of an article or of an uploaded file and makes the revision before it
/// current again. This is the one delete that keeps nothing: the row (and, for files, the bytes) are gone.
/// </summary>
/// <remarks>
/// <para>Only the newest revision may go, so history stays a contiguous record of what readers saw; calling again removes
/// the next one. The caller names the revision it showed the administrator, and the purge is refused when that is no
/// longer the newest, so an edit or upload made meanwhile is never deleted unseen. The last remaining revision is never
/// purged; deleting the whole article is the soft delete's job.</para>
/// <para>Soft-deleted revisions (left by a revert) are invisible to readers and history, so they neither count as the
/// newest revision nor are restored.</para>
/// <para>Identifiers come from SQLite <c>AUTOINCREMENT</c> keys, so a purged revision's id and image URL are never reused.</para>
/// </remarks>
/// <param name="Context">The request's site- and culture-filtered database context.</param>
/// <param name="Storage">Locates and deletes a file revision's bytes.</param>
/// <param name="CacheVersions">Invalidates rendered articles and home grids for affected editions after commit.</param>
/// <param name="Logger">Records each purge, since the database keeps no trace of it.</param>
public sealed class RevisionPurgeService(
	WikiWikiWorldDbContext Context,
	FileUploadStorageService Storage,
	EditionCacheVersions CacheVersions,
	ILogger<RevisionPurgeService> Logger)
{
	/// <summary>
	/// Reads what purging an article's newest revision would do, for the confirmation page.
	/// </summary>
	/// <param name="CanonicalArticleId">The article's stable identity in this edition.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The newest and next revision, or <see langword="null"/> when the article has no visible revisions.</returns>
	public async Task<ArticleRevisionPurgePreview?> PreviewArticleAsync(Guid CanonicalArticleId, CancellationToken CancellationToken)
	{
		List<ArticleRevision> Newest = await NewestArticleRevisions(CanonicalArticleId).AsNoTracking().ToListAsync(CancellationToken);
		return Newest.Count == 0 ? null : new(Newest[0], Newest.ElementAtOrDefault(1));
	}

	/// <summary>
	/// Reads what purging a file's newest upload would do, for the confirmation page.
	/// </summary>
	/// <param name="CanonicalFileId">The file's stable identity.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The newest and next upload, or <see langword="null"/> when the file has no visible revisions.</returns>
	public async Task<FileRevisionPurgePreview?> PreviewFileAsync(Guid CanonicalFileId, CancellationToken CancellationToken)
	{
		List<FileRevision> Newest = await NewestFileRevisions(CanonicalFileId).AsNoTracking().ToListAsync(CancellationToken);
		return Newest.Count == 0 ? null : new(Newest[0], Newest.ElementAtOrDefault(1));
	}

	/// <summary>
	/// Permanently deletes an article's newest revision, with its category memberships, and makes the previous visible
	/// revision current at its own address.
	/// </summary>
	/// <param name="CanonicalArticleId">The article's stable identity in this edition.</param>
	/// <param name="RevisionId">The revision the administrator confirmed; it must still be the newest and current.</param>
	/// <param name="ActingUserId">The administrator, recorded in the log.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The revision that is now current.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">
	/// <see cref="ArticleRevisionWorkflowFailureKind.NotFound"/> when the article has no visible revisions;
	/// <see cref="ArticleRevisionWorkflowFailureKind.Conflict"/> when <paramref name="RevisionId"/> is no longer the newest
	/// current revision, or another article now holds the previous revision's address;
	/// <see cref="ArticleRevisionWorkflowFailureKind.Invalid"/> when it is the only revision.
	/// </exception>
	public async Task<ArticleRevision> PurgeNewestArticleRevisionAsync(Guid CanonicalArticleId, int RevisionId, Guid ActingUserId, CancellationToken CancellationToken)
	{
		ArticleRevision? Restored = null;
		ArticleRevision? Purged = null;
		IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

		await Strategy.ExecuteAsync(async CT =>
		{
			await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

			List<ArticleRevision> Newest = await NewestArticleRevisions(CanonicalArticleId).AsTracking().ToListAsync(CT);
			if (Newest.Count == 0) throw ArticleRevisionWorkflowException.NotFound("Article not found.");

			Purged = Newest[0];
			if (Purged.Id != RevisionId || !Purged.IsCurrent)
				throw ArticleRevisionWorkflowException.Conflict("The article has changed since you looked. Review its newest revision again.");
			if (Newest.Count < 2)
				throw ArticleRevisionWorkflowException.Invalid("This is the article's only revision. Delete the article instead.");

			Restored = Newest[1];
			// A move in the purged revision hands the old address back; it must still be free.
			if (!Restored.UrlSlug.Equals(Purged.UrlSlug, StringComparison.OrdinalIgnoreCase))
			{
				Guid RestoredArticleId = Restored.CanonicalArticleId;
				bool AddressTaken = await Context.ArticleRevisions
					.WithSpecification(new ArticleRevisionsBySlugSpec(Restored.UrlSlug, IsCurrent: true))
					.AnyAsync(Other => Other.CanonicalArticleId != RestoredArticleId, CT);
				if (AddressTaken)
					throw ArticleRevisionWorkflowException.Conflict($"Another article now uses /{Restored.UrlSlug}, the address the previous revision would restore.");
			}

			Context.ArticleRevisions.Remove(Purged);
			Restored.IsCurrent = true;
			await Context.SaveChangesAsync(CT);
			await Transaction.CommitAsync(CT);
			CacheVersions.Invalidate(Purged.SiteId, Purged.Culture);
		}, CancellationToken);

		Logger.LogWarning("User {UserId} permanently deleted revision {RevisionId} of article {CanonicalArticleId} (/{UrlSlug}); revision {RestoredRevisionId} is current again.",
			ActingUserId, Purged!.Id, CanonicalArticleId, Purged.UrlSlug, Restored!.Id);
		return Restored;
	}

	/// <summary>
	/// Permanently deletes a file's newest upload, then its bytes and every copy made from them, and makes the previous
	/// upload current.
	/// </summary>
	/// <remarks>
	/// The row goes first, in a transaction; the bytes are removed after commit, so a failure on disk can leave
	/// unreferenced bytes (reported in the result) but never a revision without its file. The file's article revisions
	/// are unchanged.
	/// </remarks>
	/// <param name="CanonicalFileId">The file's stable identity.</param>
	/// <param name="RevisionId">The upload the administrator confirmed; it must still be the newest and current.</param>
	/// <param name="ActingUserId">The administrator, recorded in the log.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The upload that is now current and any paths that could not be deleted.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">
	/// <see cref="ArticleRevisionWorkflowFailureKind.NotFound"/> when the file has no visible revisions;
	/// <see cref="ArticleRevisionWorkflowFailureKind.Conflict"/> when <paramref name="RevisionId"/> is no longer the newest
	/// current upload; <see cref="ArticleRevisionWorkflowFailureKind.Invalid"/> when it is the only upload.
	/// </exception>
	public async Task<FileRevisionPurgeResult> PurgeNewestFileRevisionAsync(Guid CanonicalFileId, int RevisionId, Guid ActingUserId, CancellationToken CancellationToken)
	{
		FileRevision? Restored = null;
		FileRevision? Purged = null;
		List<(int SiteId, string Culture)> Editions = [];
		IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

		await Strategy.ExecuteAsync(async CT =>
		{
			await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

			List<FileRevision> Newest = await NewestFileRevisions(CanonicalFileId).AsTracking().ToListAsync(CT);
			if (Newest.Count == 0) throw ArticleRevisionWorkflowException.NotFound("File not found.");

			Purged = Newest[0];
			if (Purged.Id != RevisionId || Purged.IsCurrent != true)
				throw ArticleRevisionWorkflowException.Conflict("The file has changed since you looked. Review its newest upload again.");
			if (Newest.Count < 2)
				throw ArticleRevisionWorkflowException.Invalid("This is the file's only upload. Delete the file article instead.");

			Restored = Newest[1];
			// Bytes live under each site whose articles carry the file, and those editions' renders may embed it.
			Editions = [.. (await Context.ArticleRevisions
				.IgnoreQueryFilters([WikiWikiWorldDbContext.SoftDeleteFilter, WikiWikiWorldDbContext.SiteFilter, WikiWikiWorldDbContext.CultureFilter])
				.Where(Article => Article.CanonicalFileId == CanonicalFileId)
				.Select(Article => new { Article.SiteId, Article.Culture })
				.Distinct()
				.ToListAsync(CT))
				.Select(Edition => (Edition.SiteId, Edition.Culture))];

			Context.FileRevisions.Remove(Purged);
			Restored.IsCurrent = true;
			await Context.SaveChangesAsync(CT);
			await Transaction.CommitAsync(CT);
		}, CancellationToken);

		List<string> Undeleted = [];
		foreach (int SiteId in Editions.Select(Edition => Edition.SiteId).Distinct())
			Undeleted.AddRange(Storage.DeleteRevisionFiles(SiteId, CanonicalFileId, Purged!.Id, Purged.Filename));
		foreach ((int SiteId, string Culture) in Editions)
			CacheVersions.Invalidate(SiteId, Culture);

		Logger.LogWarning("User {UserId} permanently deleted upload {RevisionId} ({Filename}) of file {CanonicalFileId}; upload {RestoredRevisionId} is current again.",
			ActingUserId, Purged!.Id, Purged.Filename, CanonicalFileId, Restored!.Id);
		if (Undeleted.Count > 0)
			Logger.LogError("Purged upload {RevisionId} of file {CanonicalFileId} left files that could not be deleted: {Paths}",
				Purged.Id, CanonicalFileId, Undeleted);
		return new(Restored, Undeleted);
	}

	/// <summary>
	/// Selects an article's two newest visible revisions in history order (newest first, ties by id).
	/// </summary>
	/// <param name="CanonicalArticleId">The article's stable identity in this edition.</param>
	/// <returns>An untracked-by-default query; callers choose tracking.</returns>
	private IQueryable<ArticleRevision> NewestArticleRevisions(Guid CanonicalArticleId) => Context.ArticleRevisions
		.Where(Revision => Revision.CanonicalArticleId == CanonicalArticleId)
		.OrderByDescending(Revision => Revision.DateCreated)
		.ThenByDescending(Revision => Revision.Id)
		.Take(2);

	/// <summary>
	/// Selects a file's two newest visible uploads in the order the file history shows them.
	/// </summary>
	/// <param name="CanonicalFileId">The file's stable identity.</param>
	/// <returns>A query; callers choose tracking.</returns>
	private IQueryable<FileRevision> NewestFileRevisions(Guid CanonicalFileId) => Context.FileRevisions
		.Where(Revision => Revision.CanonicalFileId == CanonicalFileId)
		.OrderByDescending(Revision => Revision.DateCreated)
		.ThenByDescending(Revision => Revision.Id)
		.Take(2);
}

/// <summary>What purging an article's newest revision would remove and restore.</summary>
/// <param name="Newest">The revision that would be deleted.</param>
/// <param name="Previous">The revision that would become current, or <see langword="null"/> when there is none (purge refused).</param>
public sealed record class ArticleRevisionPurgePreview(ArticleRevision Newest, ArticleRevision? Previous);

/// <summary>What purging a file's newest upload would remove and restore.</summary>
/// <param name="Newest">The upload that would be deleted.</param>
/// <param name="Previous">The upload that would become current, or <see langword="null"/> when there is none (purge refused).</param>
public sealed record class FileRevisionPurgePreview(FileRevision Newest, FileRevision? Previous);

/// <summary>The outcome of purging a file's newest upload.</summary>
/// <param name="Restored">The upload that is now current.</param>
/// <param name="UndeletedPaths">Files of the purged upload that exist but could not be deleted; empty on full success.</param>
public sealed record class FileRevisionPurgeResult(FileRevision Restored, IReadOnlyList<string> UndeletedPaths);
