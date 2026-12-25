using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Helpers;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Hands the public URL of every page a save creates, renames, deletes, restores or substantially edits to
/// <see cref="IndexNowSubmitter"/>, once the change is committed.
/// </summary>
/// <remarks>
/// <para>
/// The revision a save takes out of public view is compared with the one it puts there. A rename sends both the old
/// and the new address. An edit at the same address is sent only when <see cref="IndexNowChange.RankEdit"/> finds it
/// worth a visit, so navigation links, categories and typo fixes are not. User and file pages are left out, as they
/// are of the XML sitemap.
/// </para>
/// <para>
/// Article saves run inside explicit transactions, and <see cref="SavedChanges"/> fires before those commit. URLs
/// saved inside a transaction therefore wait for it to commit and are dropped if it rolls back, so search engines
/// never hear about a change that was not kept.
/// </para>
/// </remarks>
public sealed class IndexNowSaveInterceptor(
	IndexNowSubmitter Submitter, IOptions<SiteConfiguration> SiteConfiguration, IOptions<IndexNowOptions> Options)
	: SaveChangesInterceptor, IDbTransactionInterceptor
{
	private readonly ConditionalWeakTable<DbContext, PendingUrls> PendingByContext = [];

	/// <inheritdoc/>
	public override InterceptionResult<int> SavingChanges(DbContextEventData EventData, InterceptionResult<int> Result)
	{
		Stage(EventData.Context);
		return Result;
	}

	/// <inheritdoc/>
	public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
		DbContextEventData EventData, InterceptionResult<int> Result, CancellationToken CancellationToken = default)
	{
		Stage(EventData.Context);
		return ValueTask.FromResult(Result);
	}

	/// <inheritdoc/>
	public override int SavedChanges(SaveChangesCompletedEventData EventData, int Result)
	{
		Release(EventData.Context);
		return Result;
	}

	/// <inheritdoc/>
	public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData EventData, int Result, CancellationToken CancellationToken = default)
	{
		Release(EventData.Context);
		return ValueTask.FromResult(Result);
	}

	/// <inheritdoc/>
	public override void SaveChangesFailed(DbContextErrorEventData EventData)
	{
		Discard(EventData.Context, IncludeAwaitingCommit: false);
	}

	/// <inheritdoc/>
	public override Task SaveChangesFailedAsync(DbContextErrorEventData EventData, CancellationToken CancellationToken = default)
	{
		Discard(EventData.Context, IncludeAwaitingCommit: false);
		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void TransactionCommitted(DbTransaction Transaction, TransactionEndEventData EventData)
	{
		Commit(EventData.Context);
	}

	/// <inheritdoc/>
	public Task TransactionCommittedAsync(DbTransaction Transaction, TransactionEndEventData EventData, CancellationToken CancellationToken = default)
	{
		Commit(EventData.Context);
		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void TransactionRolledBack(DbTransaction Transaction, TransactionEndEventData EventData)
	{
		Discard(EventData.Context, IncludeAwaitingCommit: true);
	}

	/// <inheritdoc/>
	public Task TransactionRolledBackAsync(DbTransaction Transaction, TransactionEndEventData EventData, CancellationToken CancellationToken = default)
	{
		Discard(EventData.Context, IncludeAwaitingCommit: true);
		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void TransactionFailed(DbTransaction Transaction, TransactionErrorEventData EventData)
	{
		Discard(EventData.Context, IncludeAwaitingCommit: true);
	}

	/// <inheritdoc/>
	public Task TransactionFailedAsync(DbTransaction Transaction, TransactionErrorEventData EventData, CancellationToken CancellationToken = default)
	{
		Discard(EventData.Context, IncludeAwaitingCommit: true);
		return Task.CompletedTask;
	}

	/// <summary>
	/// Records the URLs of the pages about to be saved, while their original values are still known.
	/// </summary>
	/// <param name="Context">The context being saved, if any.</param>
	private void Stage(DbContext? Context)
	{
		if (Context is null || !Submitter.IsEnabled)
			return;

		List<IndexNowPage> Pages = [];
		IEnumerable<IGrouping<(int SiteId, string Culture, Guid CanonicalArticleId), EntityEntry<ArticleRevision>>> Articles =
			Context.ChangeTracker.Entries<ArticleRevision>()
				.Where(Entry => WasPublic(Entry) != IsPublic(Entry))
				.GroupBy(Entry => (Entry.Entity.SiteId, Entry.Entity.Culture, Entry.Entity.CanonicalArticleId));
		foreach (IGrouping<(int SiteId, string Culture, Guid CanonicalArticleId), EntityEntry<ArticleRevision>> Article in Articles)
		{
			ArticleRevision? Before = Article.FirstOrDefault(WasPublic)?.Entity;
			ArticleRevision? After = Article.FirstOrDefault(IsPublic)?.Entity;
			AddChangedPages(Pages, Before, After);
		}

		if (Pages.Count > 0)
			PendingByContext.GetOrCreateValue(Context).Staged.AddRange(Pages);
	}

	/// <summary>
	/// Adds the pages worth announcing when one article's public revision changes.
	/// </summary>
	/// <param name="Pages">Receives the pages.</param>
	/// <param name="Before">The revision leaving public view, or <see langword="null"/> for a new or restored page.</param>
	/// <param name="After">The revision entering public view, or <see langword="null"/> for a deleted page.</param>
	private void AddChangedPages(List<IndexNowPage> Pages, ArticleRevision? Before, ArticleRevision? After)
	{
		Uri? OldUrl = Before is null ? null : BuildUrl(Before);
		Uri? NewUrl = After is null ? null : BuildUrl(After);

		if (Before is not null && After is not null && OldUrl == NewUrl && Before.Type == After.Type)
		{
			if (NewUrl is not null && IndexNowChange.RankEdit(Before, After, Options.Value.MinChangedWords) is { } Priority)
				Pages.Add(new(NewUrl, Priority));
			return;
		}

		if (OldUrl is not null)
			Pages.Add(new(OldUrl, IndexNowPriority.Full));

		// A page new to the site ranks by its content; one that moved or changed type goes first.
		if (NewUrl is not null)
			Pages.Add(new(NewUrl, Before is null ? IndexNowChange.RankPage(After!.Text) : IndexNowPriority.Full));
	}

	/// <summary>
	/// Passes the staged URLs of a finished save on: straight to the submitter when no transaction is open, or into
	/// the list that waits for the open transaction to commit.
	/// </summary>
	/// <param name="Context">The context that was saved, if any.</param>
	private void Release(DbContext? Context)
	{
		if (Context is null || !PendingByContext.TryGetValue(Context, out PendingUrls? Pending) || Pending.Staged.Count == 0)
			return;

		if (Context.Database.CurrentTransaction is null)
			Submitter.Enqueue(Pending.Staged);
		else
			Pending.AwaitingCommit.AddRange(Pending.Staged);

		Pending.Staged.Clear();
	}

	/// <summary>
	/// Sends the URLs that were waiting for a transaction once it commits.
	/// </summary>
	/// <param name="Context">The context whose transaction committed, if any.</param>
	private void Commit(DbContext? Context)
	{
		if (Context is null || !PendingByContext.TryGetValue(Context, out PendingUrls? Pending) || Pending.AwaitingCommit.Count == 0)
			return;

		Submitter.Enqueue(Pending.AwaitingCommit);
		Pending.AwaitingCommit.Clear();
	}

	/// <summary>
	/// Forgets URLs whose changes were not kept.
	/// </summary>
	/// <param name="Context">The context, if any.</param>
	/// <param name="IncludeAwaitingCommit">Whether to drop the URLs waiting for the transaction as well as the staged ones.</param>
	private void Discard(DbContext? Context, bool IncludeAwaitingCommit)
	{
		if (Context is null || !PendingByContext.TryGetValue(Context, out PendingUrls? Pending))
			return;

		Pending.Staged.Clear();
		if (IncludeAwaitingCommit)
			Pending.AwaitingCommit.Clear();
	}

	/// <summary>
	/// Tests whether readers could see a revision before this save.
	/// </summary>
	/// <param name="Entry">The tracked revision.</param>
	/// <returns><see langword="true"/> when the stored row was current and not deleted.</returns>
	private static bool WasPublic(EntityEntry<ArticleRevision> Entry) => Entry.State is not (EntityState.Added or EntityState.Detached)
		&& Entry.Property(Revision => Revision.IsCurrent).OriginalValue
		&& Entry.Property(Revision => Revision.DateDeleted).OriginalValue is null;

	/// <summary>
	/// Tests whether readers can see a revision after this save.
	/// </summary>
	/// <param name="Entry">The tracked revision.</param>
	/// <returns><see langword="true"/> when the row will be stored as current and not deleted.</returns>
	private static bool IsPublic(EntityEntry<ArticleRevision> Entry) => Entry.State is not (EntityState.Deleted or EntityState.Detached)
		&& Entry.Entity.IsCurrent
		&& Entry.Entity.DateDeleted is null;

	/// <summary>
	/// Builds the public https URL of a revision's page on its site and language host.
	/// </summary>
	/// <param name="Revision">The revision.</param>
	/// <returns>
	/// The URL, or <see langword="null"/> for pages search engines are not told about: user and file pages, maintenance
	/// categories, and those whose site is unknown or whose language has no configured host.
	/// </returns>
	private Uri? BuildUrl(ArticleRevision Revision)
	{
		if (Revision.Type is ArticleType.User or ArticleType.File || MaintenanceCategories.Contains(Revision.Type, Revision.UrlSlug))
			return null;

		SiteInfo? Site = SiteConfiguration.Value.Sites.FirstOrDefault(Candidate => Candidate.SiteId == Revision.SiteId);
		if (Site is null || Site.Domains.Count == 0 || string.IsNullOrWhiteSpace(Revision.Culture))
			return null;

		string RootDomain = Site.Domains.MinBy(Domain => Domain.Length)!;
		string Origin = SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Uri.UriSchemeHttps, null, Revision.Culture);
		if (!Uri.TryCreate(Origin + ArticleUrlHelper.BuildArticlePath(Revision.UrlSlug, Revision.Type), UriKind.Absolute, out Uri? Url))
			return null;

		return Site.Domains.Contains(Url.Host, StringComparer.OrdinalIgnoreCase) ? Url : null;
	}

	/// <summary>The URLs one context has collected and not yet handed to the submitter.</summary>
	private sealed class PendingUrls
	{
		/// <summary>Gets the URLs of the save in progress.</summary>
		public List<IndexNowPage> Staged { get; } = [];

		/// <summary>Gets the URLs of finished saves whose transaction has not committed yet.</summary>
		public List<IndexNowPage> AwaitingCommit { get; } = [];
	}
}
