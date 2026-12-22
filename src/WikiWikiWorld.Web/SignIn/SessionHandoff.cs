using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>What a wiki tells the SSO site about its visitor's session.</summary>
/// <param name="Attempt">The random value the SSO site gave this browser, so the code is useless in any other.</param>
/// <param name="AccountId">The account logged in on the wiki.</param>
/// <param name="SecurityStamp">The account's security stamp, so a password change voids the code.</param>
/// <param name="IsPersistent">Whether the visitor chose "Remember me".</param>
public sealed record class SessionGrant(string Attempt, Guid AccountId, string SecurityStamp, bool IsPersistent);

/// <summary>
/// Carries a session from a wiki, whose own form the visitor used, to the SSO site, so the other sites can recognise
/// them. Browsers do not let one domain set another's cookies, so the visitor's browser is redirected through both;
/// see <see cref="SessionController"/> for the steps.
/// </summary>
/// <param name="Protection">Protects the codes. The wikis and the SSO site are one application, so they share its keys.</param>
/// <param name="UserManager">Loads accounts.</param>
/// <param name="SignIn">The central login settings.</param>
/// <param name="Sites">The wikis, the only hosts visitors are sent to.</param>
/// <param name="Environment">Keeps development accounts out of other environments.</param>
public sealed class SessionHandoff(
	IDataProtectionProvider Protection,
	UserManager<User> UserManager,
	IOptions<CentralSignInOptions> SignIn,
	IOptions<SiteConfiguration> Sites,
	IWebHostEnvironment Environment)
{
	/// <summary>How long a code works: only as long as a redirect takes.</summary>
	private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(1);

	/// <summary>The longest escaped return address carried along. A longer one could exceed the request line limit on the way.</summary>
	private const int MaxReturnUrlLength = 4000;

	private readonly ITimeLimitedDataProtector GrantProtector = Protection.CreateProtector("WikiWikiWorld.SignIn.Grant").ToTimeLimitedDataProtector();

	private readonly ITimeLimitedDataProtector LogoutProtector = Protection.CreateProtector("WikiWikiWorld.SignIn.Logout").ToTimeLimitedDataProtector();

	/// <summary>
	/// Finds where to send a visitor who has just logged in: through the SSO site and on to their page, or straight to
	/// the page when the central login is off.
	/// </summary>
	/// <param name="Request">The current request, on a wiki.</param>
	/// <param name="ReturnUrl">The page they want; anything but a path on this wiki becomes its home page.</param>
	/// <returns>The address to redirect to.</returns>
	public string GetLoggedInUrl(HttpRequest Request, string? ReturnUrl) => SignIn.Value.IsEnabled
		? BuildSsoUrl(SignInDefaults.SessionStartPath, Request.Host.Host, ReturnUrl)
		: KeepLocal(ReturnUrl);

	/// <summary>Finds where to send a visitor who opened a login or registration form, to learn whether the SSO site knows them.</summary>
	/// <param name="Request">The current request, on a wiki.</param>
	/// <param name="ReturnUrl">The page they want afterwards.</param>
	/// <param name="IsRegistration">Whether they opened the registration form.</param>
	/// <returns>The address to redirect to.</returns>
	public string GetCheckUrl(HttpRequest Request, string? ReturnUrl, bool IsRegistration) =>
		BuildSsoUrl(SignInDefaults.SessionCheckPath, Request.Host.Host, ReturnUrl,
			new KeyValuePair<string, string?>(SignInDefaults.RegistrationParameter, IsRegistration ? "1" : null));

	/// <summary>Finds where to send a visitor who has just logged out of a wiki, to end the shared session too.</summary>
	/// <param name="Request">The current request, on a wiki.</param>
	/// <param name="AccountId">The account that was logged in there.</param>
	/// <returns>The address to redirect to.</returns>
	public string GetLoggedOutUrl(HttpRequest Request, string? AccountId) => SignIn.Value.IsEnabled && AccountId is not null
		? BuildSsoUrl(SignInDefaults.SessionEndPath, Request.Host.Host, ReturnUrl: null,
			new KeyValuePair<string, string?>(SignInDefaults.CodeParameter, LogoutProtector.Protect(AccountId, CodeLifetime)))
		: "/";

	/// <summary>Builds the address of a page on a wiki.</summary>
	/// <param name="Site">The wiki's host, as received in a request.</param>
	/// <param name="ReturnUrl">The path and query on that wiki; anything else becomes its home page.</param>
	/// <returns>The absolute address, or the SSO site's home page when the host is not one of the wikis.</returns>
	public string BuildSiteUrl(string? Site, string? ReturnUrl) => IsWiki(Site)
		? SignIn.Value.GetOrigin(Site!) + KeepLocal(ReturnUrl)
		: "/";

	/// <summary>Determines whether a host is one of the wikis.</summary>
	/// <param name="Site">The host, without port.</param>
	/// <returns>Whether visitors may be sent there.</returns>
	public bool IsWiki(string? Site) =>
		Site is not null && Sites.Value.Sites.Any(s => s.Domains.Contains(Site, StringComparer.OrdinalIgnoreCase));

	/// <summary>Creates the random value that ties one round trip to one browser.</summary>
	/// <returns>The value.</returns>
	public static string CreateAttempt() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

	/// <summary>Issues the code that proves a session.</summary>
	/// <param name="Grant">The session.</param>
	/// <returns>The protected code.</returns>
	public string IssueCode(SessionGrant Grant) => GrantProtector.Protect(JsonSerializer.Serialize(Grant), CodeLifetime);

	/// <summary>Reads a code and loads its account, if this browser started the round trip and the account may still log in.</summary>
	/// <param name="Code">The code from the address.</param>
	/// <param name="Attempt">The value from this browser's cookie.</param>
	/// <returns>The session and its account, or <see langword="null"/>.</returns>
	public async Task<(SessionGrant Grant, User Account)?> RedeemCodeAsync(string? Code, string? Attempt)
	{
		if (Attempt is null || Unprotect(GrantProtector, Code) is not string Payload
			|| JsonSerializer.Deserialize<SessionGrant>(Payload) is not SessionGrant Grant
			|| !string.Equals(Grant.Attempt, Attempt, StringComparison.Ordinal))
		{
			return null;
		}

		User? Account = await FindActiveAccountAsync(Grant.AccountId.ToString(), Grant.SecurityStamp);
		return Account is null ? null : (Grant, Account);
	}

	/// <summary>Reads which account a logout request is for.</summary>
	/// <param name="Code">The code from the address.</param>
	/// <returns>The account's ID, or <see langword="null"/> when the code is missing, forged or expired.</returns>
	public string? ReadLogoutCode(string? Code) => Unprotect(LogoutProtector, Code);

	/// <summary>Loads an account that a code or token was issued to, if it may still be used.</summary>
	/// <param name="AccountId">The account's ID.</param>
	/// <param name="SecurityStamp">The security stamp when the code or token was issued.</param>
	/// <returns>The account, or <see langword="null"/> when it is gone, disabled, unverified or has a new security stamp.</returns>
	public async Task<User?> FindActiveAccountAsync(string AccountId, string? SecurityStamp) =>
		await UserManager.FindByIdAsync(AccountId) is User { IsDisabled: false, DateDeleted: null, EmailConfirmed: true } Account
			&& !DevelopmentAccountPolicy.IsBlocked(Environment.EnvironmentName, Account.UserName, Account.Email)
			&& string.Equals(SecurityStamp, await UserManager.GetSecurityStampAsync(Account), StringComparison.Ordinal)
			? Account
			: null;

	/// <summary>Builds the address of an SSO endpoint that will send the visitor back.</summary>
	/// <param name="Path">The endpoint.</param>
	/// <param name="Site">The wiki to return to.</param>
	/// <param name="ReturnUrl">The page on it.</param>
	/// <param name="Extra">Further query values.</param>
	/// <returns>The absolute address.</returns>
	private string BuildSsoUrl(string Path, string Site, string? ReturnUrl, params KeyValuePair<string, string?>[] Extra) =>
		SignIn.Value.GetOrigin(SignIn.Value.GetAuthorityUri().Host) + Path + BuildQuery(Site, ReturnUrl, Extra);

	/// <summary>Builds the query every step of a round trip carries: the wiki, the page on it and the step's own values.</summary>
	/// <param name="Site">The wiki to return to.</param>
	/// <param name="ReturnUrl">The page on it.</param>
	/// <param name="Extra">The step's own values; those without a value are left out.</param>
	/// <returns>The query string.</returns>
	public static QueryString BuildQuery(string Site, string? ReturnUrl, params KeyValuePair<string, string?>[] Extra) => QueryString.Create(
	[
		new KeyValuePair<string, string?>(SignInDefaults.SiteParameter, Site),
		new KeyValuePair<string, string?>(SignInDefaults.ReturnUrlParameter, KeepLocal(ReturnUrl)),
		.. Extra.Where(e => e.Value is not null),
	]);

	/// <summary>Replaces anything that is not a path of reasonable length on the same site with the home page.</summary>
	/// <param name="ReturnUrl">The requested address.</param>
	/// <returns>The address to use.</returns>
	public static string KeepLocal(string? ReturnUrl) =>
		RedirectHttpResult.IsLocalUrl(ReturnUrl) && ReturnUrl![0] == '/' && Uri.EscapeDataString(ReturnUrl).Length <= MaxReturnUrlLength ? ReturnUrl : "/";

	/// <summary>Reads a protected value.</summary>
	/// <param name="Protector">The protector that issued it.</param>
	/// <param name="Value">The value.</param>
	/// <returns>The content, or <see langword="null"/> when it is missing, forged or expired.</returns>
	private static string? Unprotect(ITimeLimitedDataProtector Protector, string? Value)
	{
		if (string.IsNullOrEmpty(Value))
			return null;

		try
		{
			return Protector.Unprotect(Value, out _);
		}
		catch (CryptographicException)
		{
			return null;
		}
	}
}
