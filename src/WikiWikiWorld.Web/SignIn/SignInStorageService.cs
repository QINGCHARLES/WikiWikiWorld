using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using WikiWikiWorld.Web.Configuration;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Keeps the stored login clients equal to the configuration, before the server accepts requests, and removes expired
/// tokens once a day.
/// </summary>
/// <param name="Services">Creates the scopes that OpenIddict's managers need.</param>
/// <param name="SignIn">The central login settings.</param>
/// <param name="Sites">The wikis, whose addresses the shared client may return visitors to.</param>
/// <param name="Logger">Reports clients without a secret and failed cleanups.</param>
public sealed partial class SignInStorageService(
	IServiceScopeFactory Services,
	IOptions<CentralSignInOptions> SignIn,
	IOptions<SiteConfiguration> Sites,
	ILogger<SignInStorageService> Logger) : BackgroundService
{
	/// <summary>How long expired tokens are kept before removal.</summary>
	private static readonly TimeSpan Retention = TimeSpan.FromDays(14);

	/// <summary>Registers the clients, then starts the daily cleanup.</summary>
	/// <param name="CancellationToken">Cancels startup.</param>
	/// <returns>A task that completes once the clients are stored.</returns>
	/// <remarks>Fails when <c>AddCentralSignIn.sql</c> has not been applied, which stops the application from starting.</remarks>
	public override async Task StartAsync(CancellationToken CancellationToken)
	{
		await RegisterClientsAsync(CancellationToken);
		await base.StartAsync(CancellationToken);
	}

	/// <summary>Removes expired tokens and unused authorizations, now and then daily.</summary>
	/// <param name="StoppingToken">Signals shutdown.</param>
	/// <returns>A task that runs until shutdown.</returns>
	protected override async Task ExecuteAsync(CancellationToken StoppingToken)
	{
		using PeriodicTimer Timer = new(TimeSpan.FromDays(1));
		do
		{
			try
			{
				await using AsyncServiceScope Scope = Services.CreateAsyncScope();
				DateTimeOffset Threshold = DateTimeOffset.UtcNow - Retention;
				await Scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(Threshold, StoppingToken);
				await Scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>().PruneAsync(Threshold, StoppingToken);
			}
			catch (Exception Error) when (Error is not OperationCanceledException)
			{
				LogPruneFailed(Logger, Error);
			}
		}
		while (await Timer.WaitForNextTickAsync(StoppingToken));
	}

	/// <summary>Creates or updates every configured client.</summary>
	/// <param name="CancellationToken">Cancels the database work.</param>
	/// <returns>A task that completes when the clients match the configuration.</returns>
	private async Task RegisterClientsAsync(CancellationToken CancellationToken)
	{
		await using AsyncServiceScope Scope = Services.CreateAsyncScope();
		IOpenIddictApplicationManager Applications = Scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

		string Port = SignIn.Value.GetAuthorityUri().IsDefaultPort ? string.Empty : $":{SignIn.Value.GetAuthorityUri().Port}";
		OpenIddictApplicationDescriptor Wikis = Describe(SignInDefaults.WikiClientId, "WikiWikiWorld wikis", Secret: null,
			Sites.Value.Sites.SelectMany(s => s.Domains).Select(d => new Uri($"https://{d}{Port}")));
		await UpsertAsync(Applications, Wikis, CancellationToken);

		IOpenIddictScopeManager ScopeManager = Scope.ServiceProvider.GetRequiredService<IOpenIddictScopeManager>();
		if (await ScopeManager.FindByNameAsync(SignInDefaults.CatalogueScope, CancellationToken) is null)
			await ScopeManager.CreateAsync(new OpenIddictScopeDescriptor { Name = SignInDefaults.CatalogueScope }, CancellationToken);

		foreach (ExternalSignInClient Client in SignIn.Value.Clients)
		{
			if (string.IsNullOrWhiteSpace(Client.Secret))
			{
				LogNoSecret(Logger, Client.ClientId);
				continue;
			}

			OpenIddictApplicationDescriptor Descriptor = Describe(Client.ClientId, Client.DisplayName, Client.Secret, [new Uri(Client.BaseUrl)]);
			if (Client.MayReadCatalogueAccess)
				Descriptor.Permissions.Add(Permissions.Prefixes.Scope + SignInDefaults.CatalogueScope);

			// The client keeps this token to ask for the account's current access; see ConnectController.UserInfoAsync.
			Descriptor.SetAccessTokenLifetime(TimeSpan.FromHours(8));
			await UpsertAsync(Applications, Descriptor, CancellationToken);
		}
	}

	/// <summary>Describes a trusted client that uses the authorization-code flow with PKCE.</summary>
	/// <param name="ClientId">The client identifier.</param>
	/// <param name="DisplayName">The name shown to operators.</param>
	/// <param name="Secret">The client secret, or <see langword="null"/> for a public client protected by PKCE alone.</param>
	/// <param name="Origins">The addresses the client runs at.</param>
	/// <returns>The client descriptor.</returns>
	private static OpenIddictApplicationDescriptor Describe(string ClientId, string DisplayName, string? Secret, IEnumerable<Uri> Origins)
	{
		OpenIddictApplicationDescriptor Descriptor = new()
		{
			ClientId = ClientId,
			ClientSecret = Secret,
			ClientType = Secret is null ? ClientTypes.Public : ClientTypes.Confidential,
			ConsentType = ConsentTypes.Implicit,
			DisplayName = DisplayName,
			Permissions =
			{
				Permissions.Endpoints.Authorization,
				Permissions.Endpoints.Token,
				Permissions.Endpoints.EndSession,
				Permissions.GrantTypes.AuthorizationCode,
				Permissions.ResponseTypes.Code,
				Permissions.Scopes.Profile,
			},
			Requirements = { Requirements.Features.ProofKeyForCodeExchange },
		};
		foreach (Uri Origin in Origins)
		{
			Descriptor.RedirectUris.Add(new Uri(Origin, SignInDefaults.CallbackPath));
			Descriptor.PostLogoutRedirectUris.Add(new Uri(Origin, SignInDefaults.SignedOutCallbackPath));
		}

		return Descriptor;
	}

	/// <summary>Stores a client, replacing what is stored under the same identifier.</summary>
	/// <param name="Applications">OpenIddict's client manager.</param>
	/// <param name="Descriptor">The client.</param>
	/// <param name="CancellationToken">Cancels the database work.</param>
	/// <returns>A task that completes when the client is stored.</returns>
	private static async Task UpsertAsync(IOpenIddictApplicationManager Applications, OpenIddictApplicationDescriptor Descriptor, CancellationToken CancellationToken)
	{
		object? Existing = await Applications.FindByClientIdAsync(Descriptor.ClientId!, CancellationToken);
		if (Existing is null)
			await Applications.CreateAsync(Descriptor, CancellationToken);
		else
			await Applications.UpdateAsync(Existing, Descriptor, CancellationToken);
	}

	/// <summary>Reports a configured client that cannot be used because it has no secret.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="ClientId">The client identifier.</param>
	[LoggerMessage(EventId = 7101, Level = LogLevel.Warning, Message = "Central login client {ClientId} has no secret and was not registered.")]
	private static partial void LogNoSecret(ILogger Logger, string ClientId);

	/// <summary>Reports a failed cleanup; the next one runs a day later.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Error">What went wrong.</param>
	[LoggerMessage(EventId = 7102, Level = LogLevel.Error, Message = "Removing expired login tokens failed.")]
	private static partial void LogPruneFailed(ILogger Logger, Exception Error);
}
