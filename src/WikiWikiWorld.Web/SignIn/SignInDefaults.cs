namespace WikiWikiWorld.Web.SignIn;

/// <summary>Names and paths shared by the central login, the wikis that use it and their client registrations.</summary>
public static class SignInDefaults
{
	/// <summary>The authentication scheme a wiki uses to send visitors to the central login.</summary>
	public const string CentralScheme = "CentralSignIn";

	/// <summary>The client identifier shared by every wiki host.</summary>
	public const string WikiClientId = "wikis";

	/// <summary>Where a client receives a completed login.</summary>
	public const string CallbackPath = "/signin-oidc";

	/// <summary>The endpoint that starts a login.</summary>
	public const string AuthorizePath = "/connect/authorize";

	/// <summary>The endpoint that exchanges a login code for tokens.</summary>
	public const string TokenPath = "/connect/token";

	/// <summary>The endpoint that reports an account's current name, picture and access.</summary>
	public const string UserInfoPath = "/connect/userinfo";

	/// <summary>The start of every address that shares sessions between the wikis and the SSO site.</summary>
	public const string SessionPath = "/connect/session";

	/// <summary>The SSO address that tells a wiki whether the browser has a session.</summary>
	public const string SessionCheckPath = SessionPath + "/check";

	/// <summary>The SSO address that begins sharing a wiki's new session.</summary>
	public const string SessionStartPath = SessionPath + "/start";

	/// <summary>The SSO address that starts the shared session.</summary>
	public const string SessionFinishPath = SessionPath + "/finish";

	/// <summary>The SSO address that ends the shared session.</summary>
	public const string SessionEndPath = SessionPath + "/end";

	/// <summary>The wiki address that proves its session to the SSO site.</summary>
	public const string GrantPath = "/signin-handoff";

	/// <summary>The wiki address that returns to an outside client's waiting login.</summary>
	public const string ResumePath = "/signin-continue";

	/// <summary>The query parameter naming the wiki a visitor returns to.</summary>
	public const string SiteParameter = "site";

	/// <summary>The query parameter naming the page a visitor returns to.</summary>
	public const string ReturnUrlParameter = "returnurl";

	/// <summary>The query parameter saying that the registration form was opened.</summary>
	public const string RegistrationParameter = "registration";

	/// <summary>The query parameter with the random value that ties a round trip to one browser.</summary>
	public const string AttemptParameter = "attempt";

	/// <summary>The query parameter with a wiki's proof of a session or logout.</summary>
	public const string CodeParameter = "code";

	/// <summary>The query parameter with an outside client's waiting login.</summary>
	public const string RequestParameter = "request";

	/// <summary>The query parameter marking a waiting login that has already been to the form once.</summary>
	public const string ResumedParameter = "resumed";

	/// <summary>The query parameter with the SSO site's answer about the browser's session; it also stops a second check.</summary>
	public const string CheckedParameter = "sso";

	/// <summary>The answer that there is a session.</summary>
	public const string CheckedFound = "found";

	/// <summary>The answer that there is none, so the wiki shows its form.</summary>
	public const string CheckedNone = "none";

	/// <summary>The OpenID Connect prompt that allows no page to be shown.</summary>
	public const string PromptNone = "none";

	/// <summary>The OpenID Connect prompt that asks for the registration form.</summary>
	public const string PromptCreate = "create";

	/// <summary>The key marking a login that must end at the wiki's own form when it fails.</summary>
	public const string SilentKey = "silent";

	/// <summary>The scope that lets a client learn a visitor's catalogue access.</summary>
	public const string CatalogueScope = "catalogue";

	/// <summary>The claim holding <see cref="CatalogueView"/> or <see cref="CatalogueEdit"/>; absent without access.</summary>
	public const string CatalogueAccessClaim = "catalogue_access";

	/// <summary>The catalogue access value for an account that may only look.</summary>
	public const string CatalogueView = "view";

	/// <summary>The catalogue access value for an account that may make changes.</summary>
	public const string CatalogueEdit = "edit";

	/// <summary>The claim telling a client that the visitor chose "Remember me".</summary>
	public const string PersistentClaim = "persistent";

	/// <summary>The private claim that ties issued tokens to the account's security stamp, so a password change ends them.</summary>
	public const string SecurityStampClaim = "security_stamp";

	/// <summary>The site identifier of the login site. No content carries it, so site-filtered queries there find nothing.</summary>
	public const int SignInSiteId = 0;

	/// <summary>The cookie holding a wiki or login-site session once the central login is on.</summary>
	public const string SessionCookieName = "wiki_session";
}
