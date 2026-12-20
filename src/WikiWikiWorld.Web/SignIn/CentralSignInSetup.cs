using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using WikiWikiWorld.Data.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>Registers both halves of the central login: the login site, and the wikis as its clients.</summary>
public static partial class CentralSignInSetup
{
	/// <summary>
	/// How long a visitor may take to log in or register before the wiki has to start again. It covers waiting for a
	/// verification email; a login that takes longer is retried once without the visitor noticing.
	/// </summary>
	private static readonly TimeSpan AttemptLifetime = TimeSpan.FromHours(1);

	/// <summary>Adds the settings always, and the services only when an authority is configured.</summary>
	/// <param name="Builder">The application builder.</param>
	/// <param name="ConnectionString">The application database.</param>
	/// <param name="DataPath">The persistent data folder, which holds the signing keys.</param>
	/// <param name="Interceptors">The SQLite connection settings every context uses.</param>
	public static void AddCentralSignIn(this WebApplicationBuilder Builder, string ConnectionString, string DataPath, params IInterceptor[] Interceptors)
	{
		IConfigurationSection Section = Builder.Configuration.GetSection(CentralSignInOptions.SectionName);
		Builder.Services.AddOptions<CentralSignInOptions>().Bind(Section).ValidateDataAnnotations().ValidateOnStart();
		CentralSignInOptions Settings = Section.Get<CentralSignInOptions>() ?? new();
		if (!Settings.IsEnabled)
			return;

		Builder.Services.AddDbContext<SignInDbContext>(Options => Options
			.UseSqlite(ConnectionString)
			.AddInterceptors(Interceptors)
			.UseOpenIddict());

		AddSignInSite(Builder.Services, Settings, Path.Combine(DataPath, "signin-keys"));
		AddWikiClient(Builder.Services, Settings);
	}

	/// <summary>Adds the OpenID Connect server and its storage.</summary>
	/// <param name="Services">The service collection.</param>
	/// <param name="Settings">The central login settings.</param>
	/// <param name="KeyFolder">Where the signing and encryption keys are kept.</param>
	private static void AddSignInSite(IServiceCollection Services, CentralSignInOptions Settings, string KeyFolder)
	{
		Services.AddOpenIddict()
			.AddCore(Options => Options.UseEntityFrameworkCore().UseDbContext<SignInDbContext>())
			.AddServer(Options =>
			{
				Options.SetIssuer(Settings.GetAuthorityUri())
					.SetAuthorizationEndpointUris(SignInDefaults.AuthorizePath)
					.SetTokenEndpointUris(SignInDefaults.TokenPath)
					.SetUserInfoEndpointUris(SignInDefaults.UserInfoPath)
					.SetEndSessionEndpointUris(SignInDefaults.EndSessionPath)
					.AllowAuthorizationCodeFlow()
					.RequireProofKeyForCodeExchange()
					.RegisterScopes(Scopes.Profile, SignInDefaults.CatalogueScope)
					// The wikis never use their access token. Outside clients get a longer one; see SignInStorageService.
					.SetAccessTokenLifetime(TimeSpan.FromMinutes(5))
					.UseReferenceAccessTokens()
					.AddSigningKey(new RsaSecurityKey(SignInKeys.LoadOrCreate(KeyFolder, "signing")))
					.AddEncryptionKey(new RsaSecurityKey(SignInKeys.LoadOrCreate(KeyFolder, "encryption")));
				// Hashed challenges only; the plain method gives no protection if a request is read by someone else.
				Options.Configure(o => o.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));
				// Lets a wiki's Contribute button open registration instead of the login form.
				Options.Configure(o => o.PromptValues.Add(PromptValues.Create));
				Options.UseAspNetCore()
					.EnableAuthorizationEndpointPassthrough()
					.EnableTokenEndpointPassthrough()
					.EnableUserInfoEndpointPassthrough()
					.EnableEndSessionEndpointPassthrough();
			});
		Services.AddHostedService<SignInStorageService>();
	}

	/// <summary>Makes every wiki host a client of the login site and shares its session between the site's editions.</summary>
	/// <param name="Services">The service collection.</param>
	/// <param name="Settings">The central login settings.</param>
	private static void AddWikiClient(IServiceCollection Services, CentralSignInOptions Settings)
	{
		Services.AddSingleton<SharedSiteCookieManager>();
		Services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
			.Configure<SharedSiteCookieManager>((Options, Cookies) =>
			{
				// A new name, because an old cookie limited to one edition would otherwise be sent beside the shared one.
				Options.Cookie.Name = SignInDefaults.SessionCookieName;
				Options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
				Options.CookieManager = Cookies;
			});

		Services.AddAuthentication().AddOpenIdConnect(SignInDefaults.CentralScheme, Options =>
		{
			Options.Authority = Settings.Authority;
			Options.ClientId = SignInDefaults.WikiClientId;
			Options.ResponseType = OpenIdConnectResponseType.Code;
			// A plain redirect back, so the short-lived login cookies need not be allowed in cross-site posts.
			Options.ResponseMode = OpenIdConnectResponseMode.Query;
			Options.CorrelationCookie.SameSite = SameSiteMode.Lax;
			Options.NonceCookie.SameSite = SameSiteMode.Lax;
			Options.UsePkce = true;
			Options.CallbackPath = SignInDefaults.CallbackPath;
			Options.SignedOutCallbackPath = SignInDefaults.SignedOutCallbackPath;
			Options.SignInScheme = IdentityConstants.ExternalScheme;
			Options.SignOutScheme = IdentityConstants.ApplicationScheme;
			Options.MapInboundClaims = false;
			Options.RemoteAuthenticationTimeout = AttemptLifetime;
			Options.ProtocolValidator.NonceLifetime = AttemptLifetime;
			Options.Scope.Clear();
			Options.Scope.Add(Scopes.OpenId);
			Options.Scope.Add(Scopes.Profile);
			if (Settings.UseLoopbackBackchannel)
				Options.BackchannelHttpHandler = new SocketsHttpHandler { ConnectCallback = ConnectToLoopbackAsync, UseCookies = false, UseProxy = false };
			Options.Events = new OpenIdConnectEvents
			{
				OnRedirectToIdentityProvider = AddLanguageAsync,
				OnTokenValidated = KeepIdentityTokenAsync,
				OnTicketReceived = StartSessionAsync,
				OnRemoteFailure = RetryOnceAsync,
			};
		});
	}

	/// <summary>Opens the backchannel connection to this machine instead of the login site's public address.</summary>
	/// <param name="Context">The requested endpoint, whose port is kept.</param>
	/// <param name="CancellationToken">Cancels connecting.</param>
	/// <returns>The connected stream, over which the handler then runs TLS for the login site's name.</returns>
	private static async ValueTask<Stream> ConnectToLoopbackAsync(SocketsHttpConnectionContext Context, CancellationToken CancellationToken)
	{
		Socket Connection = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
		try
		{
			await Connection.ConnectAsync(IPAddress.Loopback, Context.DnsEndPoint.Port, CancellationToken);
			return new NetworkStream(Connection, ownsSocket: true);
		}
		catch
		{
			Connection.Dispose();
			throw;
		}
	}

	/// <summary>Asks the login site to show the wiki's own language.</summary>
	/// <param name="Context">The outgoing login request.</param>
	/// <returns>A completed task.</returns>
	private static Task AddLanguageAsync(RedirectContext Context)
	{
		Context.ProtocolMessage.UiLocales = CultureInfo.CurrentUICulture.Name;
		return Task.CompletedTask;
	}

	/// <summary>Keeps the identity token in the session; logging out sends it back to prove the request is the visitor's own.</summary>
	/// <param name="Context">The validated login.</param>
	/// <returns>A completed task.</returns>
	private static Task KeepIdentityTokenAsync(TokenValidatedContext Context)
	{
		if (Context.TokenEndpointResponse?.IdToken is string IdentityToken)
			Context.Properties!.StoreTokens([new AuthenticationToken { Name = OpenIdConnectParameterNames.IdToken, Value = IdentityToken }]);
		return Task.CompletedTask;
	}

	/// <summary>Turns a completed central login into the ordinary Identity session the rest of the wiki expects.</summary>
	/// <param name="Context">The completed login.</param>
	/// <returns>A task that completes when the session has been started.</returns>
	private static async Task StartSessionAsync(TicketReceivedContext Context)
	{
		// Handled here in every case: continuing would store a second, external session cookie.
		Context.HandleResponse();

		SignInManager<User> SignInManager = Context.HttpContext.RequestServices.GetRequiredService<SignInManager<User>>();
		string? Subject = Context.Principal?.FindFirstValue(Claims.Subject);
		User? Account = Subject is null ? null : await SignInManager.UserManager.FindByIdAsync(Subject);
		if (Account is null || Account.IsDisabled)
		{
			Context.Response.Redirect("/Account/SignInFailed");
			return;
		}

		AuthenticationProperties Session = new() { IsPersistent = Context.Principal!.FindFirstValue(SignInDefaults.PersistentClaim) == "true" };
		Session.StoreTokens(Context.Properties!.GetTokens());
		await SignInManager.SignInAsync(Account, Session);
		Context.Response.Redirect(Context.ReturnUri ?? "/");
	}

	/// <summary>
	/// Starts a failed login again, once. The usual cause is a visitor who took longer than <see cref="AttemptLifetime"/>,
	/// and by then the login site knows them. A second failure shows a page instead, so blocked cookies cannot cause a loop.
	/// </summary>
	/// <param name="Context">The failed login.</param>
	/// <returns>A completed task.</returns>
	private static Task RetryOnceAsync(RemoteFailureContext Context)
	{
		Context.HandleResponse();
		if (Context.Properties is null || Context.Properties.Items.ContainsKey(SignInDefaults.RetryParameter))
		{
			LogFailed(Context.HttpContext.RequestServices.GetRequiredService<ILogger<CentralSignInOptions>>(), Context.Failure);
			Context.Response.Redirect("/Account/SignInFailed");
			return Task.CompletedTask;
		}

		Context.Response.Redirect($"/Account/Login{QueryString.Create(
		[
			new KeyValuePair<string, string?>("returnurl", Context.Properties.RedirectUri ?? "/"),
			new KeyValuePair<string, string?>(SignInDefaults.RetryParameter, "1"),
		])}");
		return Task.CompletedTask;
	}

	/// <summary>Reports a login that could not be completed.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Error">What went wrong, if known.</param>
	[LoggerMessage(EventId = 7103, Level = LogLevel.Warning, Message = "A login through the central login site could not be completed.")]
	private static partial void LogFailed(ILogger Logger, Exception? Error);
}
