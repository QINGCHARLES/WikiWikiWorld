using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Wiki;

/// <summary>
/// The administrators' confirmation for permanently deleting the newest revision of an article or of its uploaded file
/// (<c>/wiki:purge-revision?UrlSlug={slug}&amp;Target=Article|File</c>). It shows what will be deleted and what will become
/// current, and posts the purge with the revision id it showed, so a newer edit is never deleted unseen.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Context">The site- and culture-filtered database context, used to find the article.</param>
/// <param name="PurgeService">Previews and performs the purge.</param>
[Authorize(Policy = nameof(Permission.PurgeRevisions))]
public sealed class PurgeRevisionModel(
	SiteResolverService SiteResolverService,
	WikiWikiWorldDbContext Context,
	RevisionPurgeService PurgeService) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Gets or sets the article's slug, with or without its <c>file:</c> prefix.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string UrlSlug { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets whether the article's text revision or its file's upload is purged.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public RevisionPurgeTarget Target { get; set; }

	/// <summary>
	/// Gets or sets the revision the confirmation showed; the purge is refused if it is no longer the newest.
	/// </summary>
	[BindProperty]
	public int RevisionId { get; set; }

	/// <summary>
	/// Gets or sets whether the administrator ticked the confirmation box. The server refuses a post without it.
	/// </summary>
	[BindProperty]
	public bool Confirmed { get; set; }

	/// <summary>
	/// Gets or sets the outcome of the last purge, kept across the redirect back to this page.
	/// </summary>
	[TempData]
	public string? SuccessMessage { get; set; }

	/// <summary>
	/// Gets why the purge was refused or only partly completed, if it was.
	/// </summary>
	public string? ErrorMessage { get; private set; }

	/// <summary>
	/// Gets the article's current title.
	/// </summary>
	public string ArticleTitle { get; private set; } = string.Empty;

	/// <summary>
	/// Gets the article's own path, for the Cancel link and the file history.
	/// </summary>
	public string ArticlePath { get; private set; } = "/";

	/// <summary>
	/// Gets the article's history path.
	/// </summary>
	public string HistoryPath { get; private set; } = "/";

	/// <summary>
	/// Gets the newest article revision and the one before it, when <see cref="Target"/> is <see cref="RevisionPurgeTarget.Article"/>.
	/// </summary>
	public ArticleRevisionPurgePreview? ArticlePreview { get; private set; }

	/// <summary>
	/// Gets the newest upload and the one before it, when <see cref="Target"/> is <see cref="RevisionPurgeTarget.File"/>.
	/// </summary>
	public FileRevisionPurgePreview? FilePreview { get; private set; }

	/// <summary>
	/// Gets the usernames of the revisions' authors, by account id.
	/// </summary>
	public IReadOnlyDictionary<Guid, string> UserNames { get; private set; } = new Dictionary<Guid, string>();

	/// <summary>
	/// Gets whether there is a revision before the newest, without which the purge is refused.
	/// </summary>
	public bool CanPurge => Target == RevisionPurgeTarget.Article ? ArticlePreview?.Previous is not null : FilePreview?.Previous is not null;

	/// <summary>
	/// Shows what the purge would delete and restore.
	/// </summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page, or 404 when the article (or its file) does not exist.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		ArticleRevision? Article = await FindCurrentAsync(CancellationToken);
		if (Article is null) return NotFound();

		ArticleTitle = Article.Title;
		ArticlePath = ArticleUrlHelper.BuildArticlePath(Article);
		HistoryPath = ArticleUrlHelper.BuildRelativePath(Article, "history");

		List<Guid> AuthorIds;
		if (Target == RevisionPurgeTarget.File)
		{
			if (Article.CanonicalFileId is not Guid CanonicalFileId) return NotFound();
			FilePreview = await PurgeService.PreviewFileAsync(CanonicalFileId, CancellationToken);
			if (FilePreview is null) return NotFound();
			AuthorIds = [FilePreview.Newest.CreatedByUserId, FilePreview.Previous?.CreatedByUserId ?? Guid.Empty];
		}
		else
		{
			ArticlePreview = await PurgeService.PreviewArticleAsync(Article.CanonicalArticleId, CancellationToken);
			if (ArticlePreview is null) return NotFound();
			AuthorIds = [ArticlePreview.Newest.CreatedByUserId, ArticlePreview.Previous?.CreatedByUserId ?? Guid.Empty];
		}

		UserNames = await Context.Users.AsNoTracking()
			.Where(Account => AuthorIds.Contains(Account.Id) && Account.UserName != null)
			.ToDictionaryAsync(Account => Account.Id, Account => Account.UserName!, CancellationToken);
		return Page();
	}

	/// <summary>
	/// Purges the confirmed revision and returns to this page, which then shows the next newest revision.
	/// </summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect back here on success (to the article when its address changed); the page with an error when
	/// unconfirmed or refused; 404 when the article does not exist.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		Guid? CurrentUserId = PermissionService.GetUserId(User);
		if (CurrentUserId is null) return Challenge();

		if (!Confirmed)
		{
			ModelState.AddModelError(nameof(Confirmed), SharedResource.Text("Tick the box to confirm the permanent deletion."));
			return await OnGetAsync(CancellationToken);
		}

		ArticleRevision? Article = await FindCurrentAsync(CancellationToken);
		if (Article is null) return NotFound();

		try
		{
			if (Target == RevisionPurgeTarget.File)
			{
				if (Article.CanonicalFileId is not Guid CanonicalFileId) return NotFound();
				FileRevisionPurgeResult Result = await PurgeService.PurgeNewestFileRevisionAsync(CanonicalFileId, RevisionId, CurrentUserId.Value, CancellationToken);
				SuccessMessage = Result.UndeletedPaths.Count == 0
					? SharedResource.Text("The upload was permanently deleted. The previous upload is current again.")
					: SharedResource.Text("The upload was permanently deleted, but some of its files could not be removed from storage. The server log lists them.");
				return RedirectToSelf(Article.UrlSlug);
			}

			ArticleRevision Restored = await PurgeService.PurgeNewestArticleRevisionAsync(Article.CanonicalArticleId, RevisionId, CurrentUserId.Value, CancellationToken);
			SuccessMessage = SharedResource.Text("The revision was permanently deleted. The previous revision is current again.");
			return RedirectToSelf(Restored.UrlSlug);
		}
		catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.NotFound)
		{
			return NotFound();
		}
		catch (ArticleRevisionWorkflowException Ex)
		{
			ErrorMessage = Ex.Message;
			Confirmed = false;
			ModelState.Clear();
			return await OnGetAsync(CancellationToken);
		}
	}

	/// <summary>
	/// Builds the redirect back to this confirmation for the article's (possibly restored) address.
	/// </summary>
	/// <param name="ArticleUrlSlug">The article's current slug after the purge.</param>
	/// <returns>A redirect that shows the next newest revision.</returns>
	private RedirectToPageResult RedirectToSelf(string ArticleUrlSlug) =>
		RedirectToPage(new { UrlSlug = ArticleUrlSlug, Target });

	/// <summary>
	/// Loads the current revision for <see cref="UrlSlug"/> on this site and culture.
	/// </summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The current revision, or null when the slug is blank or no such article exists.</returns>
	private async Task<ArticleRevision?> FindCurrentAsync(CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(UrlSlug)) return null;

		return await Context.ArticleRevisions
			.WithSpecification(new ArticleRevisionsBySlugSpec(ArticleUrlHelper.NormalizeLookupSlug(UrlSlug), IsCurrent: true))
			.AsNoTracking()
			.FirstOrDefaultAsync(CancellationToken);
	}
}

/// <summary>Which history a purge removes the newest entry from.</summary>
public enum RevisionPurgeTarget
{
	/// <summary>The article's text revisions (its history page).</summary>
	Article,

	/// <summary>The uploads of the file the article describes (its file history).</summary>
	File
}
