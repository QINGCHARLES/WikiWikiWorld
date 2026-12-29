using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Coordinates article revision write workflows.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="Logger">The logger.</param>
/// <param name="CacheVersions">Invalidates home grids and rendered articles after changes to linked content commit.</param>
public sealed class ArticleRevisionService(WikiWikiWorldDbContext Context, ILogger<ArticleRevisionService> Logger, EditionCacheVersions CacheVersions)
{
	/// <summary>
	/// Reads the publication source for grid checks and the metadata for issue warnings. Its title and display title supply the name and edition
	/// expected in the issue heading (see <see cref="ArticleSaveWarnings.FindInIssueDisplayTitle"/>), and its hidden
	/// <c>IssueNumbering</c> override, which the issue title's running number should follow (see
	/// <see cref="ArticleSaveWarnings.FindInIssueTitle"/>).
	/// </summary>
	/// <remarks>
	/// The publication is the current article linked from the issue's infobox <c>Publication</c> field or, when the
	/// issue links none, the current article whose title is the issue title's publication part (before the first
	/// <c> - </c>), in the same site and culture. Nothing is queried for an article that is not an issue.
	/// </remarks>
	/// <param name="IssueTitle">The issue article's saved title.</param>
	/// <param name="IssueText">The issue article's saved text.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The publication, or <see langword="null"/> when the article is not an issue or the publication was not found.</returns>
	public async Task<IssuePublication?> FindIssuePublicationAsync(string? IssueTitle, string? IssueText, CancellationToken CancellationToken)
	{
		if (!ArticleSaveWarnings.IsGridIssue(IssueText)) return null;

		IQueryable<ArticleRevision> Publication = Context.EditionArticles.Where(Revision => Revision.IsCurrent);
		if (ArticleSaveWarnings.FindPublicationSlug(IssueText) is { } PublicationSlug)
		{
			Publication = Publication.Where(Revision => Revision.UrlSlug == PublicationSlug);
		}
		else if (IssueTitle?.IndexOf(" - ", StringComparison.Ordinal) is > 0 and int Separator)
		{
			string PublicationTitle = IssueTitle[..Separator];
			Publication = Publication.Where(Revision => Revision.Title == PublicationTitle && Revision.Type == ArticleType.Article);
		}
		else
		{
			return null;
		}

		var Found = await Publication
			.Select(Revision => new { Revision.Title, Revision.DisplayTitle, Revision.Text })
			.FirstOrDefaultAsync(CancellationToken);
		return Found is null
			? null
			: new IssuePublication(Found.Title, Found.DisplayTitle, ArticleSaveWarnings.ReadIssueNumbering(Found.Text)) { Text = Found.Text };
	}

	/// <summary>
	/// Decides whether a slug addresses a user page (<c>@UserName</c>). User pages belong to the account they
	/// name; every other page stays open to collaborative editing.
	/// </summary>
	/// <param name="UrlSlug">The article slug, without any namespace prefix.</param>
	/// <returns><see langword="true"/> when the slug starts with <c>@</c> followed by at least one character.</returns>
	public static bool IsUserPageSlug(string? UrlSlug) => UrlSlug is { Length: > 1 } && UrlSlug[0] == '@';

	/// <summary>
	/// Enforces the user-page rules for creating an article: only the named account may create its
	/// <c>@UserName</c> page, that page must use <see cref="ArticleType.User"/>, and no other page may use that type.
	/// Creation paths that do not go through this service call it before writing anything.
	/// </summary>
	/// <param name="UrlSlug">The slug of the article to be created.</param>
	/// <param name="Type">The requested article type.</param>
	/// <param name="ActingUserId">The account creating the article.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the request is allowed.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown with <see cref="ArticleRevisionWorkflowFailureKind.Forbidden"/> for another account's user page, or <see cref="ArticleRevisionWorkflowFailureKind.Invalid"/> for a slug/type mismatch.</exception>
	public async Task EnsureMayCreateAsync(string UrlSlug, ArticleType Type, Guid ActingUserId, CancellationToken CancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(UrlSlug);

		if (IsUserPageSlug(UrlSlug))
		{
			await EnsureOwnsUserPageAsync(UrlSlug, ActingUserId, CancellationToken);
			if (Type != ArticleType.User)
			{
				throw ArticleRevisionWorkflowException.Invalid("A user page must use the User article type.");
			}
		}
		else if (Type == ArticleType.User)
		{
			throw ArticleRevisionWorkflowException.Invalid("Only @username user pages can use the User article type.");
		}
	}

	/// <summary>
	/// Validates that a <see cref="ArticleType.Redirect"/> article contains a valid <c>{{Redirect ...}}</c>
	/// directive that does not target itself or chain directly to another redirect page.
	/// Does nothing when <paramref name="Type"/> is not <see cref="ArticleType.Redirect"/>.
	/// </summary>
	/// <param name="UrlSlug">The slug of the redirect article being created or updated.</param>
	/// <param name="Type">The requested article type.</param>
	/// <param name="MarkdownText">The submitted article markdown.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the redirect target passes validation.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown with <see cref="ArticleRevisionWorkflowFailureKind.Invalid"/> when the directive is missing, malformed, self-referential, or points to another redirect.</exception>
	public async Task EnsureValidRedirectAsync(
		string UrlSlug,
		ArticleType Type,
		string MarkdownText,
		CancellationToken CancellationToken)
	{
		if (Type != ArticleType.Redirect)
		{
			return;
		}

		ArgumentException.ThrowIfNullOrWhiteSpace(UrlSlug);

		if (!RedirectExtension.TryExtractTarget(MarkdownText, out string TargetSlug, out string? _))
		{
			throw ArticleRevisionWorkflowException.Invalid(
				"A Redirect page must contain a valid {{Redirect target-slug}} directive.");
		}

		if (TargetSlug.Equals(UrlSlug, StringComparison.OrdinalIgnoreCase))
		{
			throw ArticleRevisionWorkflowException.Invalid(
				"A redirect page cannot redirect to itself.");
		}

		ArticleRevisionsBySlugSpec TargetSpec = new(TargetSlug, IsCurrent: true);
		ArticleType? TargetType = await Context.EditionArticles
			.AsNoTracking()
			.WithSpecification(TargetSpec)
			.Select(R => (ArticleType?)R.Type)
			.FirstOrDefaultAsync(CancellationToken);

		if (TargetType == ArticleType.Redirect)
		{
			throw ArticleRevisionWorkflowException.Invalid(
				$"Redirect target '{TargetSlug}' is itself a redirect. Point directly to the destination article instead.");
		}
	}

	/// <summary>
	/// Refuses a change to a user page unless the acting account is the one the slug names. Does nothing for
	/// ordinary slugs.
	/// </summary>
	/// <param name="UrlSlug">The slug being changed.</param>
	/// <param name="ActingUserId">The account making the change.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the change is allowed.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown with <see cref="ArticleRevisionWorkflowFailureKind.Forbidden"/> when another account owns the page.</exception>
	private async Task EnsureOwnsUserPageAsync(string UrlSlug, Guid ActingUserId, CancellationToken CancellationToken)
	{
		if (!IsUserPageSlug(UrlSlug)) return;

		string? ActingUserName = await Context.Users
			.Where(U => U.Id == ActingUserId)
			.Select(U => U.UserName)
			.FirstOrDefaultAsync(CancellationToken);

		if (ActingUserName is null || !string.Equals(UrlSlug[1..], ActingUserName, StringComparison.OrdinalIgnoreCase))
		{
			throw ArticleRevisionWorkflowException.Forbidden("Only the owner can change this user page.");
		}
	}

	/// <summary>Counts active discussion threads for an article within the current site's query scope.</summary>
	/// <param name="CanonicalArticleId">The stable article identifier shared by its revisions.</param>
	/// <param name="CancellationToken">The request cancellation token.</param>
	/// <returns>The number of non-deleted threads, excluding replies. VIP-only threads count for everyone, because the topic list shows them redacted.</returns>
	public Task<int> GetThreadCountAsync(Guid CanonicalArticleId, CancellationToken CancellationToken)
		=> Context.ArticleTalkSubjects.CountAsync(s => s.CanonicalArticleId == CanonicalArticleId, CancellationToken);

	/// <summary>
	/// Gets the recent authors for an article revision in most-recent contribution order.
	/// </summary>
	/// <param name="CanonicalArticleId">The canonical article identifier.</param>
	/// <param name="MaxRevisionDate">The maximum revision date to include, or <see langword="null"/> to include every revision.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The recent article authors.</returns>
	public async Task<IReadOnlyList<ArticleAuthor>> GetRecentAuthorsAsync(Guid CanonicalArticleId, DateTimeOffset? MaxRevisionDate, CancellationToken CancellationToken)
	{
		ArticleRevisionsByCanonicalIdSpec AuthorsSpec = new(CanonicalArticleId, MaxRevisionDate);

		// Let SQLite find each contributor's newest included revision so the final author list is ordered by recent activity.
		List<Guid> DistinctUserIds = await Context.ArticleRevisions
			.AsNoTracking()
			.WithSpecification(AuthorsSpec)
			.GroupBy(Revision => Revision.CreatedByUserId)
			.Select(Group => new
			{
				UserId = Group.Key,
				MaxDate = Group.Max(Revision => Revision.DateCreated)
			})
			.OrderByDescending(Row => Row.MaxDate)
			.Select(Row => Row.UserId)
			.ToListAsync(CancellationToken);

		if (DistinctUserIds.Count == 0)
		{
			return [];
		}

		UserByIdsSpec UserSpec = new(DistinctUserIds);

		// Fetch user display data in one round trip, then reapply the revision-derived order below.
		Dictionary<Guid, User> UsersById = await Context.Users
			.AsNoTracking()
			.WithSpecification(UserSpec)
			.Where(User => User.UserName != null)
			.ToDictionaryAsync(User => User.Id, CancellationToken);

		List<ArticleAuthor> Authors = new(DistinctUserIds.Count);
		foreach (Guid UserId in DistinctUserIds)
		{
			// Missing users are skipped so deleted or otherwise unavailable accounts do not break article rendering.
			if (UsersById.TryGetValue(UserId, out User? User) && User.UserName is not null)
			{
				Authors.Add(new ArticleAuthor(User.UserName, User.ProfilePicGuid));
			}
		}

		return Authors;
	}

	/// <summary>
	/// Returns the placeholder text written into a user page created automatically, so callers such as the profile
	/// can tell an untouched page from one the user has written.
	/// </summary>
	/// <param name="UserName">The user name the page belongs to.</param>
	/// <returns>The default user page Markdown.</returns>
	public static string GetDefaultUserArticleText(string? UserName) => $"Welcome to {UserName}'s page.";

	/// <summary>
	/// Gets the user's <c>@username</c> article — their public home page and discussion space — creating
	/// a placeholder revision if one does not already exist. Idempotent: an existing current revision is returned unchanged.
	/// </summary>
	/// <remarks>
	/// This is the load-bearing variant — it may throw and participates in any ambient transaction. Callers
	/// whose primary operation must not be broken by a failure should use <see cref="TryEnsureUserArticleAsync"/>.
	/// </remarks>
	/// <param name="SiteId">The site identifier for a newly created article.</param>
	/// <param name="Culture">The culture code for a newly created article.</param>
	/// <param name="User">The user whose article should exist.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The existing or newly created current article revision.</returns>
	public async Task<ArticleRevision> EnsureUserArticleAsync(int SiteId, string Culture, User User, CancellationToken CancellationToken)
	{
		ArgumentNullException.ThrowIfNull(User);

		string UserSlug = $"@{User.UserName}";
		ArticleRevisionsBySlugSpec Spec = new(UserSlug, IsCurrent: true);
		ArticleRevision? ExistingArticle = await Context.EditionArticles
			.WithSpecification(Spec)
			.FirstOrDefaultAsync(CancellationToken);

		if (ExistingArticle is not null)
		{
			return ExistingArticle;
		}

		ArticleRevision NewUserArticle = new()
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = SiteId,
			Culture = Culture,
			Title = UserSlug,
			DisplayTitle = $"User: {User.UserName}",
			UrlSlug = UserSlug,
			Type = ArticleType.User,
			Text = GetDefaultUserArticleText(User.UserName),
			RevisionReason = "User page created automatically.",
			CreatedByUserId = User.Id,
			DateCreated = DateTimeOffset.UtcNow,
			IsCurrent = true
		};

		Context.ArticleRevisions.Add(NewUserArticle);
		await Context.SaveChangesAsync(CancellationToken);

		return NewUserArticle;
	}

	/// <summary>
	/// Best-effort variant of <see cref="EnsureUserArticleAsync"/> that never throws. On failure it logs a
	/// warning, detaches the failed revision and its memberships so a later save does not retry them, then
	/// re-queries once (covering the race where a concurrent request created the article).
	/// </summary>
	/// <param name="SiteId">The site identifier for a newly created article.</param>
	/// <param name="Culture">The culture code for a newly created article.</param>
	/// <param name="User">The user whose article should exist.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The existing or newly created current article revision, or <see langword="null"/> if it could not be ensured.</returns>
	public async Task<ArticleRevision?> TryEnsureUserArticleAsync(int SiteId, string Culture, User User, CancellationToken CancellationToken)
	{
		ArgumentNullException.ThrowIfNull(User);

		try
		{
			return await EnsureUserArticleAsync(SiteId, Culture, User, CancellationToken);
		}
		catch (Exception Ex)
		{
			Logger.LogWarning(Ex, "Failed to ensure user article for {UserName}; continuing without it.", User.UserName);

			// A failed SaveChanges leaves the new revision in the Added state. Detach it so a later save on this
			// scoped context (e.g. sign-in resetting the access-failed counter) does not retry the bad insert.
			foreach (var Entry in Context.ChangeTracker.Entries<ArticleRevision>()
				.Where(Entry => Entry.State == EntityState.Added)
				.ToList())
			{
				foreach (ArticleCategoryMembership Membership in Entry.Entity.CategoryMemberships.ToArray())
				{
					Context.Entry(Membership).State = EntityState.Detached;
				}
				foreach (ArticleReference Reference in Entry.Entity.References.ToArray())
				{
					Context.Entry(Reference).State = EntityState.Detached;
				}
				Entry.State = EntityState.Detached;
			}

			// A concurrent request may have created it in the meantime; re-read once before giving up.
			string UserSlug = $"@{User.UserName}";
			ArticleRevisionsBySlugSpec Spec = new(UserSlug, IsCurrent: true);
			return await Context.EditionArticles
				.WithSpecification(Spec)
				.FirstOrDefaultAsync(CancellationToken);
		}
	}

	/// <summary>
	/// Reports whether an edit may change a page from one type to another. A File page may only stay a File or become a
	/// Redirect, because covers, carousels and the file page itself find an image or video only through a File page.
	/// </summary>
	/// <param name="CurrentType">The type of the page's current revision.</param>
	/// <param name="NewType">The type requested for the next revision.</param>
	/// <returns><see langword="true"/> when the change keeps the page's file reachable or the page has no such limit.</returns>
	public static bool MayChangeType(ArticleType CurrentType, ArticleType NewType) =>
		CurrentType != ArticleType.File || NewType is ArticleType.File or ArticleType.Redirect;

	/// <summary>
	/// Publishes a new revision. Moves, file edits and primary cover changes invalidate cached references in the edition after commit.
	/// </summary>
	/// <param name="Command">The update command.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <remarks>
	/// User pages (<c>@UserName</c>) may be edited only by <see cref="ArticleRevisionUpdateCommand.CreatedByUserId"/>
	/// when that is the named account, and must keep their address and the User type. Ordinary pages may not move to
	/// an <c>@</c> address or take the User type. All other pages remain open to any signed-in editor.
	/// A File page may only stay a File or become a Redirect (see <see cref="MayChangeType"/>). A locked page may be
	/// edited only with a role its lock allows (<see cref="ArticleLockRules"/>).
	/// </remarks>
	/// <returns>The new current article revision.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown when the requested article cannot be updated: not found, a slug conflict, another account's user page (<see cref="ArticleRevisionWorkflowFailureKind.Forbidden"/>), a locked article (<see cref="ArticleRevisionWorkflowFailureKind.Locked"/>), or a slug/type mismatch (<see cref="ArticleRevisionWorkflowFailureKind.Invalid"/>).</exception>
	public async Task<ArticleRevision> UpdateArticleAsync(ArticleRevisionUpdateCommand Command, CancellationToken CancellationToken)
	{
		ArgumentNullException.ThrowIfNull(Command);
		ArgumentException.ThrowIfNullOrWhiteSpace(Command.OriginalUrlSlug);
		ArgumentException.ThrowIfNullOrWhiteSpace(Command.NewUrlSlug);
		ArgumentException.ThrowIfNullOrWhiteSpace(Command.Title);
		ArgumentException.ThrowIfNullOrWhiteSpace(Command.Text);
		ArgumentException.ThrowIfNullOrWhiteSpace(Command.RevisionReason);

		ArticleRevision? NewRevision = null;
		IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

		await Strategy.ExecuteAsync(async CT =>
		{
			await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

			ArticleRevisionsBySlugSpec CurrentSpec = new(Command.OriginalUrlSlug, IsCurrent: true);
			ArticleRevision? CurrentArticle = await Context.EditionArticles
				.WithSpecification(CurrentSpec)
				.FirstOrDefaultAsync(CT);

			if (CurrentArticle is null)
			{
				throw ArticleRevisionWorkflowException.NotFound("Article not found.");
			}

			await ArticleLockRules.EnsureMayEditAsync(Context, CurrentArticle.CanonicalArticleId, Command.CreatedByUserId, CT);

			if (Command.ExpectedRevisionId is int Expected && CurrentArticle.Id != Expected)
			{
				throw ArticleRevisionWorkflowException.Conflict("The article changed. Read the current revision and merge your changes.");
			}

			// A user page stays at its owner's address with the User type; no other page may move onto an
			// @ address or take that type.
			if (IsUserPageSlug(CurrentArticle.UrlSlug))
			{
				await EnsureOwnsUserPageAsync(CurrentArticle.UrlSlug, Command.CreatedByUserId, CT);
				if (!CurrentArticle.UrlSlug.Equals(Command.NewUrlSlug, StringComparison.OrdinalIgnoreCase))
				{
					throw ArticleRevisionWorkflowException.Invalid("A user page cannot be moved to another address.");
				}
				if (Command.Type != ArticleType.User)
				{
					throw ArticleRevisionWorkflowException.Invalid("A user page must use the User article type.");
				}
			}
			else if (IsUserPageSlug(Command.NewUrlSlug))
			{
				throw ArticleRevisionWorkflowException.Invalid("@ addresses are reserved for user pages.");
			}
			else if (Command.Type == ArticleType.User)
			{
				throw ArticleRevisionWorkflowException.Invalid("Only @username user pages can use the User article type.");
			}

			if (!MayChangeType(CurrentArticle.Type, Command.Type))
			{
				throw ArticleRevisionWorkflowException.Invalid("A file page must keep the File type or become a redirect. Any other type hides its image or video.");
			}

			await EnsureValidRedirectAsync(Command.NewUrlSlug, Command.Type, Command.Text, CT);

			if (!Command.OriginalUrlSlug.Equals(Command.NewUrlSlug, StringComparison.OrdinalIgnoreCase))
			{
				ArticleRevisionsBySlugSpec ConflictSpec = new(Command.NewUrlSlug, IsCurrent: true);
				ArticleRevision? ExistingArticle = await Context.EditionArticles
					.AsNoTracking()
					.WithSpecification(ConflictSpec)
					.FirstOrDefaultAsync(CT);

				if (ExistingArticle is not null)
				{
					throw ArticleRevisionWorkflowException.Conflict("An article with this URL slug already exists.");
				}
			}

			CurrentArticle.IsCurrent = false;
			Context.ArticleRevisions.Update(CurrentArticle);

			ArticleRevision ArticleRevision = new()
			{
				CanonicalArticleId = CurrentArticle.CanonicalArticleId,
				SiteId = Command.SiteId,
				Culture = Command.Culture,
				Title = Command.Title,
				DisplayTitle = Command.DisplayTitle,
				UrlSlug = Command.NewUrlSlug,
				Type = Command.Type,
				CanonicalFileId = Command.CanonicalFileId ?? CurrentArticle.CanonicalFileId,
				Text = Command.Text,
				RevisionReason = Command.RevisionReason,
				CreatedByUserId = Command.CreatedByUserId,
				DateCreated = DateTimeOffset.UtcNow,
				IsCurrent = true
			};

			Context.ArticleRevisions.Add(ArticleRevision);

			await Context.SaveChangesAsync(CT);

			await Transaction.CommitAsync(CT);

			if (!string.Equals(CurrentArticle.UrlSlug, ArticleRevision.UrlSlug, StringComparison.Ordinal)
				|| CurrentArticle.Type == ArticleType.File || ArticleRevision.Type == ArticleType.File
				|| !string.Equals(ArticleCoverReference.Extract(CurrentArticle.Text), ArticleCoverReference.Extract(ArticleRevision.Text),
					StringComparison.OrdinalIgnoreCase))
			{
				CacheVersions.Invalidate(CurrentArticle.SiteId, CurrentArticle.Culture);
			}

			NewRevision = ArticleRevision;
		}, CancellationToken);

		return NewRevision ?? throw new InvalidOperationException("The article update did not produce a new revision.");
	}

	/// <summary>
	/// Restores the most recent previous revision and invalidates the edition so old renders cannot become current again.
	/// </summary>
	/// <remarks>
	/// When either the current or the restored revision sits at a user-page address, only that page's owner
	/// may revert, so a revert cannot be used to overwrite or reclaim another account's page.
	/// </remarks>
	/// <param name="UrlSlug">The URL slug of the article to revert.</param>
	/// <param name="ActingUserId">The account performing the revert.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The restored current article revision.</returns>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown when the requested article cannot be reverted, including <see cref="ArticleRevisionWorkflowFailureKind.Forbidden"/> for another account's user page and <see cref="ArticleRevisionWorkflowFailureKind.Locked"/> for a locked article.</exception>
	public async Task<ArticleRevision> RevertToPreviousRevisionAsync(string UrlSlug, Guid ActingUserId, CancellationToken CancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(UrlSlug);

		ArticleRevision? PreviousRevision = null;
		IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

		await Strategy.ExecuteAsync(async CT =>
		{
			await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

			ArticleRevisionsBySlugSpec CurrentSpec = new(UrlSlug, IsCurrent: true);
			ArticleRevision? CurrentArticle = await Context.EditionArticles
				.WithSpecification(CurrentSpec)
				.FirstOrDefaultAsync(CT);

			if (CurrentArticle is null)
			{
				throw ArticleRevisionWorkflowException.NotFound("Article not found.");
			}

			await ArticleLockRules.EnsureMayEditAsync(Context, CurrentArticle.CanonicalArticleId, ActingUserId, CT);

			PreviousRevision = await Context.ArticleRevisions
				.Where(x => x.CanonicalArticleId == CurrentArticle.CanonicalArticleId && !x.IsCurrent)
				.OrderByDescending(x => x.DateCreated)
				.FirstOrDefaultAsync(CT);

			if (PreviousRevision is null)
			{
				throw ArticleRevisionWorkflowException.NotFound("No previous revision found to revert to.");
			}

			await EnsureOwnsUserPageAsync(CurrentArticle.UrlSlug, ActingUserId, CT);
			await EnsureOwnsUserPageAsync(PreviousRevision.UrlSlug, ActingUserId, CT);

			CurrentArticle.IsCurrent = false;
			CurrentArticle.DateDeleted = DateTimeOffset.UtcNow;
			Context.ArticleRevisions.Update(CurrentArticle);

			PreviousRevision.IsCurrent = true;
			Context.ArticleRevisions.Update(PreviousRevision);

			await Context.SaveChangesAsync(CT);

			await Transaction.CommitAsync(CT);
			CacheVersions.Invalidate(CurrentArticle.SiteId, CurrentArticle.Culture);
		}, CancellationToken);

		return PreviousRevision ?? throw new InvalidOperationException("The article revert did not restore a revision.");
	}

	/// <summary>
	/// Soft-deletes all revisions, preserves historical memberships and invalidates cached references after commit.
	/// </summary>
	/// <param name="UrlSlug">The URL slug of the article to delete.</param>
	/// <param name="ActingUserId">The account performing the deletion; only the owner may delete a user page.</param>
	/// <param name="MayDeleteArticles">Whether the account holds the <c>DeleteArticles</c> permission (Senior Editor or Administrator), which every page other than the account's own user page requires.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <exception cref="ArticleRevisionWorkflowException">Thrown when the requested article cannot be deleted, including <see cref="ArticleRevisionWorkflowFailureKind.Forbidden"/> for another account's user page or for any other page without <paramref name="MayDeleteArticles"/>, and <see cref="ArticleRevisionWorkflowFailureKind.Locked"/> for a locked article.</exception>
	/// <returns>A task completing when all revision tombstones have been committed and the edition's home grids invalidated.</returns>
	public async Task DeleteArticleAsync(string UrlSlug, Guid ActingUserId, bool MayDeleteArticles, CancellationToken CancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(UrlSlug);

		IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

		await Strategy.ExecuteAsync(async CT =>
		{
			await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

			ArticleRevisionsBySlugSpec CurrentSpec = new(UrlSlug, IsCurrent: true);
			ArticleRevision? CurrentArticle = await Context.EditionArticles
				.WithSpecification(CurrentSpec)
				.FirstOrDefaultAsync(CT);

			if (CurrentArticle is null)
			{
				throw ArticleRevisionWorkflowException.NotFound("Article not found.");
			}

			await ArticleLockRules.EnsureMayEditAsync(Context, CurrentArticle.CanonicalArticleId, ActingUserId, CT);
			await EnsureOwnsUserPageAsync(CurrentArticle.UrlSlug, ActingUserId, CT);
			if (!IsUserPageSlug(CurrentArticle.UrlSlug) && !MayDeleteArticles)
			{
				throw ArticleRevisionWorkflowException.Forbidden("Only Senior Editors and Administrators can delete articles.");
			}

			ArticleRevisionsByCanonicalIdSpec AllRevisionsSpec = new(CurrentArticle.CanonicalArticleId, null);
			IReadOnlyList<ArticleRevision> Revisions = await Context.ArticleRevisions
				.WithSpecification(AllRevisionsSpec)
				.AsTracking()
				.ToListAsync(CT);

			DateTimeOffset DeletedUtc = DateTimeOffset.UtcNow;

			foreach (ArticleRevision Revision in Revisions)
			{
				Revision.DateDeleted = DeletedUtc;
				Revision.IsCurrent = false;
				Context.ArticleRevisions.Update(Revision);
			}

			await Context.SaveChangesAsync(CT);

			await Transaction.CommitAsync(CT);
			CacheVersions.Invalidate(CurrentArticle.SiteId, CurrentArticle.Culture);
		}, CancellationToken);
	}
}

/// <summary>
/// Describes an article revision update request.
/// </summary>
/// <param name="OriginalUrlSlug">The URL slug used to locate the current revision.</param>
/// <param name="NewUrlSlug">The URL slug to store on the new revision.</param>
/// <param name="SiteId">The site identifier for the new revision.</param>
/// <param name="Culture">The culture code for the new revision.</param>
/// <param name="Title">The article title.</param>
/// <param name="DisplayTitle">The optional article display title.</param>
/// <param name="Type">The article type.</param>
/// <param name="CanonicalFileId">The optional canonical file identifier.</param>
/// <param name="Text">The article text.</param>
/// <param name="RevisionReason">The reason for the revision.</param>
/// <param name="CreatedByUserId">The user creating the revision.</param>
/// <param name="ExpectedRevisionId">When supplied, reject a different current revision inside the write transaction.</param>
public sealed record ArticleRevisionUpdateCommand(
	string OriginalUrlSlug,
	string NewUrlSlug,
	int SiteId,
	string Culture,
	string Title,
	string? DisplayTitle,
	ArticleType Type,
	Guid? CanonicalFileId,
	string Text,
	string RevisionReason,
	Guid CreatedByUserId,
	int? ExpectedRevisionId = null);

/// <summary>
/// Represents a known article revision workflow failure.
/// </summary>
public sealed class ArticleRevisionWorkflowException : InvalidOperationException
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ArticleRevisionWorkflowException"/> class.
	/// </summary>
	/// <param name="Kind">The workflow failure kind.</param>
	/// <param name="Message">The exception message.</param>
	private ArticleRevisionWorkflowException(ArticleRevisionWorkflowFailureKind Kind, string Message) : base(Message)
	{
		this.Kind = Kind;
	}

	/// <summary>
	/// Gets the workflow failure kind.
	/// </summary>
	public ArticleRevisionWorkflowFailureKind Kind { get; }

	/// <summary>
	/// Creates a not-found workflow exception.
	/// </summary>
	/// <param name="Message">The exception message.</param>
	/// <returns>The workflow exception.</returns>
	public static ArticleRevisionWorkflowException NotFound(string Message) => new(ArticleRevisionWorkflowFailureKind.NotFound, Message);

	/// <summary>
	/// Creates a conflict workflow exception.
	/// </summary>
	/// <param name="Message">The exception message.</param>
	/// <returns>The workflow exception.</returns>
	public static ArticleRevisionWorkflowException Conflict(string Message) => new(ArticleRevisionWorkflowFailureKind.Conflict, Message);

	/// <summary>
	/// Creates a workflow exception for a change the acting account is not allowed to make.
	/// </summary>
	/// <param name="Message">The exception message.</param>
	/// <returns>The workflow exception.</returns>
	public static ArticleRevisionWorkflowException Forbidden(string Message) => new(ArticleRevisionWorkflowFailureKind.Forbidden, Message);

	/// <summary>
	/// Creates a workflow exception for a change that the article's lock does not allow.
	/// </summary>
	/// <param name="Message">The message naming the roles that may edit.</param>
	/// <returns>The workflow exception.</returns>
	public static ArticleRevisionWorkflowException Locked(string Message) => new(ArticleRevisionWorkflowFailureKind.Locked, Message);

	/// <summary>
	/// Creates a workflow exception for a request whose slug and type combination is not allowed.
	/// </summary>
	/// <param name="Message">The exception message.</param>
	/// <returns>The workflow exception.</returns>
	public static ArticleRevisionWorkflowException Invalid(string Message) => new(ArticleRevisionWorkflowFailureKind.Invalid, Message);
}

/// <summary>
/// Lists known article revision workflow failure kinds.
/// </summary>
public enum ArticleRevisionWorkflowFailureKind
{
	/// <summary>
	/// The requested article or revision was not found.
	/// </summary>
	NotFound,

	/// <summary>
	/// The requested article change conflicts with existing article state.
	/// </summary>
	Conflict,

	/// <summary>
	/// The acting account may not change the article, such as another account's user page.
	/// </summary>
	Forbidden,

	/// <summary>
	/// The article is locked and none of the acting account's roles may edit it.
	/// </summary>
	Locked,

	/// <summary>
	/// The requested slug and article type combination breaks the user-page rules.
	/// </summary>
	Invalid
}
