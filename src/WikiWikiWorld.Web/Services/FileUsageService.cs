using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;

namespace WikiWikiWorld.Web.Services;

/// <summary>One current article that uses a File article, with every way it does so.</summary>
/// <param name="Title">The article's title.</param>
/// <param name="Path">The article's canonical path.</param>
/// <param name="Kinds">The distinct ways the article uses the file, in <see cref="ArticleReferenceKind"/> order; never empty.</param>
public sealed record FileUsage(string Title, string Path, IReadOnlyList<ArticleReferenceKind> Kinds);

/// <summary>
/// Finds the current articles in one site and language that embed, show or link to a File article.
/// </summary>
/// <remarks>
/// <para>Reads the references stored when each article was saved (<see cref="ArticleReferenceExtractor"/>). They come
/// from the parsed article, so code examples and look-alike text are not counted.</para>
/// <para>Only direct references are listed. A cover grid tile or home-grid card that shows an issue's cover because the
/// issue's own carousel names it is a use of the issue, not of the file, and is not reported here.</para>
/// </remarks>
/// <param name="Context">The request's database context.</param>
public sealed class FileUsageService(WikiWikiWorldDbContext Context)
{
	/// <summary>Lists the articles that use a File article.</summary>
	/// <param name="SiteId">The site whose articles are searched.</param>
	/// <param name="Culture">The language edition whose articles are searched.</param>
	/// <param name="FileSlug">The File article's slug, with or without its <c>file:</c> prefix.</param>
	/// <param name="CancellationToken">Stops the search when the request is abandoned.</param>
	/// <returns>The using articles ordered by title, or an empty list when nothing uses the file.</returns>
	public async Task<IReadOnlyList<FileUsage>> FindAsync(int SiteId, string Culture, string FileSlug,
		CancellationToken CancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(Culture);
		ArgumentException.ThrowIfNullOrWhiteSpace(FileSlug);
		string Target = ArticleReferenceExtractor.NormalizeTarget(FileSlug);

		var Rows = await Context.ArticleReferences
			.Where(Reference => Reference.TargetSlug == Target
				&& Reference.Kind >= ArticleReferenceKind.HeaderImage && Reference.Kind <= ArticleReferenceKind.FileLink)
			.Join(Context.ArticleRevisions.Where(r => r.SiteId == SiteId && r.Culture == Culture && r.IsCurrent && r.DateDeleted == null),
				Reference => Reference.ArticleRevisionId, r => r.Id,
				(Reference, r) => new { r.Id, r.Title, r.UrlSlug, r.Type, Reference.Kind })
			.ToListAsync(CancellationToken);

		return [.. Rows
			// The file's own page can name its slug but is not a use of it.
			.Where(Row => Row.Type != ArticleType.File || !Row.UrlSlug.Equals(Target, StringComparison.OrdinalIgnoreCase))
			.GroupBy(Row => (Row.Id, Row.Title, Row.UrlSlug, Row.Type))
			.Select(Group => new FileUsage(Group.Key.Title, ArticleUrlHelper.BuildArticlePath(Group.Key.UrlSlug, Group.Key.Type),
				[.. Group.Select(Row => Row.Kind).Order()]))
			.OrderBy(static Usage => Usage.Title, StringComparer.CurrentCultureIgnoreCase)];
	}
}
