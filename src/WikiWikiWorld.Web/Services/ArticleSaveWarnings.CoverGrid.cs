using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

public static partial class ArticleSaveWarnings
{
	/// <summary>Reads a single dated issue field. Years alone are too broad to distinguish issues.</summary>
	/// <param name="Document">The parsed issue source.</param>
	/// <returns>The printed date when it includes a month or season and a year.</returns>
	private static string? DatedIssue(MarkdownDocument Document)
	{
		string[] Dates = [.. Document.OfType<InfoboxBlock>()
			.Where(b => string.Equals(b.TypeName, "PublicationIssue", StringComparison.OrdinalIgnoreCase))
			.SelectMany(b => b.Properties.GetValueOrDefault("CoverDate") ?? []).Take(2)];
		return Dates is [string Date] && IssuePeriodRegex().IsMatch(Date) ? Date : null;
	}

	/// <summary>Recognizes dated periods without treating a bare year or unknown date as a match.</summary>
	[GeneratedRegex(@"\b(?:" + MonthPattern + "|" + SeasonPattern + @")\b[^\r\n]{0,48}?\b[0-9]{4}\b",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex IssuePeriodRegex();

	/// <summary>
	/// Looks up other current issues by indexed gallery files or publication backlinks. Verify the infobox
	/// and parsed download boxes after filtering because dates and file hashes can also appear in prose or examples.
	/// </summary>
	/// <param name="Document">The submitted issue parsed with the rendering pipeline.</param>
	/// <param name="Covers">Normalized cover slugs from the submitted gallery.</param>
	/// <param name="UrlSlug">The current slug to exclude from comparisons.</param>
	/// <param name="Parent">The linked publication, if supplied.</param>
	/// <param name="Context">The reference index and article revisions.</param>
	/// <param name="Pipeline">The renderer's Markdown parser.</param>
	/// <param name="SiteId">The saved issue's site.</param>
	/// <param name="Culture">The saved issue's edition.</param>
	/// <param name="CancellationToken">Cancels the candidate query.</param>
	/// <returns>Up to five advisory comparisons. Shared files and matching dates do not establish identity.</returns>
	private static async Task<List<string>> FindIssueMatchesAsync(MarkdownDocument Document, string[] Covers, string UrlSlug, string? Parent,
		WikiWikiWorldDbContext Context, MarkdownPipeline Pipeline, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		string? Date = DatedIssue(Document);
		List<string> Results = [];
		string[] Downloads = [.. Document.Descendants<DownloadsBoxBlock>().Select(b => b.Hash)
			.Where(h => h.Length == 64 && h.All(char.IsAsciiHexDigit)).Distinct(StringComparer.OrdinalIgnoreCase)];
		bool CheckPublication = Parent is not null && (Date is not null || Downloads.Length > 0);
		if (Covers.Length == 0 && !CheckPublication) return Results;

		string? Target = Parent is null ? null : ArticleReferenceExtractor.NormalizeTarget(Parent);
		var References = Context.ArticleReferences.Where(r =>
			(r.Kind == ArticleReferenceKind.CoverCarousel && Covers.Contains(r.TargetSlug))
			|| (CheckPublication && r.Kind == ArticleReferenceKind.SourceLink && r.TargetSlug == Target))
			.GroupBy(r => r.ArticleRevisionId)
			.Select(g => new { RevisionId = g.Key, Shared = g.Any(r => r.Kind == ArticleReferenceKind.CoverCarousel) });
		var Candidates = References.Join(Context.ArticleRevisions.Where(r => r.SiteId == SiteId && r.Culture == Culture
				&& r.IsCurrent && r.DateDeleted == null && r.Type == ArticleType.Article && r.UrlSlug != UrlSlug),
				x => x.RevisionId, r => r.Id, (x, r) => new { x.Shared, r.UrlSlug, r.Text })
			.Where(x => x.Shared || (Date != null && x.Text.Contains(Date))
				|| Downloads.Any(h => EF.Functions.Like(x.Text, "%" + h + "%")))
			.OrderByDescending(x => x.Shared).ThenBy(x => x.UrlSlug);
		await foreach (var Candidate in Candidates.AsAsyncEnumerable().WithCancellation(CancellationToken))
		{
			if (!IsGridIssue(Candidate.Text) || string.Equals(Candidate.UrlSlug, UrlSlug, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			bool SamePublication = CheckPublication && string.Equals(FindPublicationSlug(Candidate.Text), Parent, StringComparison.OrdinalIgnoreCase);
			if (!Candidate.Shared && !SamePublication) continue;

			MarkdownDocument? Other = SamePublication && (!Candidate.Shared || Downloads.Length > 0)
				? Markdown.Parse(Candidate.Text, Pipeline) : null;
			if (Other is not null && Downloads.Length > 0 && Other.Descendants<DownloadsBoxBlock>()
				.Select(b => b.Hash).FirstOrDefault(h => Downloads.Contains(h, StringComparer.OrdinalIgnoreCase)) is { } SharedHash)
			{
				Results.Add($"/{Candidate.UrlSlug} also links to this download (SHA-256 starts with {SharedHash[..12]}). Check that the file contains both issues.");
			}
			if (Results.Count < 5 && (Candidate.Shared || (Other is not null && Date is not null && DatedIssue(Other) == Date)))
			{
				string Reason = Candidate.Shared ? "uses the same cover file" : "has the same publication and cover date";
				Results.Add($"Possible duplicate issue. /{Candidate.UrlSlug} {Reason}. Check the numbering, edition and cover variants before combining articles.");
			}
			if (Results.Count == 5) break;
		}
		return Results;
	}

	/// <summary>Recognizes issues that have a publication infobox even when the issue eyebrow is missing.</summary>
	/// <param name="Text">The article source.</param>
	/// <returns>Whether the article can be checked against a publication grid.</returns>
	internal static bool IsGridIssue(string? Text) =>
		IsIssueArticle(Text) || Text?.Contains("{{Infobox PublicationIssue", StringComparison.OrdinalIgnoreCase) == true;

	/// <summary>
	/// Checks for duplicate issues, shared downloads, missing links and grid overrides absent from the linked issue gallery.
	/// Neither side writes the other. A missing article link is different from a tile with no image.
	/// </summary>
	/// <param name="Text">The saved article source.</param>
	/// <param name="UrlSlug">The saved article's current slug.</param>
	/// <param name="Publication">The publication already loaded for issue title checks, when found.</param>
	/// <param name="Context">The current edition's database context.</param>
	/// <param name="Pipeline">The same parser that renders the publication.</param>
	/// <param name="SiteId">The saved article's site.</param>
	/// <param name="Culture">The saved article's language.</param>
	/// <param name="CancellationToken">Cancels reference and rename lookups.</param>
	/// <returns>Advisory messages for the editor and API client, capped for large runs.</returns>
	internal static async Task<IReadOnlyList<string>> FindGridProblemsAsync(string? Text, string? UrlSlug, IssuePublication? Publication,
		WikiWikiWorldDbContext Context, MarkdownPipeline Pipeline, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(UrlSlug)) return [];
		Text ??= "";
		bool Issue = IsGridIssue(Text);
		string? Parent = FindPublicationSlug(Text);
		List<string> Problems = [];
		string[] Covers = [];
		if (Issue)
		{
			MarkdownDocument Document = Markdown.Parse(Text, Pipeline);
			Covers = [.. Document.Descendants<CoverCarouselBlock>()
				.SelectMany(b => CoverCarouselExtension.ParseEntries(b.RawContent.ToString()))
				.Select(e => ArticleReferenceExtractor.NormalizeTarget(e.Slug)).Distinct(StringComparer.Ordinal)];
			Problems = await FindIssueMatchesAsync(Document, Covers, UrlSlug, Parent, Context, Pipeline, SiteId, Culture, CancellationToken);
		}
		if (Issue && Publication is null)
		{
			if (Parent is not null) Problems.Add($"Cannot check the CoverGrid. Check the issue's publication link /{Parent}.");
			return Problems;
		}

		Dictionary<string, int> Revisions = new(StringComparer.OrdinalIgnoreCase);
		if (Issue)
		{
			Revisions.Add(UrlSlug, 0); // The submitted gallery takes precedence over the stored revision.
		}
		else
		{
			string Target = UrlSlug.ToLowerInvariant();
			var Sources = Context.ArticleReferences
				.Where(r => r.Kind == ArticleReferenceKind.SourceLink && r.TargetSlug == Target)
				.Join(Context.ArticleRevisions.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent
					&& r.DateDeleted == null && r.Type == ArticleType.Article), r => r.ArticleRevisionId, r => r.Id,
					(Link, Revision) => new { Revision.Id, Revision.UrlSlug, Revision.Text });
			await foreach (var Source in Sources.AsAsyncEnumerable().WithCancellation(CancellationToken))
			{
				if (string.Equals(FindPublicationSlug(Source.Text), UrlSlug, StringComparison.OrdinalIgnoreCase)
					&& IsGridIssue(Source.Text))
				{
					Revisions[Source.UrlSlug] = Source.Id;
				}
			}
		}

		string SourceText = Publication?.Text ?? Text;
		if (Revisions.Count == 0 && !SourceText.Contains("{{CoverGrid", StringComparison.Ordinal)) return [];
		List<CoverGridBlock> Grids = [.. Markdown.Parse(SourceText, Pipeline).Descendants<CoverGridBlock>()];

		if (Grids.Any(Grid => Grid.RawContent.ToString().Contains("|~|", StringComparison.Ordinal)
			|| Grid.RawContent.ToString().Contains("|#| Link=", StringComparison.OrdinalIgnoreCase)))
		{
			Problems.Add("CoverGrid found legacy Image/Link/Caption entries. Start each line with the issue slug and remove |~| separators.");
		}

		(string Article, string? Cover)[] Tiles = [.. Grids.SelectMany(CoverGridExtension.LinkedTiles)];
		HashSet<string> Linked = [with(StringComparer.OrdinalIgnoreCase), .. Tiles.Select(t => t.Article)];
		HashSet<string> Expected = [with(StringComparer.OrdinalIgnoreCase), .. Revisions.Keys];
		Expected.ExceptWith(Linked);
		Dictionary<string, CoverArticleLookup.Article> Resolved = [];
		if (Expected.Count > 0 && Linked.Count > 0)
		{
			// Only pay for rename resolution when a direct comparison leaves a gap.
			Resolved = await CoverArticleLookup.FindArticlesAsync(Context, SiteId, Culture, Linked, CancellationToken);
			Expected.ExceptWith(Resolved.Values.Select(r => r.Slug));
		}

		var Overrides = Tiles.Where(t => t.Cover is not null)
			.Select(t => (Slug: Resolved.GetValueOrDefault(t.Article)?.Slug ?? t.Article,
				File: ArticleReferenceExtractor.NormalizeTarget(t.Cover!)))
			.Where(t => Revisions.ContainsKey(t.Slug)).Distinct().ToArray();
		if (Overrides.Length > 0)
		{
			// A publication can list thousands of issues. Read just the indexed gallery references for pinned tiles.
			HashSet<(int Revision, string File)> Gallery = [];
			if (!Issue)
			{
				int[] Ids = [.. Overrides.Select(t => Revisions[t.Slug]).Distinct()];
				var Files = Context.ArticleReferences
					.Where(r => r.Kind == ArticleReferenceKind.CoverCarousel && Ids.Contains(r.ArticleRevisionId))
					.Select(r => new { r.ArticleRevisionId, r.TargetSlug });
				await foreach (var File in Files.AsAsyncEnumerable().WithCancellation(CancellationToken))
				{
					Gallery.Add((File.ArticleRevisionId, File.TargetSlug));
				}
			}
			int Count = 0;
			foreach ((string Slug, string File) in Overrides)
			{
				if (Issue ? Covers.Contains(File, StringComparer.Ordinal) : Gallery.Contains((Revisions[Slug], File)))
				{
					continue;
				}
				Problems.Add($"CoverGrid on /{Parent ?? UrlSlug} sets CoverImage=file:{File} for /{Slug}, but that file is absent from the issue gallery. Check the image or remove CoverImage to follow the issue cover.");
				if (++Count == 5) break;
			}
		}
		if (Expected.Count > 0)
		{
			string Examples = string.Join(", ", Expected.Order(StringComparer.Ordinal).Take(5));
			string Noun = Expected.Count == 1 ? "issue link" : "issue links";
			Problems.Add($"CoverGrid for {Publication?.Title ?? UrlSlug} is missing {Expected.Count} {Noun}. Add each issue slug on its own line. Missing slugs include {Examples}.");
		}
		return Problems;
	}
}
