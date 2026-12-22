using Microsoft.Extensions.Options;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Keeps the login site and the wikis apart although one application serves both: the login site answers only its home
/// page, login endpoints, old account addresses (which redirect) and static files, and the wikis do not answer login endpoints. With the central login off, no host
/// answers them.
/// </summary>
/// <param name="Next">The next middleware in the pipeline.</param>
/// <param name="SignIn">The central login settings.</param>
public sealed class SignInHostMiddleware(RequestDelegate Next, IOptions<CentralSignInOptions> SignIn)
{
	/// <summary>The login endpoints, which exist only on the login site.</summary>
	private static readonly PathString[] EndpointPaths =
	[
		SignInDefaults.AuthorizePath, SignInDefaults.TokenPath, SignInDefaults.UserInfoPath, SignInDefaults.SessionPath,
		"/.well-known/openid-configuration", "/.well-known/jwks",
	];

	/// <summary>Everything else the login site serves: its home page, account addresses that redirect, error pages and static files.</summary>
	private static readonly PathString[] SitePaths =
	[
		"/Account", "/NotFound", "/Error", "/css", "/fonts", "/images", "/js", "/icons.svg", "/favicon.ico", "/robots.txt",
		"/login:", "/register:", "/verify-email:", "/confirm-email:", "/resend-verification:", "/forgot-password:", "/reset-password:",
	];

	/// <summary>Passes on requests that belong to their host, and answers 404 for the rest.</summary>
	/// <param name="Context">The current request.</param>
	/// <returns>A task that completes when the request has been handled.</returns>
	public Task InvokeAsync(HttpContext Context)
	{
		PathString Path = Context.Request.Path;
		bool IsEndpoint = EndpointPaths.Any(e => Path.StartsWithSegments(e, StringComparison.OrdinalIgnoreCase));
		bool IsAllowed;
		if (SignIn.Value.IsSignInHost(Context.Request.Host.Host))
		{
			if (!Path.HasValue || Path == "/")
			{
				Context.Request.Path = "/Account/Home";
				return Next(Context);
			}

			IsAllowed = IsEndpoint || SitePaths.Any(s => Path.StartsWithSegments(s, StringComparison.OrdinalIgnoreCase));
		}
		else
		{
			IsAllowed = !IsEndpoint;
		}

		if (IsAllowed)
			return Next(Context);

		Context.Response.StatusCode = StatusCodes.Status404NotFound;
		return Task.CompletedTask;
	}
}
