using Markdig;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

public static partial class ArticleSaveWarnings
{
	/// <summary>Recognizes issues that have a publication infobox even when the issue eyebrow is missing.</summary>
	/// <param name="Text">The article source.</param>
	/// <returns>Whether the article can be checked against a publication grid.</returns>
	internal static bool IsGridIssue(string? Text) =>
		IsIssueArticle(Text) || Text?.Contains("{{Infobox PublicationIssue", StringComparison.OrdinalIgnoreCase) == true;

	/// <summary>
	/// Checks issue saves against their publication and publication saves against current issue backlinks.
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
		if (Issue && Publication is null)
		{
			return Parent is null ? [] : [$"Cannot check the CoverGrid. Check the issue's publication link /{Parent}."];
		}

		HashSet<string> Expected = new(StringComparer.OrdinalIgnoreCase);
		if (Issue)
		{
			Expected.Add(UrlSlug);
		}
		else
		{
			string Target = UrlSlug.ToLowerInvariant();
			var Sources = Context.ArticleReferences
				.Where(r => r.Kind == ArticleReferenceKind.SourceLink && r.TargetSlug == Target)
				.Join(Context.ArticleRevisions.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent
					&& r.DateDeleted == null && r.Type == ArticleType.Article), r => r.ArticleRevisionId, r => r.Id,
					(Link, Revision) => new { Revision.UrlSlug, Revision.Text });
			await foreach (var Source in Sources.AsAsyncEnumerable().WithCancellation(CancellationToken))
			{
				if (string.Equals(FindPublicationSlug(Source.Text), UrlSlug, StringComparison.OrdinalIgnoreCase)
					&& IsGridIssue(Source.Text))
				{
					Expected.Add(Source.UrlSlug);
				}
			}
		}

		string SourceText = Publication?.Text ?? Text;
		if (Expected.Count == 0 && !SourceText.Contains("{{CoverGrid", StringComparison.Ordinal)) return [];
		List<CoverGridBlock> Grids = [.. Markdown.Parse(SourceText, Pipeline).Descendants<CoverGridBlock>()];
		List<string> Problems = [];
		if (Grids.Any(Grid => Grid.RawContent.ToString().Contains("|~|", StringComparison.Ordinal)
			|| Grid.RawContent.ToString().Contains("|#| Link=", StringComparison.OrdinalIgnoreCase)))
		{
			Problems.Add("CoverGrid found legacy Image/Link/Caption entries. Start each line with the issue slug and remove |~| separators.");
		}

		HashSet<string> Linked = [with(StringComparer.OrdinalIgnoreCase), .. Grids.SelectMany(CoverGridExtension.ReferencedArticleSlugs)];
		Expected.ExceptWith(Linked);
		if (Expected.Count > 0 && Linked.Count > 0)
		{
			// Only pay for rename resolution when a direct comparison leaves a gap.
			var Resolved = await CoverArticleLookup.FindArticlesAsync(Context, SiteId, Culture, Linked, CancellationToken);
			Expected.ExceptWith(Resolved.Values.Select(r => r.Slug));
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
