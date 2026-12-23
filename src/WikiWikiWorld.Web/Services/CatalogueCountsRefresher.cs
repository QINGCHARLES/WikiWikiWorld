using System.Collections.Concurrent;
using Markdig;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.Pages;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Counts each Magazedia edition's publication and issue articles in the background, so the home page masthead can
/// show the numbers without a visitor waiting while every candidate article's Markdown is parsed. For the same reason
/// it also prepares each edition's <see cref="DownloadCatalogue"/>, first, for search.
/// </summary>
/// <remarks>
/// The editions are counted once at startup and then every <see cref="RefreshInterval"/>; the home page reads the last
/// result and shows nothing for an edition that has not been counted yet. A failed count is logged and the previous
/// numbers are kept until the next round.
/// </remarks>
/// <param name="ScopeFactory">Creates a short-lived scope, and with it a database context, for each round of counting.</param>
/// <param name="Logger">Records failed rounds.</param>
public sealed class CatalogueCountsRefresher(
	IServiceScopeFactory ScopeFactory,
	ILogger<CatalogueCountsRefresher> Logger) : BackgroundService
{
	/// <summary>How long the counts are shown before every edition is counted again.</summary>
	private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(30);

	private readonly ConcurrentDictionary<string, CatalogueCounts> CountsByCulture = new(StringComparer.Ordinal);

	/// <summary>Gets the most recent counts for a Magazedia edition.</summary>
	/// <param name="Culture">The edition's content culture.</param>
	/// <returns>The counts, or <see langword="null"/> while the edition has not been counted yet.</returns>
	public CatalogueCounts? GetCounts(string Culture) => CountsByCulture.GetValueOrDefault(Culture);

	/// <summary>
	/// Counts every Magazedia edition straight away, then again on each tick of <see cref="RefreshInterval"/> until the
	/// application stops.
	/// </summary>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>A task that completes once the application stops.</returns>
	protected override async Task ExecuteAsync(CancellationToken CancellationToken)
	{
		using PeriodicTimer Timer = new(RefreshInterval);
		try
		{
			do
			{
				await RefreshAllAsync(CancellationToken);
			}
			while (await Timer.WaitForNextTickAsync(CancellationToken));
		}
		catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
		{
			// Stopping.
		}
	}

	/// <summary>Counts every Magazedia edition that has articles, replacing each edition's numbers as it finishes.</summary>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>A task that completes once every edition has been counted or has failed.</returns>
	private async Task RefreshAllAsync(CancellationToken CancellationToken)
	{
		try
		{
			await using AsyncServiceScope Scope = ScopeFactory.CreateAsyncScope();
			WikiWikiWorldDbContext Context = Scope.ServiceProvider.GetRequiredService<WikiWikiWorldDbContext>();
			List<string> Cultures = await Context.ArticleRevisions
				.AsNoTracking()
				.Where(x => x.SiteId == MagazediaIdentity.SiteId && x.IsCurrent && x.DateDeleted == null)
				.Select(x => x.Culture)
				.Distinct()
				.ToListAsync(CancellationToken);

			DownloadCatalogue Downloads = Scope.ServiceProvider.GetRequiredService<DownloadCatalogue>();
			foreach (string Culture in Cultures)
			{
				await Downloads.RefreshAsync(MagazediaIdentity.SiteId, Culture, CancellationToken);
			}

			foreach (string Culture in Cultures)
			{
				CountsByCulture[Culture] = await CountAsync(Context, Culture, CancellationToken);
			}
		}
		catch (Exception Exception) when (Exception is not OperationCanceledException || !CancellationToken.IsCancellationRequested)
		{
			Logger.LogError(Exception, "Counting Magazedia's publications and issues, or listing their downloads, failed; the previous counts stay until the next round.");
		}
	}

	/// <summary>
	/// Counts one edition's current articles marked as a publication or as an individual issue. Only articles marked by
	/// an Eyebrow or a publication/issue infobox count; the home grid's guess that any cover-bearing article is an issue
	/// does not apply here.
	/// </summary>
	/// <param name="Context">The round's database context.</param>
	/// <param name="Culture">The edition's content culture.</param>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>The edition's counts.</returns>
	private static async Task<CatalogueCounts> CountAsync(WikiWikiWorldDbContext Context, string Culture, CancellationToken CancellationToken)
	{
		List<string> Texts = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(x => x.SiteId == MagazediaIdentity.SiteId && x.Culture == Culture && x.IsCurrent && x.DateDeleted == null
				&& x.Type == ArticleType.Article
				&& (x.Text.Contains("{{Eyebrow") || x.Text.Contains("{{Infobox")))
			.Select(x => x.Text)
			.ToListAsync(CancellationToken);

		int Publications = 0;
		int Issues = 0;
		foreach (string Text in Texts)
		{
			CancellationToken.ThrowIfCancellationRequested();
			switch (IndexModel.ClassifyMarkedKind(Markdown.Parse(Text, IndexModel.PublicationPipeline)))
			{
				case HomeCoverKind.Publication:
					Publications++;
					break;
				case HomeCoverKind.Issue:
					Issues++;
					break;
			}
		}

		return new CatalogueCounts(Publications, Issues);
	}
}
