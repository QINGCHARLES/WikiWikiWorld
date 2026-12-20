using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Runs the real Identity store and verification queries against isolated SQLite, capturing all HTTP locally.</summary>
public sealed class EmailVerificationTests : IAsyncLifetime, ISiteContextService
{
	private const EmailVerificationPurpose Verify = EmailVerificationPurpose.Verify;
	private readonly SqliteConnection Connection = new("Data Source=:memory:");
	private readonly Capture Mail = new();
	private readonly EmailSite Sender = new() { FromAddress = "accounts@example.org", ApiKey = "Zoho-enczapikey test-key" };
	private readonly User Account = new() { Email = "reader@example.org", UserName = "Reader", DateCreated = DateTimeOffset.UtcNow };
	private ServiceProvider Provider = null!;
	private WikiWikiWorldDbContext Db = null!;
	private UserManager<User> Users = null!;
	private AccountEmailService Service = null!;
	private int SiteId = 1;

	/// <inheritdoc/>
	public int? GetCurrentSiteId() => SiteId;

	/// <inheritdoc/>
	public string GetCurrentCulture() => "en";

	/// <inheritdoc/>
	public async Task InitializeAsync()
	{
		await Connection.OpenAsync();
		ServiceCollection Services = new();
		Services.AddLogging();
		Services.AddDbContext<WikiWikiWorldDbContext>(Options => Options.UseSqlite(Connection, Sqlite =>
			Sqlite.ExecutionStrategy(Dependencies => new SqliteRetryExecutionStrategy(Dependencies))));
		Services.AddIdentity<User, Role>(Options =>
		{
			Options.User.RequireUniqueEmail = true;
			Options.SignIn.RequireConfirmedEmail = true;
		}).AddEntityFrameworkStores<WikiWikiWorldDbContext>();
		Provider = Services.BuildServiceProvider();
		Db = Provider.GetRequiredService<WikiWikiWorldDbContext>();
		Users = Provider.GetRequiredService<UserManager<User>>();
		await RunAsync("Create");
		Assert.True((await Users.CreateAsync(Account, "Example!42")).Succeeded);
		IOptions<EmailOptions> Settings = Options.Create(new EmailOptions
		{
			Delivery = EmailDelivery.Zoho,
			Sites = { [1] = Sender },
		});
		TransactionalEmailService Transport = new(Settings, Mail, "", NullLogger<TransactionalEmailService>.Instance);
		Service = new(Db, Users, Transport, this, Settings);
	}

	/// <inheritdoc/>
	public async Task DisposeAsync()
	{
		await Provider.DisposeAsync();
		await Connection.DisposeAsync();
		Mail.Dispose();
	}

	/// <summary>Runs a shipped schema or verification script on the disposable connection.</summary>
	/// <param name="Name">Script without extension.</param>
	/// <returns>The first assertion value, when present.</returns>
	private async Task<object?> RunAsync(string Name)
	{
		using SqliteCommand Command = Connection.CreateCommand();
		Command.CommandText = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "SqliteScripts", Name + ".sql"));
		return await Command.ExecuteScalarAsync();
	}

	/// <summary>Issues one challenge and constructs its link as a registration page would.</summary>
	/// <returns>Delivery outcome from the real sender.</returns>
	private Task<EmailSendStatus> SendAsync() =>
		Service.SendAsync(Account, Verify, "Example", Token => "https://en.example.org/confirm-email:#token=" + Token, default);

	/// <summary>Both paths reach one guarded update. Repeated scanner reads never consume the link.</summary>
	/// <param name="ByCode">Use the code ticket instead of the link to finish.</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task EitherMethodConfirmsOnce(bool ByCode)
	{
		SignInManager<User> Login = Provider.GetRequiredService<SignInManager<User>>();
		Assert.False(await Login.CanSignInAsync(Account));
		Assert.Equal(EmailSendStatus.Sent, await SendAsync());
		Assert.Equal(1, Mail.Count);
		Assert.Matches("^[0-9]{6}$", Mail.Code);
		Assert.Equal(43, Mail.Token.Length);
		Db.ChangeTracker.Clear();
		EmailVerification Link = Assert.IsType<EmailVerification>(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
		Assert.NotNull(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
		Assert.Equal(TimeSpan.FromMinutes(15), Link.DateLinkExpires - Link.DateCreated);
		Assert.Equal(Link.DateCodeExpires, Link.DateLinkExpires);
		Assert.NotEqual(Mail.Code, Link.CodeHash);
		Assert.NotEqual(Mail.Token, Link.LinkTokenHash);
		Assert.Null(await Service.FindByLinkTokenAsync("invalid", Verify, default));
		Assert.Null(await Service.FindByLinkTokenAsync(Mail.Token, EmailVerificationPurpose.Reset, default));
		EmailVerification Selected = Link;
		if (ByCode)
		{
			CodeCheckResult Check = await Service.CheckCodeAsync(Account.Id, Verify, Mail.Code, default);
			Assert.True(Check is CodeAccepted);
			Selected = Assert.IsType<EmailVerification>(await Service.FindByIdAsync(Link.Id, Account.Id, Verify, default));
		}

		User Stale = await Db.Users.AsNoTracking().SingleAsync();
		Assert.True(await Service.ConfirmAsync(Selected, await Db.Users.SingleAsync(), default));
		Assert.False(await Service.ConfirmAsync(Link, Stale, default));
		Assert.True(await Login.CanSignInAsync(await Db.Users.AsNoTracking().SingleAsync()));
		Assert.Null(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
		Assert.True(await Service.CheckCodeAsync(Account.Id, Verify, Mail.Code, default) is CodeRejected);
	}

	/// <summary>A valid code ticket and an already-open link both expire before the final form is posted.</summary>
	[Fact]
	public async Task ExpiryIsCheckedAgainAfterCaptcha()
	{
		await SendAsync();
		EmailVerification Row = await Db.EmailVerifications.SingleAsync();
		DateTimeOffset Past = DateTimeOffset.UtcNow.AddSeconds(-1);
		await Db.EmailVerifications.ExecuteUpdateAsync(u => u.SetProperty(v => v.DateLinkExpires, Past).SetProperty(v => v.DateCodeExpires, Past));
		Assert.Null(await Service.FindByIdAsync(Row.Id, Account.Id, Verify, default));
		Assert.Null(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
		Assert.True(await Service.CheckCodeAsync(Account.Id, Verify, Mail.Code, default) is CodeRejected);
		Assert.False(await Service.ConfirmAsync(Row, Account, default));
	}

	/// <summary>The fifth mistake voids both choices even if a valid link was already opened.</summary>
	[Fact]
	public async Task FiveWrongAttemptsInvalidateTheIssuance()
	{
		await SendAsync();
		string Wrong = Mail.Code == "000000" ? "000001" : "000000";
		for (int i = 0; i < 5; i++)
		{
			Assert.NotNull(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
			Assert.True(await Service.CheckCodeAsync(Account.Id, Verify, Wrong, default) is CodeRejected);
		}
		Assert.Equal(5, (await Db.EmailVerifications.AsNoTracking().SingleAsync()).FailedCodeAttempts);
		Assert.Null(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
		Assert.True(await Service.CheckCodeAsync(Account.Id, Verify, Mail.Code, default) is CodeRejected);
	}

	/// <summary>A failed request isn't retried. The same account can resend after cooldown up to the hourly cap.</summary>
	[Fact]
	public async Task DeliveryRecoveryReplacesCredentials()
	{
		Mail.Status = HttpStatusCode.ServiceUnavailable;
		Assert.Equal(EmailSendStatus.DeliveryFailed, await SendAsync());
		string Old = Mail.Token;
		EmailVerification Previous = await Db.EmailVerifications.SingleAsync();
		Assert.Equal(EmailSendStatus.CoolingDown, await SendAsync());
		Assert.Equal(1, Mail.Count);
		Mail.Status = HttpStatusCode.Accepted;
		Sender.ApiKey = "test-key";
		for (int i = 0; i < 3; i++)
		{
			DateTimeOffset Earlier = DateTimeOffset.UtcNow.AddSeconds(-61);
			await Db.EmailVerifications.ExecuteUpdateAsync(u => u.SetProperty(v => v.DateCreated, Earlier));
			Assert.Equal(i == 2 ? EmailSendStatus.RecipientCapped : EmailSendStatus.Sent, await SendAsync());
		}
		Assert.Equal(3, Mail.Count);
		Assert.Single(await Db.Users.ToListAsync());
		Assert.Null(await Service.FindByLinkTokenAsync(Old, Verify, default));
		Assert.False(await Service.ConfirmAsync(Previous, Account, default));
		Assert.NotNull(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
	}

	/// <summary>Address changes revoke proofs and a site without an Agent cannot borrow the first site's key.</summary>
	[Fact]
	public async Task CorrectionAndSiteIsolation()
	{
		await SendAsync();
		Assert.True((await Users.SetEmailAsync(Account, "correct@example.org")).Succeeded);
		Assert.Null(await Service.FindByLinkTokenAsync(Mail.Token, Verify, default));
		Assert.True(await Service.CheckCodeAsync(Account.Id, Verify, Mail.Code, default) is CodeRejected);
		SiteId = 4;
		Assert.False(Service.CanSend);
		Assert.Equal(EmailSendStatus.DeliveryFailed, await SendAsync());
		Assert.Equal(1, Mail.Count);
	}

	/// <summary>Reconstructs the earlier schema and checks that the release scripts preserve credentials and access.</summary>
	[Fact]
	public async Task ExistingAccountKeepsPasswordAndStamp()
	{
		await Db.Database.ExecuteSqlRawAsync("DROP TABLE EmailVerifications; ALTER TABLE Users DROP COLUMN DateHumanChecked;");
		Assert.Equal(1L, await RunAsync("CheckEmailVerificationsBefore"));
		await RunAsync("AddEmailVerifications");
		Assert.Equal(1L, await RunAsync("VerifyEmailVerifications"));
		await RunAsync("MarkExistingAccountsVerified");
		Assert.Equal(1L, await RunAsync("VerifyExistingAccountsVerified"));
		Db.ChangeTracker.Clear();
		User Legacy = await Db.Users.SingleAsync();
		Assert.Equal(Account.SecurityStamp, Legacy.SecurityStamp);
		Assert.True(await Provider.GetRequiredService<SignInManager<User>>().CanSignInAsync(Legacy));
		Assert.True(await Users.CheckPasswordAsync(Legacy, "Example!42"));
	}

	/// <summary>Validates the actual Zoho JSON and extracts credentials without contacting any provider.</summary>
	private sealed class Capture : HttpMessageHandler, IHttpClientFactory
	{
		internal int Count;
		internal string Token = "";
		internal string Code = "";
		internal HttpStatusCode Status = HttpStatusCode.Accepted;

		/// <inheritdoc/>
		public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

		/// <inheritdoc/>
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Count++;
			Assert.Equal(HttpMethod.Post, request.Method);
			Assert.Equal("https://cpaas.zoho.com/v1.1/email", request.RequestUri?.AbsoluteUri);
			Assert.Equal("Zoho-enczapikey test-key", request.Headers.Authorization?.ToString());
			using JsonDocument Document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
			JsonElement Body = Document.RootElement;
			Assert.Equal("accounts@example.org", Body.GetProperty("from").GetProperty("address").GetString());
			Assert.Equal("Example", Body.GetProperty("from").GetProperty("name").GetString());
			Assert.Equal("reader@example.org", Body.GetProperty("to")[0].GetProperty("email_address").GetProperty("address").GetString());
			Assert.False(Body.GetProperty("track_clicks").GetBoolean());
			Assert.False(Body.GetProperty("track_opens").GetBoolean());
			string[] Lines = Body.GetProperty("textbody").GetString()!.Split('\n');
			string Link = Lines.Single(l => l.StartsWith("https://", StringComparison.Ordinal));
			Token = Link.Split('=')[1];
			Code = Lines.Single(l => l.Length == 6 && l.All(char.IsAsciiDigit));
			string Html = Body.GetProperty("htmlbody").GetString()!;
			Assert.Contains(Link, Html);
			Assert.Contains(Code, Html);
			return new(Status);
		}
	}
}
