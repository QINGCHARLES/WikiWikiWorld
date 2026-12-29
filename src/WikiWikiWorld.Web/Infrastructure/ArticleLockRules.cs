using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>
/// Decides who may change a locked article. Every path that writes a revision or replaces a file calls
/// <see cref="EnsureMayEditAsync"/> inside its write transaction; pages use <see cref="MayEditAsync"/> to choose which
/// controls to show. Discussion pages are never locked.
/// </summary>
public static class ArticleLockRules
{
	/// <summary>
	/// Gets the roles a lock can allow. Administrator is left out because it is always allowed, and the catalogue roles
	/// because they concern another site.
	/// </summary>
	public static IReadOnlyList<string> SelectableRoles { get; } = [AppRoles.SeniorEditor, AppRoles.Moderator, AppRoles.Vip, AppRoles.Bot];

	/// <summary>Reads an article's lock within the context's current site and culture.</summary>
	/// <param name="Context">The request's edition-filtered database context.</param>
	/// <param name="CanonicalArticleId">The identifier shared by the article's revisions.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The untracked lock, or <see langword="null"/> when the article is not locked.</returns>
	public static Task<ArticleLock?> FindAsync(WikiWikiWorldDbContext Context, Guid CanonicalArticleId, CancellationToken CancellationToken) =>
		Context.ArticleLocks.AsNoTracking().FirstOrDefaultAsync(Lock => Lock.CanonicalArticleId == CanonicalArticleId, CancellationToken);

	/// <summary>Lists every role that may edit under a lock, in rank order.</summary>
	/// <param name="Lock">The article's lock.</param>
	/// <returns>Administrator followed by the other allowed roles.</returns>
	public static IReadOnlyList<string> EditorRoles(ArticleLock Lock) =>
		[.. AppRoles.All.Where(Role => Role == AppRoles.Administrator || Lock.AllowedRoles.Contains(Role, StringComparer.OrdinalIgnoreCase))];

	/// <summary>Decides whether a signed-in account may edit under a lock, for showing or hiding edit controls.</summary>
	/// <param name="Permissions">Supplies the account's roles, cached for the request.</param>
	/// <param name="User">The request principal; anonymous visitors may not edit a locked article.</param>
	/// <param name="Lock">The article's lock, or <see langword="null"/> when it is not locked.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>True when the article is unlocked or one of the account's roles is allowed.</returns>
	public static async Task<bool> MayEditAsync(PermissionService Permissions, ClaimsPrincipal User, ArticleLock? Lock, CancellationToken CancellationToken)
	{
		if (Lock is null) return true;
		if (PermissionService.GetUserId(User) is not Guid UserId) return false;

		IReadOnlySet<string> Roles = await Permissions.GetRolesAsync(UserId, CancellationToken);
		return EditorRoles(Lock).Any(Roles.Contains);
	}

	/// <summary>
	/// Refuses a change to a locked article by an account without an allowed role. Call it inside the write transaction,
	/// so a lock committed first always wins.
	/// </summary>
	/// <param name="Context">The context performing the write.</param>
	/// <param name="CanonicalArticleId">The identifier of the article being changed.</param>
	/// <param name="ActingUserId">The account making the change.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the change is allowed.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown with <see cref="ArticleRevisionWorkflowFailureKind.Locked"/> when none of the account's roles may edit the article.</exception>
	public static async Task EnsureMayEditAsync(WikiWikiWorldDbContext Context, Guid CanonicalArticleId, Guid ActingUserId, CancellationToken CancellationToken)
	{
		if (await FindAsync(Context, CanonicalArticleId, CancellationToken) is not { } Lock) return;

		IReadOnlySet<string> Roles = await new PermissionService(Context).GetRolesAsync(ActingUserId, CancellationToken);
		if (!EditorRoles(Lock).Any(Roles.Contains))
			throw ArticleRevisionWorkflowException.Locked(Describe(Lock));
	}

	/// <summary>Explains a lock to someone it stops, naming the roles that may edit.</summary>
	/// <param name="Lock">The article's lock.</param>
	/// <returns>A sentence in the current interface language; role names are not translated.</returns>
	public static string Describe(ArticleLock Lock) =>
		SharedResource.Format("This article is locked. Only these roles can edit it: {0}. Suggest changes on its Talk page.", string.Join(", ", EditorRoles(Lock)));
}
