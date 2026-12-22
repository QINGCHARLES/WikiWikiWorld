using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.SignIn;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>The SSO site's only page, for anyone who looks its address up: what it is, and the sites an account works on.</summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Settings">The central login settings.</param>
/// <param name="SiteConfiguration">The wikis to list.</param>
public sealed class HomeModel(
	SiteResolverService SiteResolverService,
	IOptions<CentralSignInOptions> Settings,
	IOptions<SiteConfiguration> SiteConfiguration) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets the sites the account works on, by name and address.</summary>
	public IReadOnlyList<(string Name, string Url)> Sites { get; private set; } = [];

	/// <summary>Shows the page, or sends a wiki visitor to that wiki's own home page.</summary>
	/// <returns>The page or a redirect.</returns>
	public IActionResult OnGet()
	{
		if (!Settings.Value.IsSignInHost(Request.Host.Host))
			return Redirect("/");

		Sites =
		[
			.. SiteConfiguration.Value.Sites.Where(s => s.Domains.Count > 0)
				.Select(s => (s.SiteName, new UriBuilder(Settings.Value.GetAuthorityUri()) { Host = s.Domains[0] }.Uri.AbsoluteUri)),
			.. Settings.Value.Clients.Where(c => !string.IsNullOrWhiteSpace(c.Secret)).Select(c => (c.DisplayName, c.BaseUrl)),
		];
		return Page();
	}
}
