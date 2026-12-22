using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// The redirects that share one session between the wikis and the SSO site. Visitors use each wiki's own forms and
/// never stop on the SSO site; none of these addresses shows a page.
/// </summary>
/// <param name="SignInManager">Starts and ends the SSO site's session.</param>
/// <param name="UserManager">Reads account IDs and security stamps.</param>
/// <param name="Handoff">Issues and reads the codes.</param>
/// <param name="Settings">The central login settings.</param>
/// <param name="Logger">Counts whether visitors were recognised.</param>
/// <remarks>
/// <para>After a login on a wiki: <see cref="Start"/> (SSO) gives the browser a random value in a cookie,
/// <see cref="GrantAsync"/> (wiki) proves the session with a code tied to that value, and <see cref="FinishAsync"/> (SSO)
/// starts the shared session. Without the random value, a link carrying a stranger's code could log someone in to
/// that stranger's account.</para>
/// <para>Every failure still sends the visitor on to the page they wanted. They stay logged in where they
/// logged in; only being recognised elsewhere is lost. <see cref="SignInHostMiddleware"/> decides which host answers which address.</para>
/// </remarks>
[ApiExplorerSettings(IgnoreApi = true)]
public sealed partial class SessionController(
	SignInManager<User> SignInManager,
	UserManager<User> UserManager,
	SessionHandoff Handoff,
	IOptions<CentralSignInOptions> Settings,
	ILogger<SessionController> Logger) : Controller
{
	/// <summary>How long the browser may take to come back with a code.</summary>
	private static readonly TimeSpan AttemptLifetime = TimeSpan.FromMinutes(5);

	/// <summary>Keeps the codes in these addresses out of caches and out of the next page's referrer.</summary>
	/// <param name="context">The request about to be handled.</param>
	public override void OnActionExecuting(ActionExecutingContext context)
	{
		Response.Headers.CacheControl = "no-store";
		Response.Headers["Referrer-Policy"] = "no-referrer";
	}

	/// <summary>On the SSO site: tells a wiki whether this browser has a session here, so it can log in without a form.</summary>
	/// <param name="Site">The wiki's host.</param>
	/// <param name="ReturnUrl">The page wanted after logging in.</param>
	/// <param name="Registration">Set when the registration form was opened rather than the login form.</param>
	/// <returns>A redirect back to the form's address, marked with the answer.</returns>
	[HttpGet(SignInDefaults.SessionCheckPath)]
	public async Task<IActionResult> CheckAsync(
		[FromQuery(Name = SignInDefaults.SiteParameter)] string? Site,
		[FromQuery(Name = SignInDefaults.ReturnUrlParameter)] string? ReturnUrl,
		[FromQuery(Name = SignInDefaults.RegistrationParameter)] string? Registration)
	{
		if (!Handoff.IsWiki(Site))
			return Redirect("/");

		bool IsKnown = (await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Succeeded;
		LogChecked(Logger, Site!, IsKnown);
		string Page = !IsKnown && Registration is not null ? "/Account/Register" : "/Account/Login";
		QueryString Query = QueryString.Create(
		[
			new KeyValuePair<string, string?>(SignInDefaults.ReturnUrlParameter, SessionHandoff.KeepLocal(ReturnUrl)),
			new KeyValuePair<string, string?>(SignInDefaults.CheckedParameter, IsKnown ? SignInDefaults.CheckedFound : SignInDefaults.CheckedNone),
		]);
		return Redirect(Settings.Value.GetOrigin(Site!) + Page + Query);
	}

	/// <summary>On the SSO site, first step: gives this browser a random value and asks the wiki to vouch for its session.</summary>
	/// <param name="Site">The wiki the visitor logged in on.</param>
	/// <param name="ReturnUrl">The page wanted afterwards.</param>
	/// <returns>A redirect to the wiki.</returns>
	[HttpGet(SignInDefaults.SessionStartPath)]
	public IActionResult Start(
		[FromQuery(Name = SignInDefaults.SiteParameter)] string? Site,
		[FromQuery(Name = SignInDefaults.ReturnUrlParameter)] string? ReturnUrl)
	{
		if (!Handoff.IsWiki(Site))
			return Redirect("/");

		string Attempt = SessionHandoff.CreateAttempt();
		Response.Cookies.Append(GetCookieName(Attempt), Attempt, BuildCookieOptions(AttemptLifetime));
		return Redirect(Settings.Value.GetOrigin(Site!) + SignInDefaults.GrantPath + SessionHandoff.BuildQuery(Site!, ReturnUrl,
			new KeyValuePair<string, string?>(SignInDefaults.AttemptParameter, Attempt)));
	}

	/// <summary>On the wiki, second step: proves this browser's session with a code that works only in this browser.</summary>
	/// <param name="ReturnUrl">The page wanted afterwards.</param>
	/// <param name="Attempt">The value the SSO site chose.</param>
	/// <returns>A redirect to the SSO site, or to the page when nobody is logged in here.</returns>
	[HttpGet(SignInDefaults.GrantPath)]
	public async Task<IActionResult> GrantAsync(
		[FromQuery(Name = SignInDefaults.ReturnUrlParameter)] string? ReturnUrl,
		[FromQuery(Name = SignInDefaults.AttemptParameter)] string? Attempt)
	{
		if (!Settings.Value.IsEnabled)
			return NotFound();

		AuthenticateResult Session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
		User? Account = Session.Succeeded ? await UserManager.GetUserAsync(Session.Principal) : null;
		if (Account is null || string.IsNullOrEmpty(Attempt))
			return Redirect(SessionHandoff.KeepLocal(ReturnUrl));

		string Code = Handoff.IssueCode(new SessionGrant(Attempt, Account.Id,
			await UserManager.GetSecurityStampAsync(Account), Session.Properties?.IsPersistent == true));
		return Redirect(Settings.Value.GetOrigin(Settings.Value.GetAuthorityUri().Host) + SignInDefaults.SessionFinishPath
			+ SessionHandoff.BuildQuery(Request.Host.Host, ReturnUrl,
				new KeyValuePair<string, string?>(SignInDefaults.AttemptParameter, Attempt),
				new KeyValuePair<string, string?>(SignInDefaults.CodeParameter, Code)));
	}

	/// <summary>On the SSO site, last step: starts the shared session if the code belongs to this browser.</summary>
	/// <param name="Site">The wiki to return to.</param>
	/// <param name="ReturnUrl">The page wanted afterwards.</param>
	/// <param name="Attempt">The value chosen in the first step, which names the cookie to compare with.</param>
	/// <param name="Code">The wiki's code.</param>
	/// <returns>A redirect to the page, whether or not the session was started.</returns>
	[HttpGet(SignInDefaults.SessionFinishPath)]
	public async Task<IActionResult> FinishAsync(
		[FromQuery(Name = SignInDefaults.SiteParameter)] string? Site,
		[FromQuery(Name = SignInDefaults.ReturnUrlParameter)] string? ReturnUrl,
		[FromQuery(Name = SignInDefaults.AttemptParameter)] string? Attempt,
		[FromQuery(Name = SignInDefaults.CodeParameter)] string? Code)
	{
		// Without the cookie the code is useless, so deleting it makes each code work once.
		string CookieName = GetCookieName(Attempt);
		string? Expected = Request.Cookies[CookieName];
		if (Expected is not null)
			Response.Cookies.Delete(CookieName, BuildCookieOptions(Lifetime: null));

		if (await Handoff.RedeemCodeAsync(Code, Expected) is (SessionGrant Grant, User Account))
			await SignInManager.SignInAsync(Account, Grant.IsPersistent);
		else
			LogNotShared(Logger, Expected is not null);
		return Redirect(Handoff.BuildSiteUrl(Site, ReturnUrl));
	}

	/// <summary>On the SSO site: ends the shared session of the account that has just logged out of a wiki.</summary>
	/// <param name="Site">The wiki to return to.</param>
	/// <param name="Code">The wiki's proof; without it, another website could log people out with a link.</param>
	/// <returns>A redirect to the wiki's home page.</returns>
	[HttpGet(SignInDefaults.SessionEndPath)]
	public async Task<IActionResult> EndAsync(
		[FromQuery(Name = SignInDefaults.SiteParameter)] string? Site,
		[FromQuery(Name = SignInDefaults.CodeParameter)] string? Code)
	{
		AuthenticateResult Session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
		if (Session.Succeeded && Handoff.ReadLogoutCode(Code) is string AccountId && AccountId == UserManager.GetUserId(Session.Principal))
			await SignInManager.SignOutAsync();
		return Redirect(Handoff.BuildSiteUrl(Site, ReturnUrl: null));
	}

	/// <summary>
	/// On the wiki whose forms outside clients use: returns to a login that was waiting for this one. A marker lets the
	/// SSO site stop instead of asking again when its cookies are blocked.
	/// </summary>
	/// <param name="ClientRequest">The waiting login's path and query on the SSO site, which validates it afresh.</param>
	/// <returns>A redirect to the waiting login, or to the home page when it is something else.</returns>
	[HttpGet(SignInDefaults.ResumePath)]
	public IActionResult Resume([FromQuery(Name = SignInDefaults.RequestParameter)] string? ClientRequest)
	{
		if (!Settings.Value.IsEnabled)
			return NotFound();

		return ClientRequest?.StartsWith($"{SignInDefaults.AuthorizePath}?", StringComparison.Ordinal) == true
			? Redirect($"{Settings.Value.GetOrigin(Settings.Value.GetAuthorityUri().Host)}{ClientRequest}&{SignInDefaults.ResumedParameter}=1")
			: Redirect("/");
	}

	/// <summary>Names an attempt's cookie, so logins in two tabs do not overwrite each other.</summary>
	/// <param name="Attempt">The attempt's value.</param>
	/// <returns>The cookie name.</returns>
	private static string GetCookieName(string? Attempt) =>
		$"__Host-signin-{(Attempt is { Length: 64 } && Attempt.All(char.IsAsciiHexDigitLower) ? Attempt[..8] : "none")}";

	/// <summary>Describes an attempt's cookie. Lax is enough: every step is a top-level redirect.</summary>
	/// <param name="Lifetime">How long it lasts, or <see langword="null"/> when deleting it.</param>
	/// <returns>The options.</returns>
	private static CookieOptions BuildCookieOptions(TimeSpan? Lifetime) => new()
	{
		HttpOnly = true,
		Secure = true,
		SameSite = SameSiteMode.Lax,
		IsEssential = true,
		Path = "/",
		MaxAge = Lifetime,
	};

	/// <summary>Counts whether the SSO site recognised a visitor. A falling share can mean browsers are deleting its cookie.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Site">The wiki that asked.</param>
	/// <param name="IsKnown">Whether there was a session.</param>
	[LoggerMessage(EventId = 7104, Level = LogLevel.Information, Message = "SSO session check for {Site}: recognised {IsKnown}")]
	private static partial void LogChecked(ILogger Logger, string Site, bool IsKnown);

	/// <summary>Reports a login that stayed on its own wiki.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="HadCookie">Whether the browser kept the first step's cookie.</param>
	[LoggerMessage(EventId = 7105, Level = LogLevel.Information, Message = "A login was not shared with the SSO site; the browser returned its cookie: {HadCookie}")]
	private static partial void LogNotShared(ILogger Logger, bool HadCookie);
}
