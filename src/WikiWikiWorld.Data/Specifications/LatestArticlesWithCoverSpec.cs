using Ardalis.Specification;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Data.Specifications;

/// <summary>
/// Retrieves recent standard articles for a site and culture that contain a <c>{{CoverCarousel}}</c> directive,
/// newest current revision first. Articles with only a <c>{{HeaderImage}}</c> are not candidates: the home grid
/// shows covers alone.
/// </summary>
/// <remarks>
/// Pages continue from a cursor (the last revision shown, by timestamp and ID) rather than an offset, so an
/// article created or edited after the first page loaded moves to the top without shifting later pages and
/// repeating cards the reader already has. An offset is still accepted for old no-script links.
/// </remarks>
public sealed class LatestArticlesWithCoverSpec : Specification<ArticleRevision>
{
	/// <summary>
	/// Initializes a new instance of the <see cref="LatestArticlesWithCoverSpec"/> class.
	/// </summary>
	/// <param name="SiteId">The site identifier to filter by.</param>
	/// <param name="Culture">The culture code to filter by.</param>
	/// <param name="Before">The timestamp of the last revision already shown, or <see langword="null"/> for the first page.</param>
	/// <param name="BeforeId">The ID of the last revision already shown, the tie-breaker for equal timestamps.</param>
	/// <param name="Skip">A legacy offset applied after the cursor; 0 for cursor paging.</param>
	/// <param name="Take">The maximum number of candidate articles to retrieve.</param>
	/// <param name="CategorySlug">When set, only articles whose current revision belongs to this category (slug without
	/// the <c>category:</c> prefix); <see langword="null"/> for every article.</param>
	/// <param name="DownloadsOnly">When <see langword="true"/>, restricts candidates to articles containing a
	/// <c>{{DownloadsBox …}}</c> directive so the caller can verify active download records.</param>
	public LatestArticlesWithCoverSpec(int SiteId, string Culture, DateTimeOffset? Before, int BeforeId, int Skip, int Take,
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

		if (Before is not null)
		{
			Query.Where(x => x.DateCreated < Before || (x.DateCreated == Before && x.Id < BeforeId));
		}

		Query.OrderByDescending(x => x.DateCreated)
			.ThenByDescending(x => x.Id)
			.Skip(Skip)
			.Take(Take);
	}
}
