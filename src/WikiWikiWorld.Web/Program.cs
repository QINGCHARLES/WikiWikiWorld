using System.IO.Compression;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using WikiWikiWorld.Web;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Controllers.Api;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.SignIn;

if (args.Length > 0 && args[0] is "backfill-categories" or "backfill-references")
{
	Environment.ExitCode = await IndexBackfillCommand.RunAsync(args[0], args[1..]);
	return;
}

if (args.Length > 0 && args[0] is "grant-role" or "revoke-role")
{
	Environment.ExitCode = await RoleAssignmentCommand.RunAsync(args);
	return;
}

WebApplicationBuilder Builder = WebApplication.CreateBuilder(args);

Builder.Host.UseSystemd();

string? LogWebApiKey = Builder.Configuration["LogWeb:ApiKey"];
if (!string.IsNullOrWhiteSpace(LogWebApiKey))
{
	Builder.Services.AddHttpClient(LogWebErrorReporter.ClientName, Client => Client.Timeout = TimeSpan.FromSeconds(5))
		.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
		.RemoveAllLoggers();
	Builder.Services.AddSingleton(Services => new LogWebErrorReporter(
		Services.GetRequiredService<IHttpClientFactory>(),
		Services.GetRequiredService<IHostEnvironment>(),
		Services.GetRequiredService<ILogger<LogWebErrorReporter>>(),
		LogWebApiKey));
	Builder.Services.AddHostedService(Services => Services.GetRequiredService<LogWebErrorReporter>());
}

Builder.Services.AddOptions<ApplicationStartupOptions>()
	.Bind(Builder.Configuration.GetSection(ApplicationStartupOptions.SectionName))
	.ValidateDataAnnotations()
	.Validate(Options => Options.DevelopmentHttpsPort != Options.DevelopmentHttpPort, "Development HTTP and HTTPS ports must be different.")
	.ValidateOnStart();

ApplicationStartupOptions StartupOptions = Builder.Configuration
	.GetSection(ApplicationStartupOptions.SectionName)
	.Get<ApplicationStartupOptions>() ?? new();

// Only configure Kestrel manually for development
// In production, use appsettings.Production.json configuration
if (Builder.Environment.IsDevelopment())
{
	Builder.WebHost.ConfigureKestrel(Options =>
	{
		Options.ListenAnyIP(StartupOptions.DevelopmentHttpsPort, ListenOptions =>
		{
			// Use the development certificate for subdomain support
			X509Certificate2Collection Certs = [];

			if (!string.IsNullOrWhiteSpace(StartupOptions.DevelopmentHttpsCertificateSubjectName))
			{
				using X509Store CertStore = new(StoreName.My, StoreLocation.CurrentUser);
				CertStore.Open(OpenFlags.ReadOnly);

				Certs = CertStore.Certificates.Find(
					X509FindType.FindBySubjectName,
					StartupOptions.DevelopmentHttpsCertificateSubjectName,
					validOnly: false);
			}

			if (Certs.Count > 0)
			{
				ListenOptions.UseHttps(Certs[0]);
			}
			else
			{
				ListenOptions.UseHttps(); // Fall back to default cert
			}
		});
		Options.ListenAnyIP(StartupOptions.DevelopmentHttpPort);
	});
}

Builder.Services.AddOptions<SiteConfiguration>()
	.Bind(Builder.Configuration.GetSection("SiteConfiguration"))
	.Validate(Options => Options.Sites.All(Site => Site.CopyrightAgent is null or { IsComplete: true }), "A site's CopyrightAgent is missing details.")
	.ValidateOnStart();
Builder.Services.AddSingleton(new SiteStylesheetCatalog(
	Builder.Environment.WebRootFileProvider,
	(Builder.Configuration.GetSection("SiteConfiguration").Get<SiteConfiguration>() ?? new()).Sites.Select(Site => Site.SiteId)));
Builder.Services.Configure<DomainRedirectOptions>(Builder.Configuration.GetSection(DomainRedirectOptions.SectionName));
Builder.Services.AddSingleton(Services =>
{
	IWebHostEnvironment Environment = Services.GetRequiredService<IWebHostEnvironment>();
	int[] ConfiguredSiteIds = [.. Services.GetRequiredService<IOptions<SiteConfiguration>>().Value.Sites.Select(Site => Site.SiteId)];
	return InfoboxSchemaCatalog.Load(
		Path.Combine(Environment.ContentRootPath, InfoboxSchemaCatalog.FolderName),
		ConfiguredSiteIds,
		RejectUnconfiguredSites: Environment.IsProduction(),
		Services.GetRequiredService<ILogger<InfoboxSchemaCatalog>>());
});

// Add memory cache service
Builder.Services.AddMemoryCache();
Builder.Services.AddSingleton<EditionCacheVersions>();
Builder.Services.AddOptions<ArticleRenderCacheOptions>()
	.Bind(Builder.Configuration.GetSection(ArticleRenderCacheOptions.SectionName))
	.ValidateDataAnnotations()
	.ValidateOnStart();
Builder.Services.AddKeyedSingleton(ArticleRenderCacheOptions.SectionName, CachedArticleRenderer.CreateCache);
Builder.Services.AddSingleton<CatalogueCountsRefresher>();
Builder.Services.AddHostedService(Services => Services.GetRequiredService<CatalogueCountsRefresher>());
Builder.Services.Configure<HomePageOptions>(Builder.Configuration.GetSection(HomePageOptions.SectionName));
Builder.Services.AddSingleton<HomeFeaturesRefresher>();
Builder.Services.AddHostedService(Services => Services.GetRequiredService<HomeFeaturesRefresher>());

// Configured Static File Path
string DataPath = string.IsNullOrWhiteSpace(StartupOptions.DataPath)
	? Path.Combine(Builder.Environment.ContentRootPath, "data")
	: Path.IsPathRooted(StartupOptions.DataPath)
		? StartupOptions.DataPath
		: Path.GetFullPath(Path.Combine(Builder.Environment.ContentRootPath, StartupOptions.DataPath));

string SiteFilesPath = Path.Combine(DataPath, "sitefiles");
string WellKnownPath = Path.Combine(DataPath, ".well-known");
string DataProtectionKeysPath = Path.Combine(DataPath, "dataprotection-keys");

// Data Protection keys encrypt Identity authentication cookies and antiforgery tokens. Persist
// them under the data volume rather than the container filesystem: update.sh replaces the
// container on every deploy, and regenerated keys would sign out every logged-in user and reject
// the form post of anyone mid-edit with a 400. SetApplicationName pins the isolation key, which
// otherwise derives from the content root path.
Directory.CreateDirectory(DataProtectionKeysPath);

Builder.Services.AddDataProtection()
	.PersistKeysToFileSystem(new DirectoryInfo(DataProtectionKeysPath))
	.SetApplicationName("WikiWikiWorld");

// Register Options
Builder.Services.AddOptions<FileStorageOptions>()
	.Bind(Builder.Configuration.GetSection("FileStorage"))
	.Configure(Options =>
	{
		Options.SiteFilesPath = SiteFilesPath;
	})
	.ValidateDataAnnotations()
	.Validate(Options => !string.IsNullOrWhiteSpace(Options.SiteFilesPath), "Site files path is required.")
	.ValidateOnStart();

Builder.Services.AddOptions<FormOptions>()
	.PostConfigure<IOptions<FileStorageOptions>>((Options, Storage) =>
	{
		Options.MultipartBodyLengthLimit = Math.Max(Options.MultipartBodyLengthLimit, Storage.Value.MaxVideoUploadSizeBytes);
	});
Builder.Services.AddOptions<KestrelServerOptions>()
	.PostConfigure<IOptions<FileStorageOptions>>((Options, Storage) =>
	{
		// Keep room for the article text and multipart boundaries in addition to the video itself.
		const long MultipartOverheadBytes = 1024 * 1024;
		if (Options.Limits.MaxRequestBodySize is long CurrentLimitBytes)
		{
			Options.Limits.MaxRequestBodySize = Math.Max(CurrentLimitBytes, Storage.Value.MaxVideoUploadSizeBytes + MultipartOverheadBytes);
		}
	});

string? ConnectionString = Builder.Configuration.GetConnectionString("DefaultConnection");

// FALLBACK: If no config found, calculate the default path (Local Dev or Default Prod)
if (string.IsNullOrWhiteSpace(ConnectionString))
{
    ConnectionString = $"Data Source={Path.Combine(DataPath, "app.db")}";
}

// Initialize SQLite database-level settings (WAL mode, page size)
SqliteInitializer.Initialize(ConnectionString);

// Create interceptors for per-connection PRAGMAs and durability
SqlitePragmaInterceptor PragmaInterceptor = new(
    BusyTimeoutMs: 10_000,
    CacheSizePages: -20_000,
    MmapSizeBytes: 2_147_483_648
);
SqliteDurabilityInterceptor DurabilityInterceptor = new();

Builder.Services.AddSingleton<CategoryMembershipSaveInterceptor>();
Builder.Services.AddSingleton<ArticleReferenceSaveInterceptor>();

// IndexNow tells search engines about changed pages; it stays off until a key is configured (production only).
Builder.Services.AddOptions<IndexNowOptions>()
	.Bind(Builder.Configuration.GetSection(IndexNowOptions.SectionName))
	.Configure(Options => Options.StatePath = Path.Combine(DataPath, "indexnow-state.json"))
	.ValidateDataAnnotations()
	.ValidateOnStart();
Builder.Services.AddHttpClient(IndexNowSubmitter.ClientName, Client => Client.Timeout = TimeSpan.FromSeconds(30))
	.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false })
	.RemoveAllLoggers();
Builder.Services.AddSingleton<IndexNowSubmitter>();
Builder.Services.AddHostedService(Services => Services.GetRequiredService<IndexNowSubmitter>());
Builder.Services.AddSingleton<IndexNowSaveInterceptor>();

Builder.Services.AddDbContext<WikiWikiWorldDbContext>((Services, Options) =>
    Options.UseSqlite(ConnectionString, SqliteOptions =>
    {
        SqliteOptions.ExecutionStrategy(Dependencies =>
            new SqliteRetryExecutionStrategy(Dependencies, MaxRetryCount: 3));
    })
    .AddInterceptors(PragmaInterceptor, DurabilityInterceptor, Services.GetRequiredService<CategoryMembershipSaveInterceptor>(),
        Services.GetRequiredService<ArticleReferenceSaveInterceptor>(), Services.GetRequiredService<IndexNowSaveInterceptor>()));

// ✅ Register Repositories

Builder.Services.AddScoped<SiteResolverService>();
Builder.Services.AddScoped<ISiteContextService, SiteContextService>();
Builder.Services.AddScoped<ArticleRevisionService>();
Builder.Services.AddScoped<ArticleLockService>();
Builder.Services.AddScoped<BookmarkService>();
Builder.Services.AddScoped<FileUsageService>();
Builder.Services.AddScoped<ProfileService>();
Builder.Services.AddScoped<ProfilePictureService>();
Builder.Services.AddScoped<PrivateMessagingService>();
Builder.Services.AddScoped<NotificationService>();
Builder.Services.AddScoped<TalkMentions>();
Builder.Services.AddScoped<FirehoseService>();
Builder.Services.AddScoped<ArticleSearchService>();
Builder.Services.AddScoped<DownloadCatalogue>();
Builder.Services.AddScoped<ArticleRenderer>();
Builder.Services.AddScoped<IArticleRenderer, CachedArticleRenderer>();
Builder.Services.AddScoped<PublicationHeadBuilder>();
Builder.Services.AddSingleton<PublicationShareImageCache>();
Builder.Services.AddSingleton<ImageDisplaySizeCache>();
Builder.Services.AddSingleton<SiteLogoUrlProvider>();
Builder.Services.AddScoped<FileUploadStorageService>();
Builder.Services.AddScoped<RevisionPurgeService>();
Builder.Services.AddScoped<FileMigrationService>();
Builder.Services.AddScoped<ArticleDomainRedirectService>();
Builder.Services.AddScoped<ArticleLanguageService>();
Builder.Services.AddSingleton<TrustedLinkDomainList>();
Builder.Services.AddScoped<TrustedLinkDomainService>();
Builder.Services.AddScoped<DownloadAdminService>();
Builder.Services.AddScoped<PermissionService>();
Builder.Services.AddScoped<UserAdministrationService>();
Builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
Builder.Services.AddSingleton<IMarkdownPipelineFactory, MarkdownPipelineFactory>();
Builder.Services.AddScoped<ISitemapService, SitemapService>();
Builder.Services.AddHttpContextAccessor();

// ✅ Register Identity with EF Core
Builder.Services.AddIdentity<User, Role>()
    .AddEntityFrameworkStores<WikiWikiWorldDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>();

// ✅ Configure Identity Options (Modify as needed)
Builder.Services.Configure<IdentityOptions>(options =>
{
    // Password settings
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;

    // Lockout settings
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // User settings
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
    // New accounts must verify their address (and pass the one-off captcha) before signing in or getting API tokens.
    options.SignIn.RequireConfirmedEmail = true;
});

// Check access and the security stamp on each request so a disabled account loses its existing session immediately.
Builder.Services.ConfigureApplicationCookie(Options =>
{
    Options.Events.OnValidatePrincipal = async Context =>
    {
        SignInManager<User> SignInManager = Context.HttpContext.RequestServices.GetRequiredService<SignInManager<User>>();
        User? Account = await SignInManager.ValidateSecurityStampAsync(Context.Principal);
        if (Account is null || Account.IsDisabled || Account.DateDeleted is not null
            || DevelopmentAccountPolicy.IsBlocked(Builder.Environment.EnvironmentName, Account.UserName, Account.Email))
        {
            Context.RejectPrincipal();
            await Context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }

        await SecurityStampValidator.ValidatePrincipalAsync(Context);
    };
    // There is no access-denied page. Answer 403 instead of redirecting to one; the status-code page then shows the
    // not-found page (with 404), so a refused account cannot tell an admin page exists.
    Options.Events.OnRedirectToAccessDenied = Context =>
    {
        Context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

// One login for every wiki and magazedia.org, off until CentralSignIn:Authority is set; see doc/central-sign-in.md.
Builder.Services.AddScoped<SessionHandoff>();
Builder.AddCentralSignIn(ConnectionString, DataPath, PragmaInterceptor, DurabilityInterceptor);

// Per-client limits on sign-in and registration POSTs; see AuthRateLimiting and doc/account-security-plan.md.
Builder.Services.AddOptions<AuthRateLimitOptions>()
	.Bind(Builder.Configuration.GetSection(AuthRateLimitOptions.SectionName))
	.ValidateDataAnnotations()
	.ValidateOnStart();
Builder.Services.AddSingleton<AuthEventLog>();
Builder.Services.AddAuthRateLimiting();

// Account emails (verification, password reset) and the one-off captcha; see doc/account-security-plan.md.
Builder.Services.AddOptions<EmailOptions>()
	.Bind(Builder.Configuration.GetSection(EmailOptions.SectionName))
	.ValidateDataAnnotations()
	.ValidateOnStart();
Builder.Services.AddOptions<TurnstileOptions>()
	.Bind(Builder.Configuration.GetSection(TurnstileOptions.SectionName))
	.Validate(Settings => Builder.Environment.IsDevelopment() || (Settings.VerifyHostname
		&& Settings.VerifyEndpoint == TurnstileOptions.Origin + "/turnstile/v0/siteverify"
		&& !Settings.SecretKey.StartsWith("1x000000", StringComparison.Ordinal)),
		"Turnstile requires production credentials, hostname verification and Cloudflare Siteverify outside Development.")
	.ValidateDataAnnotations()
	.ValidateOnStart();
Builder.Services.AddHttpClient(TransactionalEmailService.ClientName, Client => Client.Timeout = TimeSpan.FromSeconds(15))
	.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
	.RemoveAllLoggers();
Builder.Services.AddHttpClient(TurnstileVerifier.ClientName, Client => Client.Timeout = TimeSpan.FromSeconds(10))
	.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
	.RemoveAllLoggers();
Builder.Services.AddSingleton(Services =>
{
	EmailOptions EmailSettings = Services.GetRequiredService<IOptions<EmailOptions>>().Value;
	string DropFolder = Path.IsPathRooted(EmailSettings.DropFolder) ? EmailSettings.DropFolder : Path.Combine(DataPath, EmailSettings.DropFolder);
	return ActivatorUtilities.CreateInstance<TransactionalEmailService>(Services, DropFolder);
});
Builder.Services.AddSingleton<TurnstileVerifier>();
Builder.Services.AddSingleton<AccountFlowTokens>();
Builder.Services.AddScoped<AccountEmailService>();

// ✅ Add Authentication & Authorization Middleware with JWT and Cookies
Builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = "SmartScheme";
})
.AddPolicyScheme("SmartScheme", "JWT or Cookies", options =>
{
    options.ForwardDefaultSelector = context =>
    {
        // Route Bearer requests to JWT; everything else (incl. browser cookie auth) to the
        // cookie scheme. The scheme token is matched ordinal/case-insensitively per RFC 7235
        // §2.1 (a client may legitimately send "bearer <token>"). A present-but-invalid Bearer
        // token deliberately does NOT fall back to cookies — API clients should get a 401 and
        // refresh rather than be silently cookie-authed.
        string? AuthHeader = context.Request.Headers["Authorization"].FirstOrDefault();
        if (!string.IsNullOrEmpty(AuthHeader) && AuthHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return JwtBearerDefaults.AuthenticationScheme;
        }
        return IdentityConstants.ApplicationScheme;
    };
})
.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
{
    string? JwtSecret = Builder.Configuration["JwtSettings:Secret"];
    if (string.IsNullOrWhiteSpace(JwtSecret))
    {
        throw new InvalidOperationException("JWT secret is not configured. Please set the JwtSettings:Secret value in your configuration.");
    }

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = Builder.Configuration["JwtSettings:Issuer"],
        ValidAudience = Builder.Configuration["JwtSettings:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtSecret))
    };
    options.Events = new JwtBearerEvents
    {
        // Tokens can last up to a year. Each request verifies that the account is enabled and that its security
        // stamp still matches the one issued with the token.
        OnTokenValidated = async Context =>
        {
            if (DevelopmentAccountPolicy.IsBlocked(Builder.Environment.EnvironmentName, Context.Principal?.Identity?.Name))
            {
                Context.Fail("Invalid credentials.");
                return;
            }

            string? UserId = Context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            string? TokenStamp = Context.Principal?.FindFirst(AuthApiController.SecurityStampClaimType)?.Value;
            UserManager<User> UserManager = Context.HttpContext.RequestServices.GetRequiredService<UserManager<User>>();
            User? TokenUser = UserId is null ? null : await UserManager.FindByIdAsync(UserId);

            if (TokenUser is null || TokenUser.IsDisabled || TokenUser.DateDeleted is not null || string.IsNullOrEmpty(TokenStamp)
                || !string.Equals(TokenStamp, await UserManager.GetSecurityStampAsync(TokenUser), StringComparison.Ordinal))
            {
                Context.Fail("Invalid credentials.");
            }
        }
    };
});

Builder.Services.AddResponseCompression(options =>
{
    // HTTPS pages opt in only when returning an anonymous public preview.
    options.MimeTypes = ["text/html"];
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.Providers.Add<DeflateResponseCompressionProvider>();
});
Builder.Services.Configure<BrotliCompressionProviderOptions>(Options => Options.Level = CompressionLevel.Optimal);

// 308 matches the previous rewrite-rule behavior (default is 307)
Builder.Services.AddHttpsRedirection(options =>
{
    options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
});

// One policy per Permission, named after it; AppRoles.Grants decides which roles hold each one.
Builder.Services.AddAuthorization(Options =>
{
    foreach (Permission Permission in Enum.GetValues<Permission>())
    {
        Options.AddPolicy(Permission.ToString(), Policy => Policy
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(Permission)));
    }
});

// Add services to the container.
Builder.Services.AddRazorPages(options =>
{
    options.Conventions.ConfigureFilter(new ThemePageFilter());
    options.Conventions.AddFolderApplicationModelConvention("/Account", Model => Model.Filters.Add(new Microsoft.AspNetCore.Mvc.TypeFilterAttribute(typeof(AccountPageFilter))));

    // Vanity URL routes (previously IIS-style rewrite rules)
    options.Conventions.AddPageRoute("/Account/Login", "login:");
    options.Conventions.AddPageRoute("/Account/Register", "register:");
    options.Conventions.AddPageRoute("/Account/VerifyEmail", "verify-email:");
    options.Conventions.AddPageRoute("/Account/ConfirmEmail", "confirm-email:");
    options.Conventions.AddPageRoute("/Account/ResendVerification", "resend-verification:");
    options.Conventions.AddPageRoute("/Account/ForgotPassword", "forgot-password:");
    options.Conventions.AddPageRoute("/Account/ResetPassword", "reset-password:");
    options.Conventions.AddPageRoute("/Dmca", "dmca:");
    options.Conventions.AddPageRoute("/Privacy", "privacy-policy:");
    options.Conventions.AddPageRoute("/Terms", "terms:");
    options.Conventions.AddPageRoute("/About", "about:");
    options.Conventions.AddPageRoute("/Article/Firehose", "firehose:");
    options.Conventions.AddPageRoute("/Search", "search:");
    options.Conventions.AddPageRoute("/Info/Sitemap", "info:sitemap");
    options.Conventions.AddPageRoute("/Info/SitemapSection", "info:sitemap/{section}");
    options.Conventions.AddPageRoute("/Info/SitemapSection", "info:sitemap/{section}/page/{pageNumber:int}");
    options.Conventions.AddPageRoute("/Info/SitemapSection", "info:sitemap/{section}/{bucket}");
    options.Conventions.AddPageRoute("/Info/SitemapSection", "info:sitemap/{section}/{bucket}/page/{pageNumber:int}");
    // Note: "create:" is routed by ArticleRouteTransformer, not a page route convention.
    // A page targeted by the dynamic transformer must keep a single conventional route,
    // otherwise dynamic matches become ambiguous (CreateEdit is also the /edit target).
    options.Conventions.AddPageRoute("/Wiki/Upload", "wiki:upload");
    options.Conventions.AddPageRoute("/Wiki/TrustedDomains", "wiki:trusted-domains");
    options.Conventions.AddPageRoute("/Wiki/PurgeRevision", "wiki:purge-revision");
    options.Conventions.AddPageRoute("/Profile/Contributions", "@{Username}/contributions");
    options.Conventions.AddPageRoute("/Profile/Messages", "@{Username}/messages/{Tab?}");
    options.Conventions.AddPageRoute("/Profile/Notifications", "@{Username}/notifications");
    options.Conventions.AddPageRoute("/Profile/Bookmarks", "@{Username}/bookmarks/{listid:int?}");
    options.Conventions.AddPageRoute("/Profile/NewMessage", "message/new");
    options.Conventions.AddPageRoute("/Profile/NewMessage", "@{Recipient}/message/new");
    options.Conventions.AddPageRoute("/Profile/Conversation", "message/{ConversationId:guid}");
}).AddViewLocalization()
	// Data-annotation messages and display names are looked up in the same shared resources (keyed by their English text).
	.AddDataAnnotationsLocalization(Options => Options.DataAnnotationLocalizerProvider = (_, Factory) => Factory.Create(typeof(SharedResource)));

// Shared UI text lives in Resources/SharedResource.*.resx, keyed by the English text; see SharedResource.
Builder.Services.AddLocalization(Options => Options.ResourcesPath = "Resources");

// Catch-all article routing (article view, /edit, /history, /talk, /revision, /links, /uses, /languages, 404:)
Builder.Services.AddSingleton<ArticleRouteTransformer>();
Builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
    });

// ASP.NET Core 11 emits OpenAPI 3.2 by default. Stay on 3.1, the version this API has always
// published, until the bundled Scalar viewer and any external consumers are checked against 3.2.
Builder.Services.AddOpenApi(Options => Options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_1);

FileExtensionContentTypeProvider ContentTypeProvider = new();
ContentTypeProvider.Mappings[".mp4"] = VideoFileHelper.ContentType;
ContentTypeProvider.Mappings[".heic"] = "image/heic";
ContentTypeProvider.Mappings[".avif"] = "image/avif";

WebApplication App = Builder.Build();
CentralSignInOptions CentralSignIn = App.Services.GetRequiredService<IOptions<CentralSignInOptions>>().Value;

// A development database copied from production has no DevvyTheBot (production blocks it); recreate it from .local.
if (App.Environment.IsDevelopment())
{
    await DevelopmentAccountSeeder.EnsureAsync(App.Services, App.Environment.ContentRootPath, App.Lifetime.ApplicationStopping);
}

// Configure the HTTP request pipeline.
if (App.Services.GetService<LogWebErrorReporter>() is { } ErrorReporter)
{
	App.Use((Context, Next) =>
	{
		ErrorReporter.ObserveResponse(Context);
		return Next(Context);
	});
}

if (!App.Environment.IsDevelopment())
{
    App.UseExceptionHandler("/Error");
    App.UseHsts();
}

// Browser pages get the not-found page for empty error responses. API requests are left alone: re-executing them
// turned a 401 into that page's 404, and a POST into 400 (the page has no POST handler), so clients could not tell
// "sign in again" from "missing". The same goes for magazedia.org asking the login endpoints about a session.
App.UseWhen(
    Context => !Context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        && !Context.Request.Path.StartsWithSegments("/connect", StringComparison.OrdinalIgnoreCase),
    Branch => Branch.UseStatusCodePagesWithReExecute("/NotFound", "?statusCode={0}"));

// Load the infobox schemas now so a malformed or conflicting file stops startup instead of the first article render.
App.Services.GetRequiredService<InfoboxSchemaCatalog>();

using (IServiceScope StartupScope = App.Services.CreateScope())
{
	// Links rendered before this would all get nofollow. Requires AddRolesAndTrustedLinkDomains.sql to have been applied.
	await App.Services.GetRequiredService<TrustedLinkDomainList>()
		.ReloadAsync(StartupScope.ServiceProvider.GetRequiredService<WikiWikiWorldDbContext>(), CancellationToken.None);

	FileUploadStorageService FileUploadStorageService = StartupScope.ServiceProvider.GetRequiredService<FileUploadStorageService>();
	FileUploadStartupMaintenanceResult UploadRecovery = await FileUploadStorageService.FinalizeCommittedUploadsAndDeleteStaleTempFilesAsync(CancellationToken.None);
	foreach (FileUploadRecoveryIssue Issue in UploadRecovery.Issues)
	{
		App.Logger.LogWarning("Upload staging retained at {TemporaryFilePath}: {Reason}", Issue.TemporaryFilePath, Issue.Reason);
	}
}

App.MapControllers();
App.MapOpenApi();
App.MapScalarApiReference("/wiki:api-docs");

// MapGet does not match HEAD, so HEAD requests would fall through to the article catch-all and return 404.
string[] ReadMethods = [HttpMethods.Get, HttpMethods.Head];

App.MapMethods("/sitemap.xml", ReadMethods, async (ISitemapService SitemapService, HttpContext HttpContext, CancellationToken CancellationToken) =>
{
    string Sitemap = await SitemapService.GenerateSitemapAsync(CancellationToken);
    HttpContext.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Content(Sitemap, "application/xml; charset=utf-8");
}).ExcludeFromDescription();

App.MapMethods("/sitemaps/static.xml", ReadMethods, async (ISitemapService SitemapService, HttpContext HttpContext, CancellationToken CancellationToken) =>
{
    string? Sitemap = await SitemapService.GenerateStaticSitemapAsync(CancellationToken);
    if (Sitemap is null)
    {
        return Results.NotFound();
    }

    HttpContext.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Content(Sitemap, "application/xml; charset=utf-8");
}).ExcludeFromDescription();

App.MapMethods("/sitemaps/{section}-{pageNumber:int}.xml", ReadMethods, async (string Section, int PageNumber, ISitemapService SitemapService, HttpContext HttpContext, CancellationToken CancellationToken) =>
{
    string? Sitemap = await SitemapService.GenerateSectionSitemapAsync(Section, PageNumber, CancellationToken);
    if (Sitemap is null)
    {
        return Results.NotFound();
    }

    HttpContext.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Content(Sitemap, "application/xml; charset=utf-8");
}).ExcludeFromDescription();


// The IndexNow key file, which search engines fetch from each host to check that submissions come from this site.
string? IndexNowKey = App.Services.GetRequiredService<IOptions<IndexNowOptions>>().Value.Key;
if (!string.IsNullOrWhiteSpace(IndexNowKey))
{
	App.MapMethods($"/{IndexNowKey}.txt", ReadMethods, () => Results.Text(IndexNowKey, "text/plain", Encoding.UTF8)).ExcludeFromDescription();
}

App.MapMethods("/robots.txt", ReadMethods, (SiteResolverService SiteResolver, HttpContext Context) =>
{
    string BaseUrl = $"{Context.Request.Scheme}://{Context.Request.Host}";

    if (CentralSignIn.IsSignInHost(Context.Request.Host.Host))
    {
        // Account pages only: there is nothing to index.
        return Results.Text("User-agent: *\nDisallow: /\n", "text/plain");
    }

    try
    {
        // Get site context with culture-selector root domain check
        (_, _, bool IsCultureSelectorRootDomain) = SiteResolver.ResolveSiteAndCultureWithRootCheck();

        if (IsCultureSelectorRootDomain)
        {
            // Culture-selector root domain (e.g., magazedia.com) - minimal robots.txt
            // Full content is served from culture subdomains
            string MinimalContent = $"""
                User-agent: *
                Allow: /

                Sitemap: {BaseUrl}/sitemap.xml
                """;

            return Results.Content(MinimalContent, "text/plain");
        }

        // Culture subdomain or single-culture site - full robots.txt with disallows
        string Content = $"""
            User-agent: *
            Allow: /

            Disallow: /Account/
            Disallow: /Settings/
            Disallow: /Profile/Messages
            Disallow: /Article/CreateEdit
            Disallow: /Article/Delete
            Disallow: /Article/Lock
            Disallow: /*/delete$
            Disallow: /*/lock$
            Disallow: /*/links$
            Disallow: /*/uses$
            Disallow: /*/edit$
            Disallow: /*/history$
            Disallow: /*/history?
            Disallow: /*/revision/
            Disallow: /api/
            Disallow: /openapi/
            Disallow: /wiki:api-docs/

            Sitemap: {BaseUrl}/sitemap.xml
            """;

        return Results.Content(Content, "text/plain");
    }
    catch (InvalidOperationException)
    {
        // No valid site/culture could be resolved - return minimal robots.txt
        string Content = $"""
            User-agent: *
            Allow: /

            Sitemap: {BaseUrl}/sitemap.xml
            """;

        return Results.Content(Content, "text/plain");
    }
}).ExcludeFromDescription();

// Serve .well-known BEFORE UseHttpsRedirection so certbot HTTP-01 challenges on port 80
// are served directly without being caught by the HTTP→HTTPS 308 redirect
if (!Directory.Exists(WellKnownPath))
{
	Directory.CreateDirectory(WellKnownPath);
}

App.UseStaticFiles(new StaticFileOptions
{
	FileProvider = new PhysicalFileProvider(WellKnownPath),
	RequestPath = "/.well-known",
	ServeUnknownFileTypes = true
});

App.UseHttpsRedirection();

// Canonical host redirects (www strip, domain mappings, unknown hosts) and the
// culture-selector root-domain rewrite. Config-driven via DomainRedirects + SiteConfiguration.
// The central login site is no wiki, so it skips these and has its own rules.
App.UseMiddleware<SignInHostMiddleware>();

App.UseWhen(Context => !CentralSignIn.IsSignInHost(Context.Request.Host.Host), Wikis => Wikis.UseMiddleware<CanonicalDomainMiddleware>());

// UI text follows the host's culture subdomain (only CurrentUICulture; formatting culture is unchanged).
App.UseMiddleware<UiCultureMiddleware>();

App.UseRouting();

// After routing, so each endpoint's [EnableRateLimiting] policy is known.
App.UseRateLimiter();

// After the canonical-host redirects: validating a sign-in cookie resolves the site-scoped DbContext,
// which throws for redirect-source hosts such as en.localhost.
App.UseAuthentication();

// Add headers to prevent this site from being embedded in iframes. A policy already set by a later
// component (such as the sandbox for uploaded SVGs) is kept: replacing it would loosen it.
App.Use(async (Context, Next) =>
{
    Context.Response.OnStarting(() =>
    {
        if (!Context.Response.Headers.ContainsKey(HeaderNames.ContentSecurityPolicy))
        {
            Context.Response.Headers[HeaderNames.ContentSecurityPolicy] = $"frame-ancestors 'none'; frame-src https://www.youtube-nocookie.com https://www.instagram.com {TurnstileOptions.Origin}";
        }
        Context.Response.Headers[HeaderNames.XFrameOptions] = "DENY";
        return Task.CompletedTask;
    });

    await Next();
});

App.UseAuthorization();

App.MapStaticAssets();

if (!Directory.Exists(SiteFilesPath))
{
    Directory.CreateDirectory(SiteFilesPath);
}

// Makes a missing display size of an uploaded image on first request; the static files below then serve it.
App.UseMiddleware<ImageDisplaySizeMiddleware>();

App.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(SiteFilesPath),
    RequestPath = "/sitefiles",
    ContentTypeProvider = ContentTypeProvider,
    // Uploaded files are untrusted: SVGs get a sandboxing CSP so they cannot run script as this origin.
    OnPrepareResponse = UploadedFileResponseHeaders.Apply
});

// Static asset endpoints already negotiate precompressed files. Keep them out of HTML response buffering.
App.UseWhen(Context => Context.GetEndpoint()?.Metadata.GetMetadata<StaticAssetDescriptor>() is null, Pages =>
{
	Pages.UseWhen(Context => HttpMethods.IsGet(Context.Request.Method)
		&& Context.Request.IsHttps && Context.User.Identity?.IsAuthenticated != true
		&& !Context.Request.QueryString.HasValue
		&& !Context.Request.Headers.ContainsKey(HeaderNames.Cookie)
		&& !Context.Request.Headers.ContainsKey(HeaderNames.Authorization)
		&& !Context.Request.Headers.ContainsKey("Datastar-Request"),
		Branch => Branch.UseResponseCompression());

	Pages.UseMiddleware<HtmlPrettifyMiddleware>();
});

App.MapRazorPages().WithStaticAssets();

// Lowest-precedence catch-all: routes unmatched paths into the article page space
// (view, /edit, /history, /talk, /revision, /links, /uses, /languages, 404:). Replaces the old XML catch-all
// rewrite rule; all conventional routes above win automatically.
App.MapDynamicPageRoute<ArticleRouteTransformer>($"{{**{ArticleRouteTransformer.SlugRouteValueName}}}");

App.Run();
