using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Services;

/// <summary>A cover's public addresses and recorded size.</summary>
/// <param name="Url">The original image's site-relative URL.</param>
/// <param name="SrcSet">The smaller display sizes plus the original, or <see langword="null"/> when it has none.</param>
/// <param name="WidthPixels">The original's width, when recorded.</param>
/// <param name="HeightPixels">The original's height, when recorded.</param>
public sealed record CoverImage(string Url, string? SrcSet, int? WidthPixels, int? HeightPixels);

/// <summary>Finds the current images behind the File articles that covers name.</summary>
public static class CoverImageLookup
{
	/// <summary>Resolves file-article slugs to their current images in one site and language.</summary>
	/// <param name="Context">The database context.</param>
	/// <param name="SiteId">The site that owns the files.</param>
	/// <param name="Culture">The edition whose File articles are read.</param>
	/// <param name="Slugs">Normalized file-article slugs.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The images by slug, without the slugs that have no current file.</returns>
	public static async Task<Dictionary<string, CoverImage>> LoadAsync(
		WikiWikiWorldDbContext Context, int SiteId, string Culture, IReadOnlyCollection<string> Slugs, CancellationToken CancellationToken)
	{
		Dictionary<string, CoverImage> Images = [with(StringComparer.OrdinalIgnoreCase)];
		if (Slugs.Count == 0)
		{
			return Images;
		}

		var ImageArticles = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && Slugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null && x.CanonicalFileId.HasValue)
			.Select(x => new { x.UrlSlug, CanonicalFileId = x.CanonicalFileId!.Value })
			.ToListAsync(CancellationToken);
		if (ImageArticles.Count == 0)
		{
			return Images;
		}

		List<Guid> FileIds = [.. ImageArticles.Select(x => x.CanonicalFileId).Distinct()];
		var Files = await Context.FileRevisions
			.AsNoTracking()
			.Where(f => FileIds.Contains(f.CanonicalFileId) && f.IsCurrent == true && f.DateDeleted == null)
			.Select(f => new { f.CanonicalFileId, f.Id, f.Filename, f.ImageWidthPixels, f.ImageHeightPixels })
			.ToDictionaryAsync(f => f.CanonicalFileId, CancellationToken);

		foreach (var Article in ImageArticles)
		{
			if (Files.TryGetValue(Article.CanonicalFileId, out var File))
			{
				Images[Article.UrlSlug] = new(
					ImageUrlHelper.BuildImageUrl(SiteId, File.CanonicalFileId, File.Id, File.Filename),
					ImageUrlHelper.BuildSrcSet(SiteId, File.CanonicalFileId, File.Id, File.Filename, File.ImageWidthPixels),
					File.ImageWidthPixels,
					File.ImageHeightPixels);
			}
		}

		return Images;
	}
}
