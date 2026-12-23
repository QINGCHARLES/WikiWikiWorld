using Microsoft.AspNetCore.Mvc;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Pages;

/// <summary>
/// Page model for the terms of use.
/// </summary>
/// <param name="SiteResolverService">Resolves the current site and who operates it.</param>
public sealed class TermsModel(SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Gets the name of whoever operates the site, as registered for copyright notices.
	/// </summary>
	public string OperatorName { get; private set; } = string.Empty;

	/// <summary>
	/// Gets the address for questions, or <see langword="null"/> when the site has none configured.
	/// </summary>
	public string? ContactEmail { get; private set; }

	/// <summary>
	/// Shows the terms for a site whose operator is on record.
	/// </summary>
	/// <returns>The page, or "not found" for a site without a copyright agent, which the terms name and link to.</returns>
	public IActionResult OnGet()
	{
		SiteInfo? Site = SiteResolverService.GetSite(SiteId);
		if (Site?.CopyrightAgent is not { } Agent) return NotFound();

		OperatorName = Agent.ServiceProvider;
		ContactEmail = Site.PrivacyContactEmail;
		return Page();
	}
}
