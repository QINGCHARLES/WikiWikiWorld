using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Locks an article to chosen roles, changes its lock, or unlocks it, at <c>/{slug}/lock</c> through
/// <see cref="ArticleRouteTransformer"/>. User pages cannot be locked because only their owners can edit them.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Context">The site- and culture-filtered database context.</param>
/// <param name="Logger">Records who locked and unlocked which article.</param>
[Authorize(Policy = nameof(Permission.LockArticles))]
public sealed class LockModel(
	SiteResolverService SiteResolverService,
	WikiWikiWorldDbContext Context,
	ILogger<LockModel> Logger) : BasePageModel(SiteResolverService)
{
	/// <summary>The longest reason accepted, in characters.</summary>
	public const int MaxReasonLength = 300;

	/// <summary>Gets or sets the article's slug from the route, with or without its <c>file:</c> prefix.</summary>
	[BindProperty(SupportsGet = true)]
	public string UrlSlug { get; set; } = string.Empty;

	/// <summary>Gets or sets the ticked roles that may edit besides Administrator.</summary>
	[BindProperty]
	public List<string> AllowedRoles { get; set; } = [];

	/// <summary>Gets or sets the optional reason shown to people who cannot edit.</summary>
	[BindProperty]
	[StringLength(MaxReasonLength, ErrorMessage = "The reason can be at most {1} characters.")]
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

		// Only offered roles are stored; anything else in the form is ignored.
		List<string> Roles = [.. ArticleLockRules.SelectableRoles.Where(Role => AllowedRoles.Contains(Role, StringComparer.Ordinal))];
		ArticleLock? Lock = await Context.ArticleLocks.FirstOrDefaultAsync(Row => Row.CanonicalArticleId == Article.CanonicalArticleId, CancellationToken);
		if (Lock is null)
		{
			Lock = new() { SiteId = SiteId, Culture = Culture, CanonicalArticleId = Article.CanonicalArticleId };
			Context.ArticleLocks.Add(Lock);
		}
		Lock.AllowedRoles = Roles;
		Lock.Reason = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim();
		Lock.LockedByUserId = PermissionService.GetUserId(User);
		Lock.DateLocked = DateTimeOffset.UtcNow;
		await Context.SaveChangesAsync(CancellationToken);

		Logger.LogInformation("{UserId} locked article {CanonicalArticleId} ({UrlSlug}) to Administrator and [{Roles}].",
			Lock.LockedByUserId, Article.CanonicalArticleId, Article.UrlSlug, string.Join(", ", Roles));
		return Redirect(ArticleUrlHelper.BuildArticlePath(Article));
	}

	/// <summary>Removes the article's lock, so any signed-in account can edit it again.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>A redirect to the article, or 404 for a missing article or a user page.</returns>
	public async Task<IActionResult> OnPostUnlockAsync(CancellationToken CancellationToken)
	{
		if (!await LoadAsync(CancellationToken)) return NotFound();

		await Context.ArticleLocks.Where(Row => Row.CanonicalArticleId == Article.CanonicalArticleId).ExecuteDeleteAsync(CancellationToken);
		Logger.LogInformation("{UserId} unlocked article {CanonicalArticleId} ({UrlSlug}).",
			PermissionService.GetUserId(User), Article.CanonicalArticleId, Article.UrlSlug);
		return Redirect(ArticleUrlHelper.BuildArticlePath(Article));
	}

	/// <summary>Loads the article at <see cref="UrlSlug"/> and its lock on this site and culture.</summary>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>True when the article exists and can be locked.</returns>
	private async Task<bool> LoadAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		if (string.IsNullOrWhiteSpace(UrlSlug)) return false;

		ArticleRevision? Found = await Context.EditionArticles
			.WithSpecification(new ArticleRevisionsBySlugSpec(ArticleUrlHelper.NormalizeLookupSlug(UrlSlug), IsCurrent: true))
			.AsNoTracking()
			.FirstOrDefaultAsync(CancellationToken);
		if (Found is null || ArticleRevisionService.IsUserPageSlug(Found.UrlSlug)) return false;

		Article = Found;
		CurrentLock = await ArticleLockRules.FindAsync(Context, Found.CanonicalArticleId, CancellationToken);
		if (CurrentLock?.LockedByUserId is Guid LockedBy)
		{
			LockedByUserName = await Context.Users.Where(Account => Account.Id == LockedBy)
				.Select(Account => Account.UserName).FirstOrDefaultAsync(CancellationToken);
		}
		return true;
	}
}
