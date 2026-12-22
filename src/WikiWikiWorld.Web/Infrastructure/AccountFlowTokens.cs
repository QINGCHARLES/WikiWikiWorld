using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>The account a browser is waiting to verify or reset, remembered in an encrypted cookie.</summary>
/// <param name="UserId">The account, or <see langword="null"/> after a reset request that matched no account.</param>
/// <param name="Purpose">What the browser is waiting for.</param>
/// <param name="ReturnUrl">The local address to continue to afterwards, which on the login site completes a login begun at a wiki.</param>
public sealed record class PendingAccount(Guid? UserId, EmailVerificationPurpose Purpose, string? ReturnUrl = null);

/// <summary>Proof that a code was accepted, carried to the next page in its URL.</summary>
/// <param name="VerificationId">The email whose code was accepted.</param>
/// <param name="UserId">The account.</param>
/// <param name="Purpose">What the email was for.</param>
public sealed record class CodeTicket(int VerificationId, Guid UserId, EmailVerificationPurpose Purpose);

/// <summary>
/// Protects the short-lived state of the verification and password-reset flows with Data Protection: the pending
/// account cookie, and the ticket issued when a code is accepted.
/// </summary>
/// <param name="DataProtectionProvider">The application's Data Protection provider.</param>
/// <remarks>
/// The pending cookie is how the code-entry page knows which account to check without asking. For password reset
/// it is also the only way to use a code at all, so a reset code is useless outside the browser that asked for it.
/// </remarks>
public sealed class AccountFlowTokens(IDataProtectionProvider DataProtectionProvider)
{
	/// <summary>The name of the pending account cookie.</summary>
	public const string PendingCookieName = "wiki_account_pending";

	/// <summary>
	/// The longest return address remembered. Protected, it still fits the 4096 bytes browsers allow a cookie. A login waiting
	/// for another site carries that whole request: about 900 characters, or 1700 when the page there has a long encoded title.
	/// </summary>
	private const int MaxReturnUrlLength = 2500;

	/// <summary>How long an accepted code's ticket lasts.</summary>
	public static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(30);

	private readonly ITimeLimitedDataProtector PendingProtector =
		DataProtectionProvider.CreateProtector("WikiWikiWorld.Account.Pending").ToTimeLimitedDataProtector();

	private readonly ITimeLimitedDataProtector TicketProtector =
		DataProtectionProvider.CreateProtector("WikiWikiWorld.Account.CodeTicket").ToTimeLimitedDataProtector();

	/// <summary>Returns how long a browser waits for an email of the given kind: a day to verify, an hour to reset.</summary>
	/// <param name="Purpose">The kind of email.</param>
	/// <returns>The lifetime.</returns>
	public static TimeSpan PendingLifetime(EmailVerificationPurpose Purpose) =>
		Purpose == EmailVerificationPurpose.Reset ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1);

	/// <summary>Remembers the pending account in this browser, replacing any earlier one.</summary>
	/// <param name="Context">The current request.</param>
	/// <param name="Pending">The account and purpose.</param>
	public void SetPending(HttpContext Context, PendingAccount Pending)
	{
		TimeSpan Lifetime = PendingLifetime(Pending.Purpose);
		// An address too long for a cookie is dropped; the visitor then ends on the home page.
		string ReturnUrl = Pending.ReturnUrl is { Length: <= MaxReturnUrlLength } ? Pending.ReturnUrl : string.Empty;
		string Payload = $"{Pending.Purpose}|{Pending.UserId?.ToString("N") ?? string.Empty}|{ReturnUrl}";
		Context.Response.Cookies.Append(PendingCookieName, PendingProtector.Protect(Payload, Lifetime), new CookieOptions
		{
			HttpOnly = true,
			Secure = Context.Request.IsHttps,
			SameSite = SameSiteMode.Lax,
			IsEssential = true,
			MaxAge = Lifetime,
			Path = "/",
		});
	}

	/// <summary>Reads the pending account remembered in this browser.</summary>
	/// <param name="Context">The current request.</param>
	/// <returns>The pending account, or <see langword="null"/> if there is none or it has expired.</returns>
	public PendingAccount? GetPending(HttpContext Context)
	{
		if (!Context.Request.Cookies.TryGetValue(PendingCookieName, out string? Protected) || string.IsNullOrEmpty(Protected))
			return null;

		string Payload;
		try
		{
			Payload = PendingProtector.Unprotect(Protected, out _);
		}
		catch (CryptographicException)
		{
			return null;
		}

		// Two parts in cookies written before the return address was added.
		string[] Parts = Payload.Split('|', 3);
		if (Parts.Length < 2 || !Enum.TryParse(Parts[0], out EmailVerificationPurpose Purpose))
			return null;
		Guid? UserId = Guid.TryParseExact(Parts[1], "N", out Guid Parsed) ? Parsed : null;
		return new PendingAccount(UserId, Purpose, Parts.Length == 3 && Parts[2].Length > 0 ? Parts[2] : null);
	}

	/// <summary>Forgets the pending account in this browser.</summary>
	/// <param name="Context">The current request.</param>
	public static void ClearPending(HttpContext Context) =>
		Context.Response.Cookies.Delete(PendingCookieName, new CookieOptions { Path = "/" });

	/// <summary>Issues the ticket that carries an accepted code to the next page.</summary>
	/// <param name="Ticket">The accepted email.</param>
	/// <returns>The protected ticket, valid for <see cref="TicketLifetime"/>.</returns>
	public string IssueTicket(CodeTicket Ticket) =>
		TicketProtector.Protect($"{Ticket.Purpose}|{Ticket.UserId:N}|{Ticket.VerificationId.ToString(CultureInfo.InvariantCulture)}", TicketLifetime);

	/// <summary>Reads a ticket issued by <see cref="IssueTicket"/>.</summary>
	/// <param name="Protected">The ticket from the URL or form.</param>
	/// <returns>The ticket, or <see langword="null"/> if it is missing, tampered with or expired.</returns>
	public CodeTicket? ReadTicket(string? Protected)
	{
		if (string.IsNullOrEmpty(Protected) || Protected.Length > 1000)
			return null;

		string Payload;
		try
		{
			Payload = TicketProtector.Unprotect(Protected, out _);
		}
		catch (CryptographicException)
		{
			return null;
		}

		string[] Parts = Payload.Split('|');
		return Parts.Length == 3
			&& Enum.TryParse(Parts[0], out EmailVerificationPurpose Purpose)
			&& Guid.TryParseExact(Parts[1], "N", out Guid UserId)
			&& int.TryParse(Parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int VerificationId)
			? new CodeTicket(VerificationId, UserId, Purpose)
			: null;
	}
}
