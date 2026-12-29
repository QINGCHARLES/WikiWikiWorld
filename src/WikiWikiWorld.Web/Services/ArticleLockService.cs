using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Locks and unlocks articles for the lock page and the API. Callers must check <see cref="Permission.LockArticles"/>
/// first; <see cref="ArticleLockRules"/> enforces the locks this sets.
/// </summary>
/// <param name="Context">The site- and culture-filtered database context.</param>
/// <param name="Logger">Records who locked and unlocked which article.</param>
public sealed class ArticleLockService(WikiWikiWorldDbContext Context, ILogger<ArticleLockService> Logger)
{
	/// <summary>The longest reason accepted, in characters.</summary>
	public const int MaxReasonLength = 300;

	/// <summary>Finds the current article at an address, if it can be locked.</summary>
	/// <param name="UrlSlug">The article's slug, with or without its <c>file:</c> prefix.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The untracked article, or <see langword="null"/> for a missing article or a user page, which only its owner can edit anyway.</returns>
	public async Task<ArticleRevision?> FindLockableAsync(string UrlSlug, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(UrlSlug)) return null;

		ArticleRevision? Found = await Context.EditionArticles
			.WithSpecification(new ArticleRevisionsBySlugSpec(ArticleUrlHelper.NormalizeLookupSlug(UrlSlug), IsCurrent: true))
			.AsNoTracking()
			.FirstOrDefaultAsync(CancellationToken);
		return Found is null || ArticleRevisionService.IsUserPageSlug(Found.UrlSlug) ? null : Found;
	}

	/// <summary>Names the account that set a lock.</summary>
	/// <param name="Lock">The lock, or <see langword="null"/> when the article is unlocked.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The username, or <see langword="null"/> when there is no lock or the account no longer exists.</returns>
	public async Task<string?> FindLockedByAsync(ArticleLock? Lock, CancellationToken CancellationToken) =>
		Lock?.LockedByUserId is Guid LockedBy
			? await Context.Users.Where(Account => Account.Id == LockedBy).Select(Account => Account.UserName).FirstOrDefaultAsync(CancellationToken)
			: null;

	/// <summary>Locks an article, or replaces the roles and reason of its current lock.</summary>
	/// <param name="Article">The article from <see cref="FindLockableAsync"/>.</param>
	/// <param name="AllowedRoles">The roles that may edit besides Administrator. Roles a lock cannot allow are ignored.</param>
	/// <param name="Reason">The optional reason shown to people who cannot edit, at most <see cref="MaxReasonLength"/> characters.</param>
	/// <param name="ActingUserId">The account setting the lock.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The lock now in force.</returns>
	public async Task<ArticleLock> LockAsync(ArticleRevision Article, IReadOnlyCollection<string> AllowedRoles, string? Reason, Guid? ActingUserId, CancellationToken CancellationToken)
	{
		ArticleLock? Lock = await Context.ArticleLocks.FirstOrDefaultAsync(Row => Row.CanonicalArticleId == Article.CanonicalArticleId, CancellationToken);
		if (Lock is null)
		{
			Lock = new() { SiteId = Article.SiteId, Culture = Article.Culture, CanonicalArticleId = Article.CanonicalArticleId };
			Context.ArticleLocks.Add(Lock);
		}
		Lock.AllowedRoles = [.. ArticleLockRules.SelectableRoles.Where(Role => AllowedRoles.Contains(Role, StringComparer.OrdinalIgnoreCase))];
		Lock.Reason = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim();
		Lock.LockedByUserId = ActingUserId;
		Lock.DateLocked = DateTimeOffset.UtcNow;
		await Context.SaveChangesAsync(CancellationToken);

		Logger.LogInformation("{UserId} locked article {CanonicalArticleId} ({UrlSlug}) to Administrator and [{Roles}].",
			ActingUserId, Article.CanonicalArticleId, Article.UrlSlug, string.Join(", ", Lock.AllowedRoles));
		return Lock;
	}

	/// <summary>Removes an article's lock, so any signed-in account can edit it again. Does nothing when it is not locked.</summary>
	/// <param name="Article">The article from <see cref="FindLockableAsync"/>.</param>
	/// <param name="ActingUserId">The account removing the lock.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the article is unlocked.</returns>
	public async Task UnlockAsync(ArticleRevision Article, Guid? ActingUserId, CancellationToken CancellationToken)
	{
		if (await Context.ArticleLocks.Where(Row => Row.CanonicalArticleId == Article.CanonicalArticleId).ExecuteDeleteAsync(CancellationToken) > 0)
		{
			Logger.LogInformation("{UserId} unlocked article {CanonicalArticleId} ({UrlSlug}).", ActingUserId, Article.CanonicalArticleId, Article.UrlSlug);
		}
	}
}
