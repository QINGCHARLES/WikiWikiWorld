using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// Sends a fresh verification email for the account this browser is waiting to verify, optionally to a corrected
/// address. Posted to from <see cref="VerifyEmailModel"/>; it has no page of its own.
/// </summary>
/// <param name="UserManager">Loads and updates the account.</param>
/// <param name="AccountEmailService">Sends the email, applying the cooldown and per-address caps.</param>
/// <param name="AccountFlowTokens">Reads the pending account.</param>
/// <param name="Environment">The host environment, for the reserved development account check.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <remarks>
/// Only an unverified account can be resent to or have its address corrected here, and only from the browser holding
/// its pending cookie. Requests are limited per client by <see cref="AuthRateLimiting.AccountEmailPolicy"/>.
/// </remarks>
[EnableRateLimiting(AuthRateLimiting.AccountEmailPolicy)]
public sealed class ResendVerificationModel(
	UserManager<User> UserManager,
	AccountEmailService AccountEmailService,
	AccountFlowTokens AccountFlowTokens,
	IWebHostEnvironment Environment,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the corrected address, or <see langword="null"/> to resend to the current one.</summary>
	[BindProperty]
	public string? NewEmail { get; set; }

	/// <summary>Sends nobody anywhere: this page only takes posts.</summary>
	/// <returns>A redirect to the check-your-email page.</returns>
	public IActionResult OnGet() => RedirectToPage("/Account/VerifyEmail");

	/// <summary>Corrects the address if one was given, then sends a new verification email.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect to the check-your-email page, which reports what happened.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		if (!AccountEmailService.CanSend || AccountFlowTokens.GetPending(HttpContext) is not { Purpose: EmailVerificationPurpose.Verify, UserId: Guid UserId }
			|| await UserManager.FindByIdAsync(UserId.ToString()) is not User Account
			|| Account.EmailConfirmed || Account.IsDisabled)
		{
			return RedirectToPage("/Account/VerifyEmail");
		}

		bool AddressChanged = false;
		if (!string.IsNullOrWhiteSpace(NewEmail))
		{
			string Address = NewEmail.Trim();
			if (!new EmailAddressAttribute().IsValid(Address) || Address.Length > 256)
				return Refuse(SharedResource.Text("That email address doesn't look right."));

			if (!string.Equals(UserManager.NormalizeEmail(Address), Account.NormalizedEmail, StringComparison.Ordinal))
			{
				if (DevelopmentAccountPolicy.IsBlocked(Environment.EnvironmentName, Account.UserName, Address))
					return Refuse(SharedResource.Text("This username or email is unavailable."));

				// SetEmailAsync checks the address is not another account's (RequireUniqueEmail), leaves the account
				// unconfirmed and updates its security stamp. Emails sent to the old address stop working.
				IdentityResult Changed = await UserManager.SetEmailAsync(Account, Address);
				if (!Changed.Succeeded)
					return Refuse(SharedResource.Text("This username or email is unavailable."));
				AddressChanged = true;
			}
		}

		EmailSendStatus Status = await AccountEmailService.SendAsync(Account, EmailVerificationPurpose.Verify, SiteName,
			Token => AccountFlow.AbsolutePageUrl(this, "/Account/ConfirmEmail", null) + "#token=" + Token,
			CancellationToken, SkipCooldown: AddressChanged);
		TempData[AccountFlow.SendStatusKey] = Status.ToString();
		return RedirectToPage("/Account/VerifyEmail");
	}

	/// <summary>Returns to the check-your-email page with an error about the corrected address.</summary>
	/// <param name="Message">The localized error.</param>
	/// <returns>The redirect.</returns>
	private RedirectToPageResult Refuse(string Message)
	{
		TempData[AccountFlow.AddressErrorKey] = Message;
		return RedirectToPage("/Account/VerifyEmail");
	}
}
