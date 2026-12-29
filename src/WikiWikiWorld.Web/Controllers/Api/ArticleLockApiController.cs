using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;

namespace WikiWikiWorld.Web.Controllers.Api;

/// <summary>
/// Reads, sets and removes an article's lock, as the <c>/{slug}/lock</c> page does, for accounts holding
/// <see cref="Permission.LockArticles"/>.
/// </summary>
/// <param name="Context">The site- and culture-filtered database context.</param>
/// <param name="Locks">Applies the same rules as the lock page.</param>
[Route("api/article/{UrlSlug}/lock")]
[ApiController]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = nameof(Permission.LockArticles))]
public sealed class ArticleLockApiController(WikiWikiWorldDbContext Context, ArticleLockService Locks) : ControllerBase
{
	/// <summary>The 404 message shared by every action.</summary>
	private const string NotLockable = "Article not found, or it is a user page, which cannot be locked.";

	/// <summary>Gets whether an article is locked, and to whom.</summary>
	/// <param name="UrlSlug">The URL slug of the article.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the lock state; 404 for a missing article or a user page.</returns>
	[HttpGet]
	[ProducesResponseType<ArticleLockState>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> GetAsync(string UrlSlug, CancellationToken CancellationToken)
	{
		if (await Locks.FindLockableAsync(UrlSlug, CancellationToken) is not { } Article) return NotFound(NotLockable);
		return Ok(await DescribeAsync(await ArticleLockRules.FindAsync(Context, Article.CanonicalArticleId, CancellationToken), CancellationToken));
	}

	/// <summary>Locks an article, or replaces the roles and reason of its current lock.</summary>
	/// <param name="UrlSlug">The URL slug of the article.</param>
	/// <param name="Input">Who may still edit, and why the article is locked.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the new lock state; 400 for a role a lock cannot allow or a reason that is too long; 404 for a missing article or a user page.</returns>
	[HttpPut]
	[Consumes("application/json")]
	[ProducesResponseType<ArticleLockState>(StatusCodes.Status200OK)]
	[ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> LockAsync(string UrlSlug, ArticleLockInput Input, CancellationToken CancellationToken)
	{
		// A misspelt role must fail: ignoring it would lock out people the caller meant to allow.
		string[] Unknown = [.. Input.AllowedRoles.Where(Role =>
			!ArticleLockRules.SelectableRoles.Append(AppRoles.Administrator).Contains(Role, StringComparer.OrdinalIgnoreCase))];
		if (Unknown.Length > 0)
		{
			return BadRequest($"A lock cannot allow: {string.Join(", ", Unknown)}. Choose from {string.Join(", ", ArticleLockRules.SelectableRoles)}; Administrator is always allowed.");
		}
		if (await Locks.FindLockableAsync(UrlSlug, CancellationToken) is not { } Article) return NotFound(NotLockable);

		ArticleLock Lock = await Locks.LockAsync(Article, Input.AllowedRoles, Input.Reason, PermissionService.GetUserId(User), CancellationToken);
		return Ok(await DescribeAsync(Lock, CancellationToken));
	}

	/// <summary>Unlocks an article. Succeeds without change when it is not locked.</summary>
	/// <param name="UrlSlug">The URL slug of the article.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>200 with the unlocked state; 404 for a missing article or a user page.</returns>
	[HttpDelete]
	[ProducesResponseType<ArticleLockState>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UnlockAsync(string UrlSlug, CancellationToken CancellationToken)
	{
		if (await Locks.FindLockableAsync(UrlSlug, CancellationToken) is not { } Article) return NotFound(NotLockable);

		await Locks.UnlockAsync(Article, PermissionService.GetUserId(User), CancellationToken);
		return Ok(await DescribeAsync(null, CancellationToken));
	}

	/// <summary>Builds the response for a lock or its absence.</summary>
	/// <param name="Lock">The lock in force, or <see langword="null"/>.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The state sent to the client.</returns>
	private async Task<ArticleLockState> DescribeAsync(ArticleLock? Lock, CancellationToken CancellationToken) =>
		Lock is null
			? new(false, [], null, null, null)
			: new(true, ArticleLockRules.EditorRoles(Lock), Lock.Reason, await Locks.FindLockedByAsync(Lock, CancellationToken), Lock.DateLocked);
}

/// <summary>The lock to set on an article.</summary>
public sealed class ArticleLockInput
{
	/// <summary>Gets the roles that may edit besides Administrator, which always may. Required so nobody is shut out by omission; send an empty list for Administrators only.</summary>
	public required IReadOnlyList<string> AllowedRoles { get; init; }

	/// <summary>Gets the optional reason shown to signed-in people who cannot edit.</summary>
	[StringLength(ArticleLockService.MaxReasonLength)]
	public string? Reason { get; init; }
}

/// <summary>Whether an article is locked, and the lock's details.</summary>
/// <param name="IsLocked">Whether editing is limited to some roles.</param>
/// <param name="EditorRoles">Every role that may edit, Administrator included; empty when unlocked.</param>
/// <param name="Reason">The reason given, if any.</param>
/// <param name="LockedBy">The account that set the lock, if it still exists.</param>
/// <param name="DateLocked">When the lock was set or last changed.</param>
public sealed record ArticleLockState(bool IsLocked, IReadOnlyList<string> EditorRoles, string? Reason, string? LockedBy, DateTimeOffset? DateLocked);
