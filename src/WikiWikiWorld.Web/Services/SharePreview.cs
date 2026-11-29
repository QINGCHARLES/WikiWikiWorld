using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>The public metadata shared by Open Graph and X Cards.</summary>
/// <param name="CanonicalUrl">The absolute URL without tracking or view parameters.</param>
/// <param name="Title">The plain title for the shared page.</param>
/// <param name="Description">A plain-text description of the page.</param>
/// <param name="SiteName">The public name of the wiki serving the page.</param>
/// <param name="Image">The JPEG selected for the preview.</param>
/// <param name="Type">The Open Graph object type, normally article or website.</param>
public sealed record SharePreview(string CanonicalUrl, string Title, string Description, string SiteName,
	PublicationShareImage Image, string Type)
{
	/// <summary>Creates a site-branded preview for a homepage or its public language selector.</summary>
	/// <param name="Site">The resolved wiki configuration.</param>
	/// <param name="Request">The canonical request, including the actual edition host.</param>
	/// <returns>The preview for the site's landing page on this host.</returns>
	internal static SharePreview ForHome(SiteInfo Site, HttpRequest Request)
	{
		Uri Canonical = new UriBuilder(Request.Scheme, Request.Host.Host, Request.Host.Port ?? -1, "/").Uri;
		return new SharePreview(Canonical.AbsoluteUri, Site.SiteName, SiteDescription(Site), Site.SiteName,
			SiteImage(Canonical, Site), "website");
	}

	/// <summary>Provides a localized site summary for landing pages and articles with sparse content.</summary>
	/// <param name="Site">The resolved wiki configuration.</param>
	/// <returns>A nonempty description of the wiki.</returns>
	internal static string SiteDescription(SiteInfo Site) => Site.SiteId switch
	{
		1 => SharedResource.Text("Magazedia is the world's largest encyclopedia of magazines, fanzines, journals, mooks and newsletters"),
		4 => SharedResource.Text("The film encyclopedia"),
		_ => $"Explore {Site.SiteName}, a community-edited wiki."
	};

	/// <summary>Returns the shipped, size-bounded image for the current site's brand.</summary>
	/// <param name="Canonical">The public page URL used to expand the asset path.</param>
	/// <param name="Site">The resolved wiki configuration.</param>
	/// <returns>The site's 1200 by 630 JPEG card.</returns>
	internal static PublicationShareImage SiteImage(Uri Canonical, SiteInfo Site)
	{
		string Asset = Site.SiteId switch
		{
			1 => "magazedia-share-v1.jpg",
			2 => "fanfare-share-v1.jpg",
			3 => "crtr-share-v1.jpg",
			4 => "cinepedia-share-v1.jpg",
			_ => "wiki-share-v1.jpg"
		};
		return new PublicationShareImage(new Uri(Canonical, $"/images/{Asset}").AbsoluteUri, Site.SiteName, 1200, 630);
	}
}
