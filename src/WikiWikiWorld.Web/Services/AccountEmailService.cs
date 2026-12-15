using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Services;

/// <summary>What happened to a request for a verification or reset email.</summary>
public enum EmailSendStatus
{
	/// <summary>The email was sent (or written to a file in development).</summary>
	Sent,

	/// <summary>The account asked for the same kind of email moments ago; nothing was sent.</summary>
	CoolingDown,

	/// <summary>The address has had its hourly or daily share of account emails; nothing was sent.</summary>
	RecipientCapped,

	/// <summary>The email could not be delivered. The new link and code were still recorded.</summary>
	DeliveryFailed,
}

/// <summary>An entered code matched an email that is still usable.</summary>
/// <param name="Verification">The tracked row, not yet consumed.</param>
public sealed record class CodeAccepted(EmailVerification Verification);

/// <summary>An entered code was not accepted.</summary>
/// <param name="Reason">Why.</param>
public sealed record class CodeRejected(CodeRejectionReason Reason);

/// <summary>The result of checking an entered code.</summary>
public union CodeCheckResult(CodeAccepted, CodeRejected);

/// <summary>
/// Sends and checks the emails that prove control of an address: verification for new accounts and password
/// reset. Each email carries a link and a six-digit code; either works once. Only hashes are stored, in
/// <see cref="WikiWikiWorldDbContext.EmailVerifications"/>.
/// </summary>
/// <param name="Db">The database context.</param>
/// <param name="UserManager">Normalizes addresses the way Identity does.</param>
/// <param name="EmailService">Delivers the messages.</param>
/// <param name="Options">The email settings: caps and cooldown.</param>
/// <remarks>
/// A link's GET never consumes anything, because mail scanners open links before people do: the page behind it
/// shows a form, and the form's POST consumes the email. Sending a new email of a kind voids the account's earlier
/// ones of that kind. Five wrong codes void an email.
/// </remarks>
public sealed class AccountEmailService(
	WikiWikiWorldDbContext Db,
	UserManager<User> UserManager,
	TransactionalEmailService EmailService,
	IOptions<EmailOptions> Options)
{
	/// <summary>Wrong codes allowed per email before it stops working.</summary>
	public const int MaxCodeAttempts = 5;

	/// <summary>How long the code in an email works.</summary>
	public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);

	private readonly EmailOptions Settings = Options.Value;

	/// <summary>Returns how long the link in an email of the given kind works.</summary>
	/// <param name="Purpose">The kind of email.</param>
	/// <returns>24 hours for verification, 1 hour for password reset.</returns>
	public static TimeSpan LinkLifetime(EmailVerificationPurpose Purpose) => Purpose switch
	{
		EmailVerificationPurpose.Verify => TimeSpan.FromHours(24),
		EmailVerificationPurpose.Reset => TimeSpan.FromHours(1),
		_ => throw new ArgumentOutOfRangeException(nameof(Purpose)),
	};

	/// <summary>
	/// Creates a new link and code for the account's current address, voids its earlier ones of the same kind, and
	/// emails them, unless the account is cooling down or the address has reached its caps.
	/// </summary>
	/// <param name="Account">The account; its <c>Email</c> is the recipient.</param>
	/// <param name="Purpose">The kind of email.</param>
	/// <param name="SiteName">The site's name, for the sender and the text.</param>
	/// <param name="BuildLink">Turns the link token into the absolute URL of the page that takes it.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <param name="SkipCooldown">
	/// <see langword="true"/> when the account has just corrected its address, so the first email to the new address
	/// is not held back by one sent moments ago to the old one. The per-address caps still apply.
	/// </param>
	/// <returns>What happened.</returns>
	public async Task<EmailSendStatus> SendAsync(User Account, EmailVerificationPurpose Purpose, string SiteName,
		Func<string, string> BuildLink, CancellationToken CancellationToken, bool SkipCooldown = false)
	{
		ArgumentNullException.ThrowIfNull(Account);
		ArgumentException.ThrowIfNullOrWhiteSpace(Account.Email);

		string NormalizedEmail = UserManager.NormalizeEmail(Account.Email);
		DateTimeOffset Now = DateTimeOffset.UtcNow;

		DateTimeOffset CooldownStart = Now.AddSeconds(-Settings.ResendCooldownSeconds);
		if (!SkipCooldown && await Db.EmailVerifications.AnyAsync(v => v.UserId == Account.Id && v.Purpose == Purpose && v.DateCreated > CooldownStart, CancellationToken))
			return EmailSendStatus.CoolingDown;

		DateTimeOffset HourStart = Now.AddHours(-1);
		DateTimeOffset DayStart = Now.AddDays(-1);
		int SentToday = await Db.EmailVerifications.CountAsync(v => v.NormalizedEmail == NormalizedEmail && v.DateCreated > DayStart, CancellationToken);
		int SentThisHour = await Db.EmailVerifications.CountAsync(v => v.NormalizedEmail == NormalizedEmail && v.DateCreated > HourStart, CancellationToken);
		if (SentToday >= Settings.MaxPerRecipientPerDay || SentThisHour >= Settings.MaxPerRecipientPerHour)
			return EmailSendStatus.RecipientCapped;

		await Db.EmailVerifications
			.Where(v => v.UserId == Account.Id && v.Purpose == Purpose && v.DateConsumed == null)
			.ExecuteUpdateAsync(Setters => Setters.SetProperty(v => v.DateConsumed, Now), CancellationToken);

		string LinkToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
		string Code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
		string CodeSalt = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

		Db.EmailVerifications.Add(new EmailVerification
		{
			UserId = Account.Id,
			Purpose = Purpose,
			NormalizedEmail = NormalizedEmail,
			LinkTokenHash = HashLinkToken(LinkToken),
			CodeHash = HashCode(CodeSalt, Code),
			CodeSalt = CodeSalt,
			DateCreated = Now,
			DateLinkExpires = Now + LinkLifetime(Purpose),
			DateCodeExpires = Now + CodeLifetime,
		});
		await Db.SaveChangesAsync(CancellationToken);

		OutgoingEmail Message = Compose(Account, Purpose, SiteName, BuildLink(LinkToken), Code);
		return await EmailService.SendAsync(Message, CancellationToken) ? EmailSendStatus.Sent : EmailSendStatus.DeliveryFailed;
	}

	/// <summary>
	/// Finds the usable email a link token belongs to: not consumed, link not expired, and the account still has the
	/// address it was sent to. Nothing is changed.
	/// </summary>
	/// <param name="LinkToken">The token from the link.</param>
	/// <param name="Purpose">The kind of email the page expects.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The tracked row, or <see langword="null"/> if the link does not work.</returns>
	public async Task<EmailVerification?> FindByLinkTokenAsync(string? LinkToken, EmailVerificationPurpose Purpose, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(LinkToken) || LinkToken.Length > 100)
			return null;

		string Hash = HashLinkToken(LinkToken);
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		return await Usable(Purpose)
			.Where(v => v.LinkTokenHash == Hash && v.DateLinkExpires > Now)
			.FirstOrDefaultAsync(CancellationToken);
	}

	/// <summary>
	/// Finds a usable email by its identifier, for a page reached after its code was accepted.
	/// </summary>
	/// <param name="VerificationId">The row identifier from the code ticket.</param>
	/// <param name="UserId">The account the ticket was issued for.</param>
	/// <param name="Purpose">The kind of email.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The tracked row, or <see langword="null"/> if it has been used, voided, or the address changed.</returns>
	public Task<EmailVerification?> FindByIdAsync(int VerificationId, Guid UserId, EmailVerificationPurpose Purpose, CancellationToken CancellationToken) =>
		Usable(Purpose).Where(v => v.Id == VerificationId && v.UserId == UserId).FirstOrDefaultAsync(CancellationToken);

	/// <summary>
	/// Checks a code against the account's newest usable email of the given kind. A wrong code counts against that
	/// email, and the last allowed wrong code voids it. A right code is not consumed here.
	/// </summary>
	/// <param name="UserId">The account.</param>
	/// <param name="Purpose">The kind of email.</param>
	/// <param name="Code">The code as typed; spaces and dashes are ignored.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The accepted email, or why the code was refused.</returns>
	public async Task<CodeCheckResult> CheckCodeAsync(Guid UserId, EmailVerificationPurpose Purpose, string? Code, CancellationToken CancellationToken)
	{
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		EmailVerification? Verification = await Usable(Purpose)
			.Where(v => v.UserId == UserId && v.DateCodeExpires > Now)
			.OrderByDescending(v => v.Id)
			.FirstOrDefaultAsync(CancellationToken);
		if (Verification is null)
			return new CodeRejected(CodeRejectionReason.NoneWaiting);

		string Typed = new([.. (Code ?? string.Empty).Where(char.IsAsciiDigit)]);
		byte[] Expected = Encoding.ASCII.GetBytes(Verification.CodeHash);
		byte[] Actual = Encoding.ASCII.GetBytes(HashCode(Verification.CodeSalt, Typed));
		if (Typed.Length == 6 && CryptographicOperations.FixedTimeEquals(Expected, Actual))
			return new CodeAccepted(Verification);

		Verification.FailedCodeAttempts++;
		bool Exhausted = Verification.FailedCodeAttempts >= MaxCodeAttempts;
		if (Exhausted)
			Verification.DateConsumed = Now;
		await Db.SaveChangesAsync(CancellationToken);
		return new CodeRejected(Exhausted ? CodeRejectionReason.TooManyAttempts : CodeRejectionReason.WrongCode);
	}

	/// <summary>Marks an email used, so neither its link nor its code works again.</summary>
	/// <param name="Verification">A row returned by this service.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the change is saved.</returns>
	public async Task ConsumeAsync(EmailVerification Verification, CancellationToken CancellationToken)
	{
		Verification.DateConsumed = DateTimeOffset.UtcNow;
		await Db.SaveChangesAsync(CancellationToken);
	}

	/// <summary>
	/// Tells the account's address that its password was just changed. Not capped: it follows a reset the person
	/// proved they could make.
	/// </summary>
	/// <param name="Account">The account.</param>
	/// <param name="SiteName">The site's name.</param>
	/// <param name="ForgotPasswordUrl">The absolute URL of the forgot-password page, for someone who didn't do it.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the message has been handed over.</returns>
	public async Task SendPasswordChangedNoticeAsync(User Account, string SiteName, string ForgotPasswordUrl, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(Account.Email))
			return;

		string Subject = SharedResource.Format("Your {0} password was changed", SiteName);
		string[] Paragraphs =
		[
			SharedResource.Format("The password for your {0} account ({1}) was just changed, and every other device was signed out.", SiteName, Account.UserName),
			SharedResource.Text("If this wasn't you, reset your password now:"),
		];
		await EmailService.SendAsync(Build(Account.Email, SiteName, Subject, Paragraphs, ForgotPasswordUrl, Code: null, Footer: null), CancellationToken);
	}

	/// <summary>Usable emails of one kind: not consumed, and sent to the address the account still has.</summary>
	/// <param name="Purpose">The kind of email.</param>
	/// <returns>The query.</returns>
	private IQueryable<EmailVerification> Usable(EmailVerificationPurpose Purpose) =>
		Db.EmailVerifications.Where(v => v.Purpose == Purpose && v.DateConsumed == null
			&& Db.Users.Any(u => u.Id == v.UserId && u.NormalizedEmail == v.NormalizedEmail));

	/// <summary>Writes the localized verification or reset email.</summary>
	/// <param name="Account">The recipient account.</param>
	/// <param name="Purpose">The kind of email.</param>
	/// <param name="SiteName">The site's name.</param>
	/// <param name="Link">The absolute link.</param>
	/// <param name="Code">The six-digit code.</param>
	/// <returns>The message.</returns>
	private static OutgoingEmail Compose(User Account, EmailVerificationPurpose Purpose, string SiteName, string Link, string Code)
	{
		string To = Account.Email ?? throw new InvalidOperationException("The account has no email address.");
		return Purpose switch
		{
			EmailVerificationPurpose.Verify => Build(To, SiteName,
				SharedResource.Format("Confirm your email address for {0}", SiteName),
				[
					SharedResource.Format("Hello {0},", Account.UserName),
					SharedResource.Format("To finish creating your {0} account, open this link:", SiteName),
				],
				Link, Code,
				[
					SharedResource.Text("The link works for 24 hours and the code for 15 minutes."),
					SharedResource.Text("If you didn't create this account, ignore this email and it won't be activated."),
				]),
			EmailVerificationPurpose.Reset => Build(To, SiteName,
				SharedResource.Format("Reset your {0} password", SiteName),
				[
					SharedResource.Format("Someone asked to reset the password for your {0} account ({1}).", SiteName, Account.UserName),
					SharedResource.Text("To choose a new password, open this link:"),
				],
				Link, Code,
				[
					SharedResource.Text("The code works only in the browser where you asked for the reset."),
					SharedResource.Text("The link works for 1 hour and the code for 15 minutes."),
					SharedResource.Text("If you didn't ask, ignore this email. Your password hasn't changed."),
				]),
			_ => throw new ArgumentOutOfRangeException(nameof(Purpose)),
		};
	}

	/// <summary>
	/// Lays out an account email as plain text and as simple HTML: the opening paragraphs, the link, the code if
	/// there is one, then the closing paragraphs.
	/// </summary>
	/// <param name="To">The recipient's address.</param>
	/// <param name="SiteName">The site's name, used as the sender name and signature.</param>
	/// <param name="Subject">The subject line.</param>
	/// <param name="Opening">Paragraphs before the link.</param>
	/// <param name="Link">The absolute link.</param>
	/// <param name="Code">The code, or <see langword="null"/> for a notice.</param>
	/// <param name="Footer">Paragraphs after the link and code, if any.</param>
	/// <returns>The message.</returns>
	private static OutgoingEmail Build(string To, string SiteName, string Subject, string[] Opening, string Link, string? Code, string[]? Footer)
	{
		string CodeLine = Code is null ? string.Empty : SharedResource.Text("Or enter this code:");
		string Direction = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "rtl" : "ltr";

		StringBuilder Text = new();
		StringBuilder Html = new();
		Html.Append(CultureInfo.InvariantCulture, $"<!DOCTYPE html><html lang=\"{WebUtility.HtmlEncode(CultureInfo.CurrentUICulture.Name)}\" dir=\"{Direction}\"><body style=\"font-family: sans-serif; line-height: 1.5;\">");

		foreach (string Paragraph in Opening)
		{
			Text.Append(Paragraph).Append("\n\n");
			Html.Append("<p>").Append(WebUtility.HtmlEncode(Paragraph)).Append("</p>");
		}

		Text.Append(Link).Append("\n\n");
		Html.Append("<p><a href=\"").Append(WebUtility.HtmlEncode(Link)).Append("\">").Append(WebUtility.HtmlEncode(Link)).Append("</a></p>");

		if (Code is not null)
		{
			Text.Append(CodeLine).Append("\n\n    ").Append(Code).Append("\n\n");
			Html.Append("<p>").Append(WebUtility.HtmlEncode(CodeLine)).Append("</p>")
				.Append("<p style=\"font-size: 1.75em; font-weight: bold; letter-spacing: 0.2em;\" dir=\"ltr\">").Append(Code).Append("</p>");
		}

		foreach (string Paragraph in Footer ?? [])
		{
			Text.Append(Paragraph).Append("\n\n");
			Html.Append("<p>").Append(WebUtility.HtmlEncode(Paragraph)).Append("</p>");
		}

		Text.Append("— ").Append(SiteName).Append('\n');
		Html.Append("<p>— ").Append(WebUtility.HtmlEncode(SiteName)).Append("</p></body></html>");
		return new OutgoingEmail(To, SiteName, Subject, Text.ToString(), Html.ToString());
	}

	/// <summary>Hashes a link token for storage.</summary>
	/// <param name="LinkToken">The token.</param>
	/// <returns>The lowercase hex SHA-256 of the token.</returns>
	private static string HashLinkToken(string LinkToken) =>
		Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(LinkToken)));

	/// <summary>Hashes a code with its row's salt for storage and comparison.</summary>
	/// <param name="Salt">The row's salt, as hex.</param>
	/// <param name="Code">The code.</param>
	/// <returns>The lowercase hex SHA-256 of the salt followed by the code.</returns>
	private static string HashCode(string Salt, string Code) =>
		Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Salt + Code)));
}
