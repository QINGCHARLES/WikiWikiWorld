using Microsoft.AspNetCore.Identity;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// Signs the current browser out. Only an antiforgery-protected POST signs out, so another site cannot log a visitor
/// out with a link or image; a GET (an old bookmark, or the address typed in) shows a confirmation button instead.
/// </summary>
/// <param name="SignInManager">Clears the Identity application cookie.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class LogoutModel(SignInManager<User> SignInManager, SiteResolverService SiteResolverService)
	: BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Shows the confirmation page to a signed-in visitor, or sends anyone already signed out to the home page.
	/// </summary>
	/// <returns>The confirmation page, or a redirect to the home page.</returns>
	public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? Page() : Redirect("/");

	/// <summary>
	/// Removes this browser's sign-in cookie and returns to the home page. API bearer tokens are unaffected.
	/// </summary>
	/// <returns>A redirect to the home page.</returns>
	public async Task<IActionResult> OnPostAsync()
	{
		await SignInManager.SignOutAsync();
		return Redirect("/");
	}
}
