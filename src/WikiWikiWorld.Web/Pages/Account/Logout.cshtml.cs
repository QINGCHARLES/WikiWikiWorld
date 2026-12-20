using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.SignIn;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// Signs the current browser out. Only an antiforgery-protected POST signs out, so another site cannot log a visitor
/// out with a link or image; a GET (an old bookmark, or the address typed in) shows a confirmation button instead.
/// </summary>
/// <param name="SignInManager">Clears the Identity application cookie.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Settings">The central login settings.</param>
public sealed class LogoutModel(SignInManager<User> SignInManager, SiteResolverService SiteResolverService, IOptions<CentralSignInOptions> Settings)
	: BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Shows the confirmation page to a signed-in visitor, or sends anyone already signed out to the home page.
	/// </summary>
	/// <returns>The confirmation page, or a redirect to the home page.</returns>
	public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? Page() : Redirect("/");

	/// <summary>
	/// Removes this browser's sign-in cookie, ends the central login when a wiki uses one, and returns to the home page.
	/// API bearer tokens and sessions already open on other sites are unaffected.
	/// </summary>
	/// <returns>A redirect to the home page.</returns>
	public async Task<IActionResult> OnPostAsync()
	{
		await SignInManager.SignOutAsync();
		return Settings.Value.IsEnabled && !Settings.Value.IsSignInHost(Request.Host.Host)
			? SignOut(new AuthenticationProperties { RedirectUri = "/" }, SignInDefaults.CentralScheme)
			: Redirect("/");
	}
}
