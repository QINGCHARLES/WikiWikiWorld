namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Categories that track work for editors rather than a topic for readers. They stay open to everyone but are kept out
/// of search engines: marked <c>noindex</c>, left out of XML sitemaps and never announced through IndexNow.
/// </summary>
public static class MaintenanceCategories
{
	/// <summary>
	/// The URL slugs of the maintenance categories, stored with their "category:" prefix. An array, so that queries can test against it in SQL.
	/// </summary>
	public static readonly string[] Slugs = ["category:publications-without-a-header-image"];

	/// <summary>
	/// Tests whether a page is a maintenance category.
	/// </summary>
	/// <param name="Type">The page's type.</param>
	/// <param name="UrlSlug">The page's URL slug.</param>
	/// <returns><see langword="true"/> for a category listed in <see cref="Slugs"/>.</returns>
	public static bool Contains(ArticleType Type, string UrlSlug) =>
		Type == ArticleType.Category && Slugs.Contains(UrlSlug, StringComparer.OrdinalIgnoreCase);
}
