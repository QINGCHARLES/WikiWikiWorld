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
/// <param name="RevisionId">The article's current revision.</param>
/// <param name="Title">The article title, "Publication - Issue - Date".</param>
/// <param name="UrlSlug">The article slug.</param>
/// <param name="Formats">The files' formats without repeats, such as "PDF, ZIP".</param>
/// <param name="SizeBytes">The files' combined size.</param>
/// <param name="SortMonth">The cover date as year × 100 + month, for newest-first lists; 0 when the title has no year.</param>
/// <param name="CoverSlug">The normalized file slug of the first cover, or <see langword="null"/> without one.</param>
public sealed record DownloadableArticle(int RevisionId, string Title, string UrlSlug, string Formats, long SizeBytes, int SortMonth, string? CoverSlug)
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

		IReadOnlyDictionary<string, DownloadableArticle> Loaded = await LoadAsync(SiteId, Culture, CancellationToken);
		return MemoryCache.Set(CacheKey, Loaded, TimeSpan.FromMinutes(1));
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

		var Articles = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.Type == ArticleType.Article && r.Text.Contains("{{DownloadsBox "))
			.Select(r => new { r.Id, r.Title, r.UrlSlug, r.Text })
			.ToListAsync(CancellationToken);
		foreach (var Article in Articles)
		{
			MarkdownDocument Document = Markdown.Parse(Article.Text, IndexModel.PublicationPipeline);
			List<DownloadUrl> Files = [];
			foreach (string Hash in Document.Descendants<DownloadsBoxBlock>().Select(b => b.Hash.ToLowerInvariant()).Distinct(StringComparer.Ordinal))
			{
				if (Downloads.TryGetValue(Hash, out DownloadUrl? File))
				{
					Files.Add(File);
				}
			}

			if (Files.Count == 0)
			{
				continue;
			}

			string? CoverReference = ArticleCoverReference.Extract(Article.Text);
			Result[Article.UrlSlug] = new(
				Article.Id,
				Article.Title,
				Article.UrlSlug,
				string.Join(", ", Files.Select(DownloadsBoxExtension.FileFormat).Where(f => f.Length > 0).Distinct()),
				Files.Sum(f => f.FileSizeBytes),
				GetSortMonth(Article.Title),
				string.IsNullOrEmpty(CoverReference) ? null : SlugHelper.NormalizeReference(CoverReference));
		}

		return Result;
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

	/// <summary>Matches the last four-digit year in a title.</summary>
	[GeneratedRegex(@"(?<!\d)(?:1[6-9]|20)\d\d(?!\d)", RegexOptions.RightToLeft | RegexOptions.CultureInvariant)]
	private static partial Regex YearRegex();

	/// <summary>Matches one capitalized word, the shape of an English month or season.</summary>
	[GeneratedRegex(@"[A-Z][a-z]+", RegexOptions.CultureInvariant)]
	private static partial Regex WordRegex();
}
