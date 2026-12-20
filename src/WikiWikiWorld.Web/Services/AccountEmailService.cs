using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore.Storage;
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
/// <param name="Verification">The matching row, not yet consumed.</param>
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
/// <param name="SiteContext">Selects the sender by the current site ID.</param>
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
	ISiteContextService SiteContext,
	IOptions<EmailOptions> Options)
{
	/// <summary>Wrong codes allowed per email before it stops working.</summary>
	public const int MaxCodeAttempts = 5;

	/// <summary>How long the code in an email works.</summary>
	public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);

	private readonly EmailOptions Settings = Options.Value;

	/// <summary>Never borrow another site's sender when this site hasn't enabled email.</summary>
	private EmailSite? Sender => SiteContext.GetCurrentSiteId() is int Id ? Settings.Sites.GetValueOrDefault(Id) : null;

	/// <summary>Whether registration can offer verification on this site.</summary>
	public bool CanSend => Sender is not null;

	/// <summary>Returns how long the link in an email of the given kind works.</summary>
	/// <param name="Purpose">The kind of email.</param>
	/// <returns>15 minutes for verification, 1 hour for password reset.</returns>
	public static TimeSpan LinkLifetime(EmailVerificationPurpose Purpose) => Purpose switch
	{
		EmailVerificationPurpose.Verify => CodeLifetime,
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

		if (Sender is not EmailSite Site)
			return EmailSendStatus.DeliveryFailed;

		// Serialize the limit checks and replacement on SQLite. Release the writer before calling Zoho.
		string LinkToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
		string Code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
		string CodeSalt = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

		EmailSendStatus Status = await Db.Database.CreateExecutionStrategy().ExecuteAsync(async Token =>
		{
			await using IDbContextTransaction Transaction = await Db.Database.BeginTransactionAsync(Token);
			string NormalizedEmail = UserManager.NormalizeEmail(Account.Email);
			DateTimeOffset Now = DateTimeOffset.UtcNow;

			DateTimeOffset CooldownStart = Now.AddSeconds(-Settings.ResendCooldownSeconds);
			if (!SkipCooldown && await Db.EmailVerifications.AnyAsync(v => v.UserId == Account.Id && v.Purpose == Purpose && v.DateCreated > CooldownStart, Token))
				return EmailSendStatus.CoolingDown;

			DateTimeOffset HourStart = Now.AddHours(-1);
			DateTimeOffset DayStart = Now.AddDays(-1);
			int SentToday = await Db.EmailVerifications.CountAsync(v => v.NormalizedEmail == NormalizedEmail && v.DateCreated > DayStart, Token);
			int SentThisHour = await Db.EmailVerifications.CountAsync(v => v.NormalizedEmail == NormalizedEmail && v.DateCreated > HourStart, Token);
			if (SentToday >= Settings.MaxPerRecipientPerDay || SentThisHour >= Settings.MaxPerRecipientPerHour)
				return EmailSendStatus.RecipientCapped;

			await Db.EmailVerifications
				.Where(v => v.UserId == Account.Id && v.Purpose == Purpose && v.DateConsumed == null)
				.ExecuteUpdateAsync(Setters => Setters.SetProperty(v => v.DateConsumed, Now), Token);

			EmailVerification Issuance = new()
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
			};
			Db.EmailVerifications.Add(Issuance);
			try
			{
				await Db.SaveChangesAsync(Token);
				await Transaction.CommitAsync(Token);
			}
			finally
			{
				Db.Entry(Issuance).State = EntityState.Detached;
			}
			return EmailSendStatus.Sent;
		}, CancellationToken);
		if (Status != EmailSendStatus.Sent)
			return Status;

		OutgoingEmail Message = Compose(Account, Purpose, SiteName, BuildLink(LinkToken), Code, Site.Accent);
		return await EmailService.SendAsync(Site, Message, CancellationToken) ? EmailSendStatus.Sent : EmailSendStatus.DeliveryFailed;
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
	public Task<EmailVerification?> FindByIdAsync(int VerificationId, Guid UserId, EmailVerificationPurpose Purpose, CancellationToken CancellationToken)
	{
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		return Usable(Purpose).Where(v => v.Id == VerificationId && v.UserId == UserId
			&& (v.Purpose == EmailVerificationPurpose.Reset || v.DateCodeExpires > Now))
			.FirstOrDefaultAsync(CancellationToken);
	}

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
		return await Db.Database.CreateExecutionStrategy().ExecuteAsync<CodeCheckResult>(async Token =>
		{
			await using IDbContextTransaction Transaction = await Db.Database.BeginTransactionAsync(Token);
			DateTimeOffset Now = DateTimeOffset.UtcNow;
			EmailVerification? Verification = await Usable(Purpose).AsNoTracking()
				.Where(v => v.UserId == UserId && v.DateCodeExpires > Now)
				.OrderByDescending(v => v.Id)
				.FirstOrDefaultAsync(Token);
			if (Verification is null)
				return new CodeRejected(CodeRejectionReason.NoneWaiting);

			string Typed = (Code ?? string.Empty).Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
			byte[] Expected = Encoding.ASCII.GetBytes(Verification.CodeHash);
			byte[] Actual = Encoding.ASCII.GetBytes(HashCode(Verification.CodeSalt, Typed));
			if (Typed.Length == 6 && Typed.All(char.IsAsciiDigit) && CryptographicOperations.FixedTimeEquals(Expected, Actual))
				return new CodeAccepted(Verification);

			Verification.FailedCodeAttempts++;
			bool Exhausted = Verification.FailedCodeAttempts >= MaxCodeAttempts;
			if (Exhausted)
				Verification.DateConsumed = Now;
			await Db.EmailVerifications.Where(v => v.Id == Verification.Id)
				.ExecuteUpdateAsync(Update => Update.SetProperty(v => v.FailedCodeAttempts, Verification.FailedCodeAttempts)
					.SetProperty(v => v.DateConsumed, Verification.DateConsumed), Token);
			await Transaction.CommitAsync(Token);
			return new CodeRejected(Exhausted ? CodeRejectionReason.TooManyAttempts : CodeRejectionReason.WrongCode);
		}, CancellationToken);
	}

	/// <summary>Claims the current issuance and updates Identity together, rechecking expiry after Turnstile.</summary>
	/// <param name="Verification">The email presented by link or code.</param>
	/// <param name="Account">The pending Identity account.</param>
	/// <param name="CancellationToken">Cancels database work.</param>
	/// <returns>True only for the first successful confirmation.</returns>
	public async Task<bool> ConfirmAsync(EmailVerification Verification, User Account, CancellationToken CancellationToken)
	{
		if (Account.EmailConfirmed || Account.IsDisabled || Account.DateDeleted is not null)
			return false;

		return await Db.Database.CreateExecutionStrategy().ExecuteAsync(async Token =>
		{
			await using IDbContextTransaction Transaction = await Db.Database.BeginTransactionAsync(Token);
			DateTimeOffset Now = DateTimeOffset.UtcNow;
			int Claimed = await Usable(EmailVerificationPurpose.Verify)
				.Where(v => v.Id == Verification.Id && v.UserId == Account.Id && v.DateLinkExpires > Now && v.DateCodeExpires > Now)
				.ExecuteUpdateAsync(Update => Update.SetProperty(v => v.DateConsumed, Now), Token);
			if (Claimed != 1)
				return false;

			await Db.Entry(Account).ReloadAsync(Token);
			if (Account.EmailConfirmed || Account.IsDisabled || Account.DateDeleted is not null)
				return false;

			Account.EmailConfirmed = true;
			Account.DateHumanChecked ??= Now;
			if (!(await UserManager.UpdateAsync(Account)).Succeeded)
				return false;

			await Transaction.CommitAsync(Token);
			return true;
		}, CancellationToken);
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
		if (Sender is not EmailSite Site || string.IsNullOrWhiteSpace(Account.Email))
			return;

		string Subject = SharedResource.Format("Your {0} password was changed", SiteName);
		string[] Paragraphs =
		[
			SharedResource.Format("The password for your {0} account ({1}) was just changed, and every other device was signed out.", SiteName, Account.UserName),
			SharedResource.Text("If this wasn't you, reset your password now:"),
		];
		await EmailService.SendAsync(Site, Build(Account.Email, SiteName, Subject, Paragraphs, ForgotPasswordUrl, Code: null, Footer: null), CancellationToken);
	}

	/// <summary>Usable emails of one kind: not consumed, and sent to the address the account still has.</summary>
	/// <param name="Purpose">The kind of email.</param>
	/// <returns>The query.</returns>
	private IQueryable<EmailVerification> Usable(EmailVerificationPurpose Purpose) =>
		Db.EmailVerifications.Where(v => v.Purpose == Purpose && v.DateConsumed == null
			&& Db.Users.Any(u => u.Id == v.UserId && u.NormalizedEmail == v.NormalizedEmail
				&& (v.Purpose != EmailVerificationPurpose.Verify || !u.EmailConfirmed)));

	/// <summary>Writes the localized verification or reset email.</summary>
	/// <param name="Account">The recipient account.</param>
	/// <param name="Purpose">The kind of email.</param>
	/// <param name="SiteName">The site's name.</param>
	/// <param name="Link">The absolute link.</param>
	/// <param name="Code">The six-digit code.</param>
	/// <param name="Accent">Validated site button color.</param>
	/// <returns>The message.</returns>
	private static OutgoingEmail Compose(User Account, EmailVerificationPurpose Purpose, string SiteName, string Link, string Code, string Accent)
	{
		string To = Account.Email ?? throw new InvalidOperationException("The account has no email address.");
		return Purpose switch
		{
			EmailVerificationPurpose.Verify => Welcome(To, SiteName, Link, Code, Accent),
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

	/// <summary>Renders both alternatives from the same localized copy, without remote assets.</summary>
	/// <param name="To">Destination mailbox.</param>
	/// <param name="SiteName">Display name for this edition.</param>
	/// <param name="Link">Absolute confirmation link.</param>
	/// <param name="Code">Six ASCII digits, including leading zeros.</param>
	/// <param name="Accent">Site button color.</param>
	/// <returns>One multipart welcome message.</returns>
	private static OutgoingEmail Welcome(string To, string SiteName, string Link, string Code, string Accent)
	{
		string Subject = SharedResource.Format("Verify your email address for {0}", SiteName);
		string Title = SharedResource.Format("Welcome to {0}!", SiteName);
		string Intro = SharedResource.Text("Please confirm your email address to finish creating your account.");
		string Action = SharedResource.Text("Verify my email address");
		string Alternative = SharedResource.Text("Or enter this code on the verification page.");
		string Expiry = SharedResource.Text("This link and code expire in 15 minutes.");
		string Ignore = SharedResource.Format("If you didn't create a {0} account, you can safely ignore this email.", SiteName);
		string Help = SharedResource.Text("Have a question? Just reply to this email.");
		string Signature = SharedResource.Format("— The {0} team", SiteName);
		string Text = string.Join("\n\n", Title, Intro, Action, Link, Alternative, Code, Expiry, Ignore, Help, Signature);
		CultureInfo Culture = CultureInfo.CurrentUICulture;
		string Direction = Culture.TextInfo.IsRightToLeft ? "rtl" : "ltr";
		string Html = $"""
			<!doctype html>
			<html lang="{Culture.Name}" dir="{Direction}">
			<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
			<body style="margin:0;background:#f4f5ef;color:#20231c;font:16px/1.55 Arial,sans-serif;padding:24px 12px">
			<div style="margin:auto;max-width:520px;background:white;border-radius:16px;border-top:7px solid {Accent};padding:6%">
			<strong style="font: bold 21px Georgia,serif">{WebUtility.HtmlEncode(SiteName)}</strong>
			<h1 style="font: bold 30px/1.2 Georgia,serif">{WebUtility.HtmlEncode(Title)}</h1>
			<p>{WebUtility.HtmlEncode(Intro)}</p>
			<a href="{WebUtility.HtmlEncode(Link)}" style="display:inline-block;background:{Accent};color:#171a12;padding:14px 22px;border-radius:28px;font-weight:bold;text-decoration:none">{WebUtility.HtmlEncode(Action)}</a>
			<p style="margin-top:28px">{WebUtility.HtmlEncode(Alternative)}</p>
			<div dir="ltr" style="background:#f4f5ef;border-radius:10px;padding:14px;text-align:center;font:bold 30px monospace;letter-spacing:5px">{Code}</div>
			<p><strong>{WebUtility.HtmlEncode(Expiry)}</strong></p>
			<p style="border-top:1px solid #ddd;padding-top:18px;color:#53584e;font-size:14px">{WebUtility.HtmlEncode(Ignore)}</p>
			<p>{WebUtility.HtmlEncode(Help)}<br>{WebUtility.HtmlEncode(Signature)}</p>
			</div></body></html>
			""";
		return new(To, SiteName, Subject, Text, Html);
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
