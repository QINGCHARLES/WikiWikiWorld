using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Pages;

namespace WikiWikiWorld.Web.Services;

/// <summary>An article with at least one file a reader can download now.</summary>
/// <param name="Title">The article title, "Publication - Issue - Date".</param>
/// <param name="UrlSlug">The article slug.</param>
/// <param name="Formats">The files' formats without repeats, such as "PDF, ZIP".</param>
/// <param name="SizeBytes">The files' combined size.</param>
/// <param name="SortMonth">The cover date as year × 100 + month, for newest-first lists; 0 when the title has no year.</param>
/// <param name="CoverSlug">The normalized file slug of the first cover, or <see langword="null"/> without one.</param>
/// <param name="Prose">The article's readable text on one line, for searching.</param>
public sealed record DownloadableArticle(string Title, string UrlSlug, string Formats, long SizeBytes, int SortMonth, string? CoverSlug, string Prose)
{
	/// <summary>Gets the article's site-relative address.</summary>
	public string Path => ArticleUrlHelper.BuildArticlePath(UrlSlug, ArticleType.Article);
}

/// <summary>
/// Lists the articles of one edition that offer a download, so search can put them first and label them. A download
/// counts when the article's <c>{{DownloadsBox}}</c> would show it: an active record, not rejected, with a web address.
/// </summary>
/// <param name="Context">The database context for the current request.</param>
/// <param name="MemoryCache">Holds each edition's list for a minute.</param>
/// <param name="Versions">Renews an edition's list at once when one of its articles changes.</param>
public sealed partial class DownloadCatalogue(WikiWikiWorldDbContext Context, IMemoryCache MemoryCache, EditionCacheVersions Versions)
{
	// Catalogue misses are shared across request scopes, separately for each site and edition.
	private static readonly ConcurrentDictionary<(int SiteId, string Culture), SemaphoreSlim> LoadGates = new();

	/// <summary>Month and season names in English titles, with the month each sorts as. A winter dated to one year opens it.</summary>
	private static readonly Dictionary<string, int> PeriodMonths = new(StringComparer.Ordinal)
	{
		["January"] = 1, ["February"] = 2, ["March"] = 3, ["April"] = 4, ["May"] = 5, ["June"] = 6,
		["July"] = 7, ["August"] = 8, ["September"] = 9, ["October"] = 10, ["November"] = 11, ["December"] = 12,
		["Winter"] = 1, ["Spring"] = 4, ["Summer"] = 7, ["Autumn"] = 10, ["Fall"] = 10, ["Holiday"] = 12
	};

	/// <summary>Gets an edition's downloadable articles by slug.</summary>
	/// <param name="SiteId">The site serving the request.</param>
	/// <param name="Culture">The edition's content culture.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The articles by slug; empty when the edition offers no downloads.</returns>
	public async Task<IReadOnlyDictionary<string, DownloadableArticle>> GetAsync(int SiteId, string Culture, CancellationToken CancellationToken)
	{
		var CacheKey = (typeof(DownloadCatalogue), SiteId, Culture, Versions.GetVersion(SiteId, Culture));
		if (MemoryCache.TryGetValue(CacheKey, out IReadOnlyDictionary<string, DownloadableArticle>? Cached) && Cached is not null)
		{
			return Cached;
		}

		SemaphoreSlim Gate = LoadGates.GetOrAdd((SiteId, Culture), static _ => new(1, 1));
		await Gate.WaitAsync(CancellationToken);
		try
		{
			// A save may have changed the edition while this request waited for another scope's load.
			CacheKey = (typeof(DownloadCatalogue), SiteId, Culture, Versions.GetVersion(SiteId, Culture));
			if (MemoryCache.TryGetValue(CacheKey, out Cached) && Cached is not null) return Cached;

			IReadOnlyDictionary<string, DownloadableArticle> Loaded = await LoadAsync(SiteId, Culture, CancellationToken);
			return MemoryCache.Set(CacheKey, Loaded, TimeSpan.FromMinutes(1));
		}
		finally
		{
			Gate.Release();
		}
	}

	/// <summary>
	/// Warms an empty catalogue or reparses existing revisions ahead of the next list renewal. <see cref="CatalogueCountsRefresher"/> does
	/// this at startup and every half hour. Readers can use the previous parsed revisions during a scheduled refresh.
	/// </summary>
	/// <param name="SiteId">The site to read.</param>
	/// <param name="Culture">The edition to read.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>A task that completes once the list is ready.</returns>
	public async Task RefreshAsync(int SiteId, string Culture, CancellationToken CancellationToken)
	{
		// An empty edition needs only the normal shared load. Reparse an existing store off the request path.
		if (MemoryCache.TryGetValue((typeof(ParsedRevision), SiteId, Culture), out _))
		{
			await ParseNewRevisionsAsync(SiteId, Culture, CancellationToken, StartOver: true);
		}
		await GetAsync(SiteId, Culture, CancellationToken);
	}

	/// <summary>Reads the articles that carry a downloads box and keeps those with a file on offer.</summary>
	/// <param name="SiteId">The site to read.</param>
	/// <param name="Culture">The edition to read.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The downloadable articles by slug.</returns>
	private async Task<IReadOnlyDictionary<string, DownloadableArticle>> LoadAsync(int SiteId, string Culture, CancellationToken CancellationToken)
	{
		Dictionary<string, DownloadableArticle> Result = [with(StringComparer.OrdinalIgnoreCase)];
		List<DownloadUrl> Records = await Context.DownloadUrls
			.AsNoTracking()
			.Where(d => d.SiteId == SiteId
				&& !Context.DownloadUrlStatuses.Any(s => s.Id == d.DownloadUrlStatusId && s.Status == DownloadsBoxExtension.RejectedStatus))
			.ToListAsync(CancellationToken);
		// The newest record wins if a hash still has more than one, as in the article's own box.
		Dictionary<string, DownloadUrl> Downloads = Records
			.Where(d => DownloadsBoxExtension.IsWebAddress(d.DownloadUrls))
			.GroupBy(d => d.HashSha256, StringComparer.Ordinal)
			.ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.DateCreated).ThenByDescending(d => d.Id).First(), StringComparer.Ordinal);
		if (Downloads.Count == 0)
		{
			return Result;
		}

		ConcurrentDictionary<int, ParsedRevision?> Parsed = await ParseNewRevisionsAsync(SiteId, Culture, CancellationToken);
		int[] RevisionIds = [.. Parsed.Where(p => p.Value is not null).Select(p => p.Key)];
		// Titles and slugs are read again because a rename can change them without a new revision.
		var Articles = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => RevisionIds.Contains(r.Id) && r.IsCurrent && r.Type == ArticleType.Article)
			.Select(r => new { r.Id, r.Title, r.UrlSlug })
			.ToListAsync(CancellationToken);
		foreach (var Article in Articles)
		{
			// Another request may have dropped a revision that was superseded meanwhile.
			if (!Parsed.TryGetValue(Article.Id, out ParsedRevision? Revision) || Revision is null)
			{
				continue;
			}

			List<DownloadUrl> Files = [.. Revision.Hashes.Select(h => Downloads.GetValueOrDefault(h)).OfType<DownloadUrl>()];
			if (Files.Count == 0)
			{
				continue;
			}

			Result[Article.UrlSlug] = new(
				Article.Title,
				Article.UrlSlug,
				string.Join(", ", Files.Select(DownloadsBoxExtension.FileFormat).Where(f => f.Length > 0).Distinct()),
				Files.Sum(f => f.FileSizeBytes),
				GetSortMonth(Article.Title),
				Revision.CoverSlug,
				Revision.Prose);
		}

		return Result;
	}

	/// <summary>
	/// Parses the current revisions not seen before. A saved revision keeps its text, so each is parsed once, and
	/// renewing the list costs little. The parsed revisions are dropped after an hour, in case a script changed one.
	/// </summary>
	/// <param name="SiteId">The site to read.</param>
	/// <param name="Culture">The edition to read.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <param name="StartOver">Whether to parse every revision again and replace the store.</param>
	/// <returns>The edition's revisions by id; <see langword="null"/> for those without a downloads box.</returns>
	private async Task<ConcurrentDictionary<int, ParsedRevision?>> ParseNewRevisionsAsync(int SiteId, string Culture, CancellationToken CancellationToken, bool StartOver = false)
	{
		var CacheKey = (typeof(ParsedRevision), SiteId, Culture);
		if (!MemoryCache.TryGetValue(CacheKey, out ConcurrentDictionary<int, ParsedRevision?>? Parsed) || Parsed is null || StartOver)
		{
			Parsed = [];
		}

		IQueryable<ArticleRevision> Current = Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == ArticleType.Article);
		HashSet<int> CurrentIds = [.. await Current.Select(r => r.Id).ToListAsync(CancellationToken)];
		foreach (int Id in Parsed.Keys.Where(k => !CurrentIds.Contains(k)))
		{
			Parsed.TryRemove(Id, out _);
		}

		int[] NewIds = [.. CurrentIds.Where(i => !Parsed.ContainsKey(i))];
		if (NewIds.Length == 0)
		{
			return Parsed;
		}

		// An empty store reads the whole edition; later only the revisions saved since.
		bool IsFirstRead = Parsed.IsEmpty;
		IQueryable<ArticleRevision> New = IsFirstRead ? Current : Current.Where(r => NewIds.Contains(r.Id));
		var Texts = await New
			.Where(r => r.Text.Contains("{{DownloadsBox "))
			.Select(r => new { r.Id, r.Text })
			.ToListAsync(CancellationToken);
		foreach (var Revision in Texts)
		{
			CancellationToken.ThrowIfCancellationRequested();
			MarkdownDocument Document = Markdown.Parse(Revision.Text, IndexModel.PublicationPipeline);
			string? CoverReference = ArticleCoverReference.Extract(Revision.Text);
			Parsed[Revision.Id] = new(
				[.. Document.Descendants<DownloadsBoxBlock>().Select(b => b.Hash.ToLowerInvariant()).Distinct(StringComparer.Ordinal)],
				string.IsNullOrEmpty(CoverReference) ? null : SlugHelper.NormalizeReference(CoverReference),
				ArticleSearchService.ToPlainProse(Revision.Text));
		}

		foreach (int Id in NewIds)
		{
			Parsed.TryAdd(Id, null);
		}

		return IsFirstRead ? MemoryCache.Set(CacheKey, Parsed, TimeSpan.FromHours(1)) : Parsed;
	}

	/// <summary>
	/// Reads the last year in a title with the last month or season named, so "December 2021/January 2022" sorts as
	/// January 2022 and "Winter 2026-2027" as the start of 2027.
	/// </summary>
	/// <param name="Title">The article title.</param>
	/// <returns>Year × 100 + month; the month is 0 when none is named, and the whole is 0 without a year.</returns>
	private static int GetSortMonth(string Title)
	{
		Match Year = YearRegex().Match(Title);
		if (!Year.Success)
		{
			return 0;
		}

		int Separator = Title.IndexOf(" - ", StringComparison.Ordinal);
		string Issue = Separator < 0 ? Title : Title[Separator..];
		int Month = WordRegex().Matches(Issue).Select(m => PeriodMonths.GetValueOrDefault(m.Value)).LastOrDefault(m => m > 0);
		return int.Parse(Year.Value, CultureInfo.InvariantCulture) * 100 + Month;
	}

	/// <summary>What the list needs from one revision's text.</summary>
	/// <param name="Hashes">The lowercase hashes of the files in its downloads boxes.</param>
	/// <param name="CoverSlug">The normalized file slug of its first cover, if any.</param>
	/// <param name="Prose">Its readable text on one line.</param>
	private sealed record ParsedRevision(string[] Hashes, string? CoverSlug, string Prose);

	/// <summary>Matches the last four-digit year in a title.</summary>
	[GeneratedRegex(@"(?<!\d)(?:1[6-9]|20)\d\d(?!\d)", RegexOptions.RightToLeft | RegexOptions.CultureInvariant)]
	private static partial Regex YearRegex();

	/// <summary>Matches one capitalized word, the shape of an English month or season.</summary>
	[GeneratedRegex(@"[A-Z][a-z]+", RegexOptions.CultureInvariant)]
	private static partial Regex WordRegex();
}
