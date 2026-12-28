using Microsoft.AspNetCore.Authentication.JwtBearer;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.AspNetCore.Authentication;

WebApplicationBuilder Builder = WebApplication.CreateBuilder(args);
Builder.Logging.ClearProviders();
Builder.Logging.AddConsole().SetMinimumLevel(LogLevel.Warning);
Builder.Services.AddMcpServer().WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
	.WithTools(new PublishingTools());
string? Issuer = Builder.Configuration["Publisher:Issuer"];
string Route = "/mcp";
if (Issuer is not null)
{
	string Resource = Required("Publisher:Resource");
	string Subject = Required("Publisher:Subject");
	string Client = Required("Publisher:ClientId");
	Builder.Services.AddAuthentication(McpAuthenticationDefaults.AuthenticationScheme)
		.AddMcp(o =>
		{
			o.ForwardAuthenticate = JwtBearerDefaults.AuthenticationScheme;
			o.ResourceMetadata = new()
			{
				Resource = Resource,
				AuthorizationServers = [Issuer],
				ScopesSupported = ["magazedia.dev"]
			};
		})
		.AddJwtBearer(o =>
		{
			o.Authority = Issuer;
			o.Audience = Resource;
			o.MapInboundClaims = false;
			o.TokenValidationParameters.ValidIssuer = Issuer;
			o.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
		});
	Builder.Services.AddAuthorizationBuilder().AddPolicy("Editor", p => p.RequireAuthenticatedUser()
		.RequireClaim("sub", Subject).RequireClaim("client_id", Client)
		.RequireAssertion(c => c.User.FindAll("scope").Any(x => x.Value.Split(' ').Contains("magazedia.dev"))));
}
else
{
	// Only explicitly provisioned, temporary development connections may use a private route.
	string Key = Required("Publisher:DevelopmentKey");
	if (Key.Length != 64 || !Key.All(char.IsAsciiHexDigit))
	{
		throw new InvalidOperationException("Expected a 32-byte random development key encoded as hex.");
	}
	Route = $"/{Key}/mcp";
}

WebApplication App = Builder.Build();
if (Issuer is not null)
{
	App.UseAuthentication();
	App.UseAuthorization();
	App.MapMcp(Route).RequireAuthorization("Editor");
}
else
{
	App.MapMcp(Route);
}
await App.RunAsync("http://127.0.0.1:5199");

/// <summary>Fail before binding a socket when the selected authorization mode is incomplete.</summary>
/// <param name="Name">Configuration key to require.</param>
/// <returns>A nonempty setting.</returns>
string Required(string Name) => !string.IsNullOrWhiteSpace(Builder.Configuration[Name])
	? Builder.Configuration[Name]!
	: throw new InvalidOperationException($"Missing {Name}.");
