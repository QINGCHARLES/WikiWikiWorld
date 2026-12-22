using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Keeps <see cref="ArticleReference"/> rows in step with current revisions, in the same EF save as the revision.
/// </summary>
/// <remarks>
/// A revision gets its rows when it becomes current and loses them when it is replaced or deleted. Direct SQL and
/// bulk updates bypass this; run <c>backfill-references</c> after them.
/// </remarks>
/// <param name="PipelineFactory">Supplies the full article pipeline used for parsing.</param>
public sealed class ArticleReferenceSaveInterceptor(IMarkdownPipelineFactory PipelineFactory) : SaveChangesInterceptor
{
	/// <inheritdoc/>
	public override InterceptionResult<int> SavingChanges(DbContextEventData EventData, InterceptionResult<int> Result)
	{
		if (EventData.Context is not DbContext Context) return Result;
		foreach (EntityEntry<ArticleRevision> Entry in GetRevisions(Context))
		{
			if (Entry.State != EntityState.Added) Entry.Collection(r => r.References).Load();
			StageReferences(Context, Entry.Entity);
		}
		Context.ChangeTracker.DetectChanges();
		return Result;
	}

	/// <inheritdoc/>
	public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
		DbContextEventData EventData, InterceptionResult<int> Result, CancellationToken CancellationToken = default)
	{
		CancellationToken.ThrowIfCancellationRequested();
		if (EventData.Context is not DbContext Context) return Result;
		foreach (EntityEntry<ArticleRevision> Entry in GetRevisions(Context))
		{
			if (Entry.State != EntityState.Added) await Entry.Collection(r => r.References).LoadAsync(CancellationToken);
			StageReferences(Context, Entry.Entity);
		}
		Context.ChangeTracker.DetectChanges();
		return Result;
	}

	/// <summary>
	/// Selects revisions whose rows can change: new current ones, and tracked ones that become or stop being current, or
	/// whose text or display title changed while current.
	/// </summary>
	/// <param name="Context">The context currently saving tracked changes.</param>
	/// <returns>A snapshot safe to iterate while reference entities are added or removed.</returns>
	private static List<EntityEntry<ArticleRevision>> GetRevisions(DbContext Context)
	{
		Context.ChangeTracker.DetectChanges();
		return [.. Context.ChangeTracker.Entries<ArticleRevision>().Where(static e =>
		{
			bool IsVisible = IsIndexed(e.Entity);
			if (e.State == EntityState.Added) return IsVisible;
			if (e.State != EntityState.Modified) return false;
			bool WasVisible = e.Property(r => r.IsCurrent).OriginalValue && e.Property(r => r.DateDeleted).OriginalValue is null;
			return IsVisible != WasVisible || (IsVisible && (e.Property(r => r.Text).OriginalValue != e.Entity.Text
				|| e.Property(r => r.DisplayTitle).OriginalValue != e.Entity.DisplayTitle));
		})];
	}

	/// <summary>Tells whether a revision should have reference rows.</summary>
	/// <param name="Revision">The revision being saved.</param>
	/// <returns><see langword="true"/> for a current revision that is not deleted.</returns>
	private static bool IsIndexed(ArticleRevision Revision) => Revision.IsCurrent && Revision.DateDeleted is null;

	/// <summary>Adds missing rows and removes stale ones; safe to repeat when a save is retried.</summary>
	/// <param name="Context">The context that will persist the revision and its references atomically.</param>
	/// <param name="Revision">The revision with its existing references loaded, or a newly added revision.</param>
	private void StageReferences(DbContext Context, ArticleRevision Revision)
	{
		HashSet<(string TargetSlug, ArticleReferenceKind Kind)> Wanted = IsIndexed(Revision)
			? ArticleReferenceExtractor.Extract(Revision.Text, Revision.DisplayTitle, PipelineFactory.GetPipeline())
			: [];
		foreach (ArticleReference Reference in Revision.References.ToArray())
		{
			if (Wanted.Remove((Reference.TargetSlug, Reference.Kind))) continue;
			Revision.References.Remove(Reference);
			Context.Remove(Reference);
		}
		foreach ((string TargetSlug, ArticleReferenceKind Kind) in Wanted)
		{
			Revision.References.Add(new() { TargetSlug = TargetSlug, Kind = Kind });
		}
	}
}
