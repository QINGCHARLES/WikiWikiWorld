using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Decides, before an account page shows, whether the visitor needs it. A wiki first asks the SSO site whether it knows
/// a visitor who opens the login or registration form, and shows its own form only if not. The SSO site has no account
/// forms, so old links to them lead to <see cref="CentralSignInOptions.FormsHost"/>.
/// </summary>
/// <param name="SignIn">The central login settings.</param>
/// <param name="Sites">The wikis and their language editions.</param>
/// <param name="Handoff">Builds the addresses on the SSO site.</param>
/// <param name="AccountEmailService">Tells whether this wiki can send the emails its forms depend on.</param>
/// <remarks>While the central login is off, the pages show as usual. Posted forms are always handled where they were shown.</remarks>
public sealed class AccountPageFilter(
	IOptions<CentralSignInOptions> SignIn,
	IOptions<SiteConfiguration> Sites,
	SessionHandoff Handoff,
	AccountEmailService AccountEmailService) : IResourceFilter
{
	/// <summary>Replaces the page with a redirect when the visitor should not see it.</summary>
	/// <param name="Context">The page request, before its form is read.</param>
	public void OnResourceExecuting(ResourceExecutingContext Context)
	{
		if (!SignIn.Value.IsEnabled)
			return;

		HttpRequest Request = Context.HttpContext.Request;
		string? Page = Context.ActionDescriptor.RouteValues["page"];
		if (SignIn.Value.IsSignInHost(Request.Host.Host))
		{
			if (Page != "/Account/Home")
				Context.Result = RedirectToHost(Request, SignIn.Value.FormsHost!);
			return;
		}

		// An address that only offers a choice of languages has no account pages; one of its editions does.
		if (FindEdition(Request.Host.Host) is string Edition)
		{
			Context.Result = RedirectToHost(Request, Edition);
			return;
		}

		Context.Result = Page switch
		{
			"/Account/Login" or "/Account/Register" when HttpMethods.IsGet(Request.Method) => FindForm(Context.HttpContext, Page == "/Account/Register"),
			// Reached after an unverified login here. The other wiki does not know this browser, so the visitor logs in on its
			// form, which offers a new email, and comes back once verified.
			"/Account/VerifyEmail" when HttpMethods.IsGet(Request.Method) && !AccountEmailService.CanSend && !IsFormsHost(Request)
				=> BeginSignIn(Request.Query[SignInDefaults.ReturnUrlParameter], Prompt: null),
			"/Account/VerifyEmail" or "/Account/ConfirmEmail" or "/Account/ResendVerification" or "/Account/ForgotPassword" or "/Account/ResetPassword"
				when !AccountEmailService.CanSend && !IsFormsHost(Request) => RedirectToHost(Request, SignIn.Value.FormsHost!),
			_ => null,
		};
	}

	/// <summary>Does nothing after the page has run.</summary>
	/// <param name="Context">The completed request.</param>
	public void OnResourceExecuted(ResourceExecutedContext Context)
	{
	}

	/// <summary>Chooses the next step for a visitor who opened a login or registration form.</summary>
	/// <param name="Context">The request, on a wiki.</param>
	/// <param name="IsRegistration">Whether they opened the registration form.</param>
	/// <returns>Where to send them, or <see langword="null"/> to show the form.</returns>
	private IActionResult? FindForm(HttpContext Context, bool IsRegistration)
	{
		HttpRequest Request = Context.Request;
		string? ReturnUrl = Request.Query[SignInDefaults.ReturnUrlParameter];

		// Logged in here already, but the SSO site may have lost or never had the session: tell it again.
		if (Context.User.Identity?.IsAuthenticated == true)
			return new RedirectResult(Handoff.GetLoggedInUrl(Request, ReturnUrl));

		return (string?)Request.Query[SignInDefaults.CheckedParameter] switch
		{
			// The visitor cannot finish registering without an email, so another wiki's form takes over and returns here.
			SignInDefaults.CheckedNone => IsRegistration && !AccountEmailService.CanSend && !IsFormsHost(Request)
				? BeginSignIn(ReturnUrl, SignInDefaults.PromptCreate)
				: null,
			SignInDefaults.CheckedFound => BeginSignIn(ReturnUrl, SignInDefaults.PromptNone),
			_ => new RedirectResult(Handoff.GetCheckUrl(Request, ReturnUrl, IsRegistration)),
		};
	}

	/// <summary>Starts a login through the SSO site that returns to the page the visitor came from.</summary>
	/// <param name="ReturnUrl">That page; followed only when it is a path on this site.</param>
	/// <param name="Prompt">Whether to allow no page at all, or to ask for the registration form; <see langword="null"/> asks for the login form.</param>
	/// <returns>The challenge.</returns>
	private static ChallengeResult BeginSignIn(string? ReturnUrl, string? Prompt) => new(SignInDefaults.CentralScheme,
		new OpenIdConnectChallengeProperties(Prompt == SignInDefaults.PromptNone
			? new Dictionary<string, string?> { [SignInDefaults.SilentKey] = bool.TrueString }
			: [])
		{
			RedirectUri = SessionHandoff.KeepLocal(ReturnUrl),
			Prompt = Prompt,
		});

	/// <summary>Finds the first language edition behind an address that only offers a choice of languages.</summary>
	/// <param name="Host">The request host.</param>
	/// <returns>The edition's host, or <see langword="null"/> when this host is a wiki itself.</returns>
	private string? FindEdition(string Host) => Sites.Value.Sites
		.FirstOrDefault(s => s.RootDomainIsCultureSelectorOnly && s.Domains.Count > 1 && s.Domains[0].Equals(Host, StringComparison.OrdinalIgnoreCase))?.Domains[1];

	/// <summary>Determines whether this is the wiki that lends its forms to the others.</summary>
	/// <param name="Request">The current request.</param>
	/// <returns>Whether it is.</returns>
	private bool IsFormsHost(HttpRequest Request) => string.Equals(Request.Host.Host, SignIn.Value.FormsHost, StringComparison.OrdinalIgnoreCase);

	/// <summary>Sends the visitor to the same page on another host.</summary>
	/// <param name="Request">The current request. Its return address is dropped, because it is a path on this host.</param>
	/// <param name="Host">The host that shows the page.</param>
	/// <returns>The redirect. Browsers carry the part after <c>#</c> along, so emailed links keep working.</returns>
	private RedirectResult RedirectToHost(HttpRequest Request, string Host)
	{
		IEnumerable<KeyValuePair<string, string?>> Query = Request.Query
			.Where(p => !p.Key.Equals(SignInDefaults.ReturnUrlParameter, StringComparison.OrdinalIgnoreCase))
			.SelectMany(p => p.Value, (p, v) => new KeyValuePair<string, string?>(p.Key, v));
		return new RedirectResult(SignIn.Value.GetOrigin(Host) + Request.Path + QueryString.Create(Query));
	}
}
