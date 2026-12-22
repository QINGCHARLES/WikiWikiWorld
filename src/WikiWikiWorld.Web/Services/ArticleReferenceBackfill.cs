using Markdig;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.Services;

/// <summary>Fills and repairs the stored references of every current revision, across all sites and languages.</summary>
/// <param name="Context">A dedicated SQLite context with an open connection and no pending changes.</param>
/// <param name="PipelineFactory">The full article parser shared with save-time indexing.</param>
public sealed class ArticleReferenceBackfill(WikiWikiWorldDbContext Context, IMarkdownPipelineFactory PipelineFactory)
{
	/// <summary>Revisions reconciled per transaction; website saves wait at most this long.</summary>
	private const int BatchSize = 100;

	/// <summary>
	/// Removes rows of revisions that are no longer current, then reconciles current revisions in ID order. Each write
	/// batch takes SQLite's writer lock before reading, so an edit cannot slip in between. Rerunning is safe.
	/// </summary>
	/// <param name="Apply">Whether to commit changes; false only reports them.</param>
	/// <param name="Output">Receives progress and the final totals.</param>
	/// <param name="CancellationToken">Stops the run; completed batches remain committed.</param>
	/// <returns>A task completing when every current revision present at the start has been read.</returns>
	public async Task RunAsync(bool Apply, TextWriter Output, CancellationToken CancellationToken)
	{
		IQueryable<ArticleRevision> CurrentRevisions = Context.ArticleRevisions.IgnoreQueryFilters().AsNoTracking()
			.Where(r => r.IsCurrent && r.DateDeleted == null);
		int UpperId = await CurrentRevisions.MaxAsync(r => (int?)r.Id, CancellationToken) ?? 0;
		int LastId = 0;
		int Scanned = 0;
		int Added = 0;
		if (Apply)
		{
			// Maintenance uses durable commits without changing the website's configured connection policy.
			await Context.Database.ExecuteSqlRawAsync("PRAGMA synchronous=FULL;", CancellationToken);
		}

		IQueryable<ArticleReference> Orphans = Context.ArticleReferences
			.Where(Reference => !CurrentRevisions.Any(r => r.Id == Reference.ArticleRevisionId));
		int Removed = Apply ? await Orphans.ExecuteDeleteAsync(CancellationToken) : await Orphans.CountAsync(CancellationToken);

		SqliteConnection Connection = (SqliteConnection)Context.Database.GetDbConnection();
		while (LastId < UpperId)
		{
			CancellationToken.ThrowIfCancellationRequested();
			await using SqliteTransaction Transaction = Connection.BeginTransaction(deferred: !Apply);
			await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction Enlisted =
				(await Context.Database.UseTransactionAsync(Transaction, CancellationToken))!;
			var Revisions = await CurrentRevisions.Where(r => r.Id > LastId && r.Id <= UpperId)
				.OrderBy(r => r.Id).Take(BatchSize)
				.Select(r => new { r.Id, r.Text, r.DisplayTitle }).ToListAsync(CancellationToken);
			if (Revisions.Count == 0) break;

			int[] Ids = [.. Revisions.Select(r => r.Id)];
			ILookup<int, ArticleReference> Existing = (await Context.ArticleReferences
				.Where(Reference => Ids.Contains(Reference.ArticleRevisionId)).ToListAsync(CancellationToken))
				.ToLookup(Reference => Reference.ArticleRevisionId);
			MarkdownPipeline Pipeline = PipelineFactory.GetPipeline();
			foreach (var Revision in Revisions)
			{
				CancellationToken.ThrowIfCancellationRequested();
				HashSet<(string TargetSlug, ArticleReferenceKind Kind)> Wanted =
					ArticleReferenceExtractor.Extract(Revision.Text, Revision.DisplayTitle, Pipeline);
				foreach (ArticleReference Reference in Existing[Revision.Id])
				{
					if (Wanted.Remove((Reference.TargetSlug, Reference.Kind))) continue;
					Context.Remove(Reference);
					Removed++;
				}
				Context.ArticleReferences.AddRange(Wanted.Select(Item =>
					new ArticleReference { ArticleRevisionId = Revision.Id, TargetSlug = Item.TargetSlug, Kind = Item.Kind }));
				Added += Wanted.Count;
			}
			if (Apply) await Context.SaveChangesAsync(CancellationToken);
			await Transaction.CommitAsync(CancellationToken);
			Context.ChangeTracker.Clear();
			LastId = Revisions[^1].Id;
			Scanned += Revisions.Count;
			if (Scanned % 5_000 < BatchSize)
				await Output.WriteLineAsync($"Through revision {LastId}/{UpperId}: read {Scanned}, add {Added}, remove {Removed}.");
		}
		await Output.WriteLineAsync($"{(Apply ? "Applied" : "Dry run complete")}: {Scanned} current revisions, {Added} additions, {Removed} removals.");
	}
}
