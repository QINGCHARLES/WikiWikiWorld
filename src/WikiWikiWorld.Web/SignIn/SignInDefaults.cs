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

	/// <summary>Where a client receives a completed logout.</summary>
	public const string SignedOutCallbackPath = "/signout-callback-oidc";

	/// <summary>The endpoint that starts a login.</summary>
	public const string AuthorizePath = "/connect/authorize";

	/// <summary>The endpoint that exchanges a login code for tokens.</summary>
	public const string TokenPath = "/connect/token";

	/// <summary>The endpoint that reports an account's current name, picture and access.</summary>
	public const string UserInfoPath = "/connect/userinfo";

	/// <summary>The endpoint that ends the central session.</summary>
	public const string EndSessionPath = "/connect/logout";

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

	/// <summary>The cookie remembering the language of the wiki the visitor came from.</summary>
	public const string LanguageCookieName = "signin_language";

	/// <summary>The query parameter marking a login that is being retried once after its browser state expired.</summary>
	public const string RetryParameter = "retry";
}
