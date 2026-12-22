using Ardalis.Specification;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Data.Specifications;

/// <summary>
/// Retrieves recent standard articles for a site and culture that contain a <c>{{CoverCarousel}}</c> directive,
/// most recently added first. Articles with only a <c>{{HeaderImage}}</c> are not candidates: the home grid
/// shows covers alone.
/// </summary>
/// <remarks>
/// An article's place is the ID of its first visible revision, which grows as pages are added and which later edits
/// never change, so a typo fix does not move an old article to the top. SQLite reads it from the
/// <c>IX_ArticleRevisions_ArticleContributors</c> index. Pages continue from that ID rather than an offset, so an
/// article added after the first page loaded does not shift later pages and repeat cards the reader already has. An
/// offset is still accepted for old no-script links.
/// The query must ignore the context's site and culture filters: they would make SQLite read every revision's row
/// instead of the index. The site and culture are matched here directly.
/// </remarks>
public sealed class LatestArticlesWithCoverSpec : Specification<ArticleRevision>
{
	/// <summary>
	/// Initializes a new instance of the <see cref="LatestArticlesWithCoverSpec"/> class.
	/// </summary>
	/// <param name="SiteId">The site identifier to filter by.</param>
	/// <param name="Culture">The culture code to filter by.</param>
	/// <param name="Revisions">Every revision, from the same context as the query, to find when each article was added.</param>
	/// <param name="BeforeId">The first revision ID of the last article already shown, or 0 for the first page.</param>
	/// <param name="Skip">A legacy offset applied after the cursor; 0 for cursor paging.</param>
	/// <param name="Take">The maximum number of candidate articles to retrieve.</param>
	/// <param name="CategorySlug">When set, only articles whose current revision belongs to this category (slug without
	/// the <c>category:</c> prefix); <see langword="null"/> for every article.</param>
	/// <param name="DownloadsOnly">When <see langword="true"/>, restricts candidates to articles containing a
	/// <c>{{DownloadsBox …}}</c> directive so the caller can verify active download records.</param>
	public LatestArticlesWithCoverSpec(int SiteId, string Culture, IQueryable<ArticleRevision> Revisions, int BeforeId, int Skip, int Take,
		string? CategorySlug = null, bool DownloadsOnly = false)
	{
		Query.AsNoTracking()
			.Where(x => x.SiteId == SiteId
				&& x.Culture == Culture
				&& x.IsCurrent
				&& x.DateDeleted == null
				&& x.Type == ArticleType.Article
				&& x.Text.Contains("{{CoverCarousel"));

		if (DownloadsOnly)
		{
			Query.Where(x => x.Text.Contains("{{DownloadsBox "));
		}

		if (CategorySlug is not null)
		{
			Query.Where(x => x.CategoryMemberships.Any(m => m.CategorySlug == CategorySlug));
		}

		if (BeforeId > 0)
		{
			Query.Where(x => Revisions.Where(r => r.CanonicalArticleId == x.CanonicalArticleId && r.DateDeleted == null).Min(r => r.Id) < BeforeId);
		}

		Query.OrderByDescending(x => Revisions.Where(r => r.CanonicalArticleId == x.CanonicalArticleId && r.DateDeleted == null).Min(r => r.Id))
			.Skip(Skip)
			.Take(Take);
	}
}
