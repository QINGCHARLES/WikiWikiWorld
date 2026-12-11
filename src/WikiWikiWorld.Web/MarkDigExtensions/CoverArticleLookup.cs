using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Resolves same-edition article and cover references for cover-based article links.</summary>
internal static class CoverArticleLookup
{
	/// <summary>Identifies a current article and supplies the text needed to locate its primary cover.</summary>
	/// <param name="Id">The canonical article ID, shared across renames.</param>
	/// <param name="Slug">The current article slug.</param>
	/// <param name="Title">The full article title.</param>
	/// <param name="Text">The current article Markdown.</param>
	/// <param name="Type">The article namespace.</param>
	internal sealed record Article(Guid Id, string Slug, string Title, string Text, ArticleType Type);

	/// <summary>Describes an image from the current file revision without loading its binary data.</summary>
	/// <param name="Url">The revision's local image URL.</param>
	/// <param name="SrcSet">The optional responsive source list.</param>
	/// <param name="WidthPixels">The uploaded image width, if recorded.</param>
	/// <param name="HeightPixels">The uploaded image height, if recorded.</param>
	internal sealed record Image(string Url, string? SrcSet, int? WidthPixels, int? HeightPixels);

	/// <summary>Describes a cover file article and any image available to render.</summary>
	/// <param name="Slug">The current file article slug.</param>
	/// <param name="Title">The cover file article's title.</param>
	/// <param name="Image">The resolved image, or null when the file revision is unavailable.</param>
	internal sealed record Cover(string Slug, string Title, Image? Image);

	/// <summary>Finds active articles by current slug, then follows unclaimed former slugs to their current revisions.</summary>
	/// <param name="Context">The read context for article revisions.</param>
	/// <param name="SiteId">The site containing the source page.</param>
	/// <param name="Culture">The language edition containing the source page.</param>
	/// <param name="Slugs">The authored article slugs to find.</param>
	/// <param name="CancellationToken">Cancels database work when the caller stops.</param>
	/// <returns>A lookup keyed by authored slug, excluding unresolved references.</returns>
	internal static async Task<Dictionary<string, Article>> FindArticlesAsync(WikiWikiWorldDbContext Context, int SiteId,
		string Culture, HashSet<string> Slugs, CancellationToken CancellationToken)
	{
		Dictionary<string, Article> Lookup = new(StringComparer.OrdinalIgnoreCase);
		if (Slugs.Count == 0) return Lookup;

		IQueryable<ArticleRevision> Edition = Context.ArticleRevisions.AsNoTracking()
			.Where(Revision => Revision.SiteId == SiteId && Revision.Culture == Culture && Revision.DateDeleted == null);
		IQueryable<ArticleRevision> Current = Edition.Where(Revision => Revision.IsCurrent);
		List<Article> Articles = await Current.Where(Revision => Slugs.Contains(Revision.UrlSlug))
			.Select(Revision => new Article(Revision.CanonicalArticleId, Revision.UrlSlug, Revision.Title, Revision.Text, Revision.Type))
			.ToListAsync(CancellationToken);
		foreach (Article Entry in Articles)
		{
			Lookup.Add(Entry.Slug, Entry);
		}

		HashSet<string> FormerSlugs = [with(StringComparer.OrdinalIgnoreCase), .. Slugs.Where(Slug => !Lookup.ContainsKey(Slug))];
		if (FormerSlugs.Count == 0) return Lookup;

		var FormerRevisions = await Edition.Where(Revision => !Revision.IsCurrent && FormerSlugs.Contains(Revision.UrlSlug))
			.Select(Revision => new { Revision.UrlSlug, Revision.CanonicalArticleId, Revision.DateCreated })
			.ToListAsync(CancellationToken);
		Dictionary<string, Guid> FormerArticleIds = FormerRevisions.GroupBy(Revision => Revision.UrlSlug, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(Group => Group.Key, Group => Group.MaxBy(Revision => Revision.DateCreated)!.CanonicalArticleId, StringComparer.OrdinalIgnoreCase);
		if (FormerArticleIds.Count == 0) return Lookup;

		HashSet<Guid> RenamedIds = [.. FormerArticleIds.Values];
		Dictionary<Guid, Article> Renamed = await Current.Where(Revision => RenamedIds.Contains(Revision.CanonicalArticleId))
			.Select(Revision => new Article(Revision.CanonicalArticleId, Revision.UrlSlug, Revision.Title, Revision.Text, Revision.Type))
			.ToDictionaryAsync(Entry => Entry.Id, CancellationToken);
		foreach ((string FormerSlug, Guid ArticleId) in FormerArticleIds)
		{
			if (Renamed.TryGetValue(ArticleId, out Article? Entry)) Lookup.Add(FormerSlug, Entry);
		}
		return Lookup;
	}

	/// <summary>Reads the active file articles and current file revisions needed to render a batch of covers.</summary>
	/// <param name="Context">The read context for article and file revisions.</param>
	/// <param name="SiteId">The site in which to find the file articles and serve images.</param>
	/// <param name="Culture">The source page's language edition.</param>
	/// <param name="Slugs">The canonical file article slugs.</param>
	/// <param name="CancellationToken">Cancels database work when the caller stops.</param>
	/// <returns>A cover lookup keyed by file article slug, including title-only matches.</returns>
	internal static async Task<Dictionary<string, Cover>> FindCoversAsync(WikiWikiWorldDbContext Context, int SiteId,
		string Culture, HashSet<string> Slugs, CancellationToken CancellationToken)
	{
		Dictionary<string, Cover> Lookup = new(StringComparer.OrdinalIgnoreCase);
		if (Slugs.Count == 0) return Lookup;

		var CoverArticles = await CurrentFileArticles(Context, SiteId, Culture)
			.Where(Revision => Slugs.Contains(Revision.UrlSlug))
			.Select(Revision => new { Revision.UrlSlug, Revision.Title, FileId = Revision.CanonicalFileId!.Value })
			.ToListAsync(CancellationToken);
		if (CoverArticles.Count == 0) return Lookup;

		HashSet<Guid> FileIds = [.. CoverArticles.Select(Entry => Entry.FileId)];
		var Files = await Context.FileRevisions.AsNoTracking()
			.Where(File => FileIds.Contains(File.CanonicalFileId) && File.IsCurrent == true)
			.Select(File => new { File.CanonicalFileId, File.Id, File.Filename, File.ImageWidthPixels, File.ImageHeightPixels })
			.ToDictionaryAsync(File => File.CanonicalFileId, CancellationToken);
		foreach (var Entry in CoverArticles)
		{
			Image? CoverImage = null;
			if (Files.TryGetValue(Entry.FileId, out var File))
			{
				CoverImage = new(
					ImageUrlHelper.BuildImageUrl(SiteId, File.CanonicalFileId, File.Id, File.Filename),
					ImageUrlHelper.BuildSrcSet(SiteId, File.CanonicalFileId, File.Id, File.Filename, File.ImageWidthPixels),
					File.ImageWidthPixels, File.ImageHeightPixels);
			}
			Lookup.Add(Entry.UrlSlug, new(Entry.UrlSlug, Entry.Title, CoverImage));
		}
		return Lookup;
	}

	/// <summary>Scopes cover references to current, undeleted File articles with a file identity.</summary>
	/// <param name="Context">The database context for reading article revisions.</param>
	/// <param name="SiteId">The source article's site.</param>
	/// <param name="Culture">The source article's language edition.</param>
	/// <returns>A read-only query of the eligible File articles in that edition.</returns>
	internal static IQueryable<ArticleRevision> CurrentFileArticles(WikiWikiWorldDbContext Context, int SiteId, string Culture) =>
		Context.ArticleRevisions.AsNoTracking().Where(Revision =>
			Revision.SiteId == SiteId && Revision.Culture == Culture && Revision.Type == ArticleType.File &&
			Revision.IsCurrent && Revision.DateDeleted == null && Revision.CanonicalFileId.HasValue);
}
