namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>Shown on a wiki when a login through the central login site could not be completed, usually because cookies are blocked.</summary>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class SignInFailedModel(SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Shows the page.</summary>
	public void OnGet() => AllowSearchEngineIndexingOfPage = false;
}
