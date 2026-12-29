using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Locks an article to chosen roles, changes its lock, or unlocks it, at <c>/{slug}/lock</c> through
/// <see cref="ArticleRouteTransformer"/>. User pages cannot be locked because only their owners can edit them.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Context">The site- and culture-filtered database context.</param>
/// <param name="Locks">Finds, locks and unlocks the article.</param>
[Authorize(Policy = nameof(Permission.LockArticles))]
public sealed class LockModel(
	SiteResolverService SiteResolverService,
	WikiWikiWorldDbContext Context,
	ArticleLockService Locks) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the article's slug from the route, with or without its <c>file:</c> prefix.</summary>
	[BindProperty(SupportsGet = true)]
	public string UrlSlug { get; set; } = string.Empty;

	/// <summary>Gets or sets the ticked roles that may edit besides Administrator.</summary>
	[BindProperty]
	public List<string> AllowedRoles { get; set; } = [];

	/// <summary>Gets or sets the optional reason shown to people who cannot edit.</summary>
	[BindProperty]
	[StringLength(ArticleLockService.MaxReasonLength, ErrorMessage = "The reason can be at most {1} characters.")]
	public string? Reason { get; set; }

	/// <summary>Gets the article being locked or unlocked.</summary>
	public ArticleRevision Article { get; private set; } = null!;

	/// <summary>Gets the lock now in force, or <see langword="null"/> when the article is unlocked.</summary>
	public ArticleLock? CurrentLock { get; private set; }

	/// <summary>Gets the name of the account that set the current lock, if it still exists.</summary>
	public string? LockedByUserName { get; private set; }

	/// <summary>Shows the form, filled in from the current lock when there is one.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The page, or 404 for a missing article or a user page.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		if (!await LoadAsync(CancellationToken)) return NotFound();
		AllowedRoles = [.. CurrentLock?.AllowedRoles ?? []];
		Reason = CurrentLock?.Reason;
		return Page();
	}

	/// <summary>Locks the article, or replaces the roles and reason of its current lock.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect to the article, the form with errors, or 404 for a missing article or a user page.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		if (!await LoadAsync(CancellationToken)) return NotFound();
		if (!ModelState.IsValid) return Page();

		await Locks.LockAsync(Article, AllowedRoles, Reason, PermissionService.GetUserId(User), CancellationToken);
		return Redirect(ArticleUrlHelper.BuildArticlePath(Article));
	}

	/// <summary>Removes the article's lock, so any signed-in account can edit it again.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect to the article, or 404 for a missing article or a user page.</returns>
	public async Task<IActionResult> OnPostUnlockAsync(CancellationToken CancellationToken)
	{
		if (!await LoadAsync(CancellationToken)) return NotFound();

		await Locks.UnlockAsync(Article, PermissionService.GetUserId(User), CancellationToken);
		return Redirect(ArticleUrlHelper.BuildArticlePath(Article));
	}

	/// <summary>Loads the article at <see cref="UrlSlug"/> and its lock on this site and culture.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>True when the article exists and can be locked.</returns>
	private async Task<bool> LoadAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		if (await Locks.FindLockableAsync(UrlSlug, CancellationToken) is not { } Found) return false;

		Article = Found;
		CurrentLock = await ArticleLockRules.FindAsync(Context, Found.CanonicalArticleId, CancellationToken);
		LockedByUserName = await Locks.FindLockedByAsync(CurrentLock, CancellationToken);
		return true;
	}
}
