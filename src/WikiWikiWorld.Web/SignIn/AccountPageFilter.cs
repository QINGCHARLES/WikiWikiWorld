using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Sends visitors of a wiki's account pages to the login site. Existing links, bookmarks and the links in emails that
/// were already sent keep working because the pages stay at their old addresses.
/// </summary>
/// <param name="SignIn">The central login settings.</param>
/// <remarks>On the login site, and while the central login is off, the pages show as usual.</remarks>
public sealed class AccountPageFilter(IOptions<CentralSignInOptions> SignIn) : IResourceFilter
{
	/// <summary>Replaces the page with a redirect when it belongs to the login site.</summary>
	/// <param name="Context">The page request, before its form is read.</param>
	public void OnResourceExecuting(ResourceExecutingContext Context)
	{
		HttpRequest Request = Context.HttpContext.Request;
		if (!SignIn.Value.IsEnabled || SignIn.Value.IsSignInHost(Request.Host.Host))
			return;

		Context.Result = Context.ActionDescriptor.RouteValues["page"] switch
		{
			"/Account/Login" => BeginSignIn(Request, Prompt: null),
			"/Account/Register" => BeginSignIn(Request, Prompt: "create"),
			"/Account/VerifyEmail" or "/Account/ConfirmEmail" or "/Account/ResendVerification" or "/Account/ForgotPassword" or "/Account/ResetPassword"
				=> new RedirectResult($"{SignIn.Value.GetAuthorityUri().GetLeftPart(UriPartial.Authority)}{Request.Path}{Request.QueryString}"),
			_ => null,
		};
	}

	/// <summary>Does nothing after the page has run.</summary>
	/// <param name="Context">The completed request.</param>
	public void OnResourceExecuted(ResourceExecutedContext Context)
	{
	}

	/// <summary>Starts a login that returns to the page the visitor came from.</summary>
	/// <param name="Request">The current request, whose <c>ReturnUrl</c> is followed only when it is a path on this site.</param>
	/// <param name="Prompt">The OpenID Connect prompt, or <see langword="null"/> for a normal login.</param>
	/// <returns>The challenge.</returns>
	private static ChallengeResult BeginSignIn(HttpRequest Request, string? Prompt)
	{
		string? ReturnUrl = Request.Query["ReturnUrl"];
		OpenIdConnectChallengeProperties Properties = new() { RedirectUri = RedirectHttpResult.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/" };
		if (Prompt is not null)
			Properties.Prompt = Prompt;
		if (Request.Query.ContainsKey(SignInDefaults.RetryParameter))
			Properties.Items[SignInDefaults.RetryParameter] = bool.TrueString;
		return new ChallengeResult(SignInDefaults.CentralScheme, Properties);
	}
}
