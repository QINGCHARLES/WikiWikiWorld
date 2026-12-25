using Microsoft.AspNetCore.Mvc;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Pages;

/// <summary>
/// Page model for Magazedia's page about itself: what it is, how its articles are made and how to report a mistake.
/// </summary>
/// <param name="SiteResolverService">Resolves the current site.</param>
public sealed class AboutModel(SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Shows the page on Magazedia, the only site its text describes.
	/// </summary>
	/// <returns>The page, or "not found" on any other site.</returns>
	public IActionResult OnGet()
	{
		if (SiteId != MagazediaIdentity.SiteId || SiteResolverService.GetSite(SiteId) is not SiteInfo Site) return NotFound();

		SetShareCard(SharePreview.ForHome(Site, Request) with
		{
			CanonicalUrl = $"{Request.Scheme}://{Request.Host}/about:",
			Title = SharedResource.Format("About {0}", Site.SiteName),
			Description = SharedResource.Text("What Magazedia is, how its articles are made and checked, and how to report a mistake.")
		});
		return Page();
	}
}
