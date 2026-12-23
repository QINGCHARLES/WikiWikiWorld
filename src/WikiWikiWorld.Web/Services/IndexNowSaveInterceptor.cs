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
/// Hands the public URL of every page a save creates, changes, renames or deletes to <see cref="IndexNowSubmitter"/>,
/// once the change is committed.
/// </summary>
/// <remarks>
/// <para>
/// A URL counts as changed when a current revision is added (a new page, an edit or a new slug), or when a saved
/// revision stops or starts being current or is deleted or restored. A rename therefore sends both its old and its
/// new address. User and file pages are left out, as they are of the XML sitemap.
/// </para>
/// <para>
/// Article saves run inside explicit transactions, and <see cref="SavedChanges"/> fires before those commit. URLs
/// saved inside a transaction therefore wait for it to commit and are dropped if it rolls back, so search engines
/// never hear about a change that was not kept.
/// </para>
/// </remarks>
public sealed class IndexNowSaveInterceptor(IndexNowSubmitter Submitter, IOptions<SiteConfiguration> SiteConfiguration)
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

		List<Uri> Urls = [];
		foreach (EntityEntry<ArticleRevision> Entry in Context.ChangeTracker.Entries<ArticleRevision>())
		{
			if (Entry.Entity.Type is not (ArticleType.User or ArticleType.File)
				&& !MaintenanceCategories.Contains(Entry.Entity.Type, Entry.Entity.UrlSlug) && ChangesPublicPage(Entry) && BuildUrl(Entry.Entity) is { } Url)
				Urls.Add(Url);
		}

		if (Urls.Count > 0)
			PendingByContext.GetOrCreateValue(Context).Staged.AddRange(Urls);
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
	/// Decides whether saving a revision changes what its public URL shows.
	/// </summary>
	/// <param name="Entry">The tracked revision.</param>
	/// <returns>
	/// <see langword="true"/> for an added current revision, and for a saved one whose current or deleted state
	/// changes; text edits always arrive as added revisions.
	/// </returns>
	private static bool ChangesPublicPage(EntityEntry<ArticleRevision> Entry) => Entry.State switch
	{
		EntityState.Added => Entry.Entity.IsCurrent,
		EntityState.Modified => Entry.Property(Revision => Revision.IsCurrent).OriginalValue != Entry.Entity.IsCurrent
			|| Entry.Property(Revision => Revision.DateDeleted).OriginalValue != Entry.Entity.DateDeleted,
		_ => false
	};

	/// <summary>
	/// Builds the public https URL of a revision's page on its site and language host.
	/// </summary>
	/// <param name="Revision">The revision.</param>
	/// <returns>The URL, or <see langword="null"/> when its site is unknown or its language has no configured host.</returns>
	private Uri? BuildUrl(ArticleRevision Revision)
	{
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
		public List<Uri> Staged { get; } = [];

		/// <summary>Gets the URLs of finished saves whose transaction has not committed yet.</summary>
		public List<Uri> AwaitingCommit { get; } = [];
	}
}
