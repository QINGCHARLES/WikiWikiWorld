using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Infrastructure;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// The login site's OpenID Connect endpoints. OpenIddict has already validated the protocol part of every request
/// (client, return address, PKCE, tokens); these actions decide who is signed in and what the client may learn.
/// </summary>
/// <param name="UserManager">Loads accounts.</param>
/// <param name="SignInManager">Ends the central session.</param>
/// <param name="PermissionService">Reads an account's current roles.</param>
/// <param name="SiteResolver">Supplies the address profile pictures are served from.</param>
/// <param name="Settings">The central login settings.</param>
/// <param name="Environment">Keeps development accounts out of other environments.</param>
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class ConnectController(
	UserManager<User> UserManager,
	SignInManager<User> SignInManager,
	PermissionService PermissionService,
	SiteResolverService SiteResolver,
	IOptions<CentralSignInOptions> Settings,
	IWebHostEnvironment Environment) : Controller
{
	/// <summary>Sends a signed-in visitor straight back to the client, and anyone else to the login or registration form first.</summary>
	/// <returns>A redirect to the client or to an account page.</returns>
	[HttpGet(SignInDefaults.AuthorizePath)]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	public async Task<IActionResult> AuthorizeAsync()
	{
		OpenIddictRequest Message = ReadMessage();
		SignInLanguage.Remember(HttpContext, Message.UiLocales);

		AuthenticateResult Session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
		User? Account = Session.Succeeded ? await UserManager.GetUserAsync(Session.Principal) : null;
		if (Account is null || Message.HasPromptValue(PromptValues.Login))
		{
			if (Message.HasPromptValue(PromptValues.None))
				return Refuse(Errors.LoginRequired, "The visitor is not signed in.");

			// Without the prompt, or the form would be shown again after it had been completed.
			IEnumerable<KeyValuePair<string, string?>> Query = Request.Query
				.Where(p => p.Key != Parameters.Prompt)
				.SelectMany(p => p.Value, (p, v) => new KeyValuePair<string, string?>(p.Key, v));
			string ReturnUrl = Request.Path + QueryString.Create(Query);
			return RedirectToPage(Message.HasPromptValue(PromptValues.Create) ? "/Account/Register" : "/Account/Login", new { returnurl = ReturnUrl });
		}

		ClaimsIdentity Identity = new(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, Claims.Name, Claims.Role);
		Identity.SetScopes(Message.GetScopes());
		foreach ((string Type, string Value) in await DescribeAccountAsync(Account, Message.GetScopes()))
			Identity.SetClaim(Type, Value);
		Identity.SetClaim(SignInDefaults.PersistentClaim, Session.Properties?.IsPersistent == true ? "true" : "false");
		Identity.SetClaim(SignInDefaults.SecurityStampClaim, await UserManager.GetSecurityStampAsync(Account));
		// The stamp goes only into the access token, which clients hold as an opaque reference.
		Identity.SetDestinations(c => c.Type == SignInDefaults.SecurityStampClaim ? [Destinations.AccessToken] : [Destinations.IdentityToken]);
		return SignIn(new ClaimsPrincipal(Identity), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
	}

	/// <summary>Exchanges a login code for tokens, unless the account lost its access since the code was issued.</summary>
	/// <returns>The tokens, or an error.</returns>
	[HttpPost(SignInDefaults.TokenPath)]
	[IgnoreAntiforgeryToken]
	public async Task<IActionResult> ExchangeAsync()
	{
		if (!ReadMessage().IsAuthorizationCodeGrantType())
			return Refuse(Errors.UnsupportedGrantType, "Only authorization codes are accepted.");

		AuthenticateResult Code = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
		return await FindCurrentAccountAsync(Code.Principal) is null
			? Refuse(Errors.InvalidGrant, "The account can no longer sign in.")
			: SignIn(Code.Principal!, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
	}

	/// <summary>
	/// Reports an account's current name, picture and catalogue access, read from the database on every call. Clients use
	/// it during a session to notice a removed role, a disabled account or a changed password.
	/// </summary>
	/// <returns>The claims the token's scopes allow, or an error when the account can no longer sign in.</returns>
	[HttpGet(SignInDefaults.UserInfoPath)]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	public async Task<IActionResult> UserInfoAsync()
	{
		AuthenticateResult Token = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
		User? Account = await FindCurrentAccountAsync(Token.Principal);
		return Account is null
			? Challenge(DescribeError(Errors.InvalidToken, "The account can no longer sign in."), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)
			: Ok(await DescribeAccountAsync(Account, Token.Principal!.GetScopes()));
	}

	/// <summary>
	/// Ends the central session and returns to the client. A request without proof that it comes from the visitor's own
	/// client gets the logout page instead, so another website cannot log people out with a link.
	/// </summary>
	/// <returns>A redirect to the client or to the logout page.</returns>
	[HttpGet(SignInDefaults.EndSessionPath)]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	public async Task<IActionResult> EndSessionAsync()
	{
		AuthenticateResult Session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
		if (Session.Succeeded)
		{
			AuthenticateResult Hint = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
			if (Hint.Principal?.GetClaim(Claims.Subject) is not string Subject || Subject != UserManager.GetUserId(Session.Principal))
				return RedirectToPage("/Account/Logout");
			await SignInManager.SignOutAsync();
		}

		return SignOut(new AuthenticationProperties { RedirectUri = "/" }, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
	}

	/// <summary>Reads the validated OpenID Connect request.</summary>
	/// <returns>The request.</returns>
	/// <exception cref="InvalidOperationException">OpenIddict did not handle this request.</exception>
	private OpenIddictRequest ReadMessage() =>
		HttpContext.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("This is not an OpenID Connect request.");

	/// <summary>Loads the account a code or token was issued to, if it may still be used.</summary>
	/// <param name="Principal">The principal from the code or token.</param>
	/// <returns>The account, or <see langword="null"/> when it is gone, disabled or has a new security stamp.</returns>
	private async Task<User?> FindCurrentAccountAsync(ClaimsPrincipal? Principal)
	{
		if (Principal?.GetClaim(Claims.Subject) is not string Subject || await UserManager.FindByIdAsync(Subject) is not User Account)
			return null;

		return !Account.IsDisabled && Account.DateDeleted is null
			&& !DevelopmentAccountPolicy.IsBlocked(Environment.EnvironmentName, Account.UserName, Account.Email)
			&& string.Equals(Principal.GetClaim(SignInDefaults.SecurityStampClaim), await UserManager.GetSecurityStampAsync(Account), StringComparison.Ordinal)
			? Account
			: null;
	}

	/// <summary>Lists what a client may learn about an account. Email addresses are never included.</summary>
	/// <param name="Account">The account.</param>
	/// <param name="GrantedScopes">The scopes granted to the client.</param>
	/// <returns>Claim names and values.</returns>
	private async Task<Dictionary<string, string>> DescribeAccountAsync(User Account, IReadOnlyCollection<string> GrantedScopes)
	{
		Dictionary<string, string> Result = new() { [Claims.Subject] = Account.Id.ToString() };
		if (GrantedScopes.Contains(Scopes.Profile))
		{
			Result[Claims.Name] = Account.UserName ?? string.Empty;
			// Every site holds a copy of the picture; Magazedia's is used.
			if (Account.ProfilePicGuid is Guid Picture && SiteResolver.GetSite(MagazediaIdentity.SiteId) is SiteInfo PictureSite)
			{
				UriBuilder Address = new(Settings.Value.GetAuthorityUri())
				{
					Host = PictureSite.Domains[0],
					Path = $"/sitefiles/{PictureSite.SiteId.ToString(CultureInfo.InvariantCulture)}/profilepics/{Picture}.png",
				};
				Result[Claims.Picture] = Address.Uri.AbsoluteUri;
			}
		}

		if (GrantedScopes.Contains(SignInDefaults.CatalogueScope))
		{
			IReadOnlySet<string> Roles = await PermissionService.GetRolesAsync(Account.Id, HttpContext.RequestAborted);
			if (AppRoles.Grants(Roles, Permission.EditCatalogue))
				Result[SignInDefaults.CatalogueAccessClaim] = SignInDefaults.CatalogueEdit;
			else if (AppRoles.Grants(Roles, Permission.ViewCatalogue))
				Result[SignInDefaults.CatalogueAccessClaim] = SignInDefaults.CatalogueView;
		}

		return Result;
	}

	/// <summary>Answers with an OpenID Connect error.</summary>
	/// <param name="Error">The error code.</param>
	/// <param name="Description">What went wrong.</param>
	/// <returns>The error response.</returns>
	private ForbidResult Refuse(string Error, string Description) =>
		Forbid(DescribeError(Error, Description), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

	/// <summary>Packs an OpenID Connect error for OpenIddict.</summary>
	/// <param name="Error">The error code.</param>
	/// <param name="Description">What went wrong.</param>
	/// <returns>The properties OpenIddict reads the error from.</returns>
	private static AuthenticationProperties DescribeError(string Error, string Description) => new(new Dictionary<string, string?>
	{
		[OpenIddictServerAspNetCoreConstants.Properties.Error] = Error,
		[OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = Description,
	});
}
