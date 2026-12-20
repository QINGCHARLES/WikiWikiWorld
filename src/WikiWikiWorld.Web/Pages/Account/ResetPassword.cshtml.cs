using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.SignIn;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>Which step of the reset the page shows.</summary>
public enum ResetPasswordStep
{
	/// <summary>Enter the code from the email.</summary>
	EnterCode,

	/// <summary>Choose the new password.</summary>
	ChoosePassword,

	/// <summary>This browser has not asked for a reset; point to "Forgot password?".</summary>
	NoRequest,

	/// <summary>The link or ticket no longer works.</summary>
	Expired,
}

/// <summary>
/// Completes a password reset: from the email's link, or by entering its code in the browser that asked. Choosing
/// the new password signs out every other session and API token, clears any lockout, verifies the email address
/// (the person just proved they read it) and sends a "your password was changed" notice.
/// </summary>
/// <param name="UserManager">Resets the password.</param>
/// <param name="AccountEmailService">Finds, checks and consumes the reset email, and sends the notice.</param>
/// <param name="AccountFlowTokens">Reads the pending request and code tickets.</param>
/// <param name="TurnstileVerifier">Checks the captcha for an account that has never passed it.</param>
/// <param name="ArticleRevisionService">Creates the @page of an account this reset verifies.</param>
/// <param name="AuthEventLog">Records refused codes and failed captchas.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <remarks>
/// The code works only with this browser's pending request: if anyone who knew a username could request resets
/// and type codes, guessing would eventually take over accounts. The link's GET changes nothing; only the POST
/// does. An account that has never passed the one-off captcha (it never finished verifying) must pass it here.
/// </remarks>
[EnableRateLimiting(AuthRateLimiting.CodePolicy)]
public sealed class ResetPasswordModel(
	UserManager<User> UserManager,
	AccountEmailService AccountEmailService,
	AccountFlowTokens AccountFlowTokens,
	TurnstileVerifier TurnstileVerifier,
	ArticleRevisionService ArticleRevisionService,
	AuthEventLog AuthEventLog,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets the step to show.</summary>
	public ResetPasswordStep Step { get; private set; }

	/// <summary>Gets a value indicating whether the account must pass the captcha with its new password.</summary>
	public bool NeedsHumanCheck { get; private set; }

	/// <summary>Gets or sets the link token from the email.</summary>
	[BindProperty(SupportsGet = true, Name = "token")]
	public string? Token { get; set; }

	/// <summary>Gets or sets the ticket issued when the code was accepted.</summary>
	[BindProperty(SupportsGet = true, Name = "ticket")]
	public string? Ticket { get; set; }

	/// <summary>Gets or sets the code as typed.</summary>
	[BindProperty]
	public string? Code { get; set; }

	/// <summary>Gets or sets the new password.</summary>
	[BindProperty]
	[DataType(DataType.Password)]
	public string? NewPassword { get; set; }

	/// <summary>Gets or sets the new password again.</summary>
	[BindProperty]
	[DataType(DataType.Password)]
	public string? ConfirmPassword { get; set; }

	/// <summary>Shows the password form for a working link or ticket, otherwise the code form.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the page model is ready.</returns>
	public async Task OnGetAsync(CancellationToken CancellationToken)
	{
		if (!string.IsNullOrEmpty(Token) || !string.IsNullOrEmpty(Ticket))
		{
			await LoadAsync(CancellationToken);
			return;
		}

		Step = AccountFlowTokens.GetPending(HttpContext) is { Purpose: EmailVerificationPurpose.Reset }
			? ResetPasswordStep.EnterCode
			: ResetPasswordStep.NoRequest;
	}

	/// <summary>Checks the code against this browser's pending request and, if it is right, shows the password form.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect carrying the ticket, or this page with an error.</returns>
	public async Task<IActionResult> OnPostCodeAsync(CancellationToken CancellationToken)
	{
		if (AccountFlowTokens.GetPending(HttpContext) is not { Purpose: EmailVerificationPurpose.Reset } Pending)
		{
			Step = ResetPasswordStep.NoRequest;
			return Page();
		}

		Step = ResetPasswordStep.EnterCode;
		CodeCheckResult Result = Pending.UserId is Guid UserId
			? await AccountEmailService.CheckCodeAsync(UserId, EmailVerificationPurpose.Reset, Code, CancellationToken)
			: new CodeRejected(CodeRejectionReason.WrongCode);

		switch (Result)
		{
			case CodeAccepted Accepted:
				string Issued = AccountFlowTokens.IssueTicket(new CodeTicket(Accepted.Verification.Id, Accepted.Verification.UserId, EmailVerificationPurpose.Reset));
				return RedirectToPage("/Account/ResetPassword", new { ticket = Issued });
			case CodeRejected Rejected:
				AuthEventLog.CodeRejected(nameof(EmailVerificationPurpose.Reset), HttpContext.Connection.RemoteIpAddress, Rejected.Reason);
				ModelState.AddModelError(string.Empty, Rejected.Reason == CodeRejectionReason.WrongCode
					? SharedResource.Text("That code isn't right. Check the email and try again.")
					: SharedResource.Text("That code has expired or has been tried too many times. Ask for a new email."));
				return Page();
			case null:
				throw new InvalidOperationException("No code check result.");
		}
	}

	/// <summary>Sets the new password and finishes the reset.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect to the login page, or this page with errors.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		(EmailVerification? Verification, User? Account) = await LoadAsync(CancellationToken);
		if (Verification is null || Account is null)
			return Page();

		if (string.IsNullOrEmpty(NewPassword))
		{
			ModelState.AddModelError(string.Empty, SharedResource.Text("Choose a new password."));
			return Page();
		}

		if (!string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal))
		{
			ModelState.AddModelError(string.Empty, SharedResource.Text("The password and confirmation password do not match."));
			return Page();
		}

		if (NeedsHumanCheck)
		{
			TurnstileOutcome Outcome = await TurnstileVerifier.VerifyAsync(Request.Form[TurnstileVerifier.ResponseFieldName],
				HttpContext.Connection.RemoteIpAddress, Request.Host.Host, Configuration.TurnstileOptions.ResetAction, CancellationToken);
			if (Outcome != TurnstileOutcome.Passed)
			{
				AuthEventLog.CaptchaFailed("reset-password", HttpContext.Connection.RemoteIpAddress, Outcome.ToString());
				ModelState.AddModelError(string.Empty, Outcome == TurnstileOutcome.Unavailable
					? SharedResource.Text("We couldn't run the check just now. Please try again in a minute.")
					: SharedResource.Text("The check didn't go through. Please try again."));
				return Page();
			}
		}

		// ResetPasswordAsync applies the password rules and updates the security stamp, which signs out every other
		// cookie session and API token.
		string ResetToken = await UserManager.GeneratePasswordResetTokenAsync(Account);
		IdentityResult Reset = await UserManager.ResetPasswordAsync(Account, ResetToken, NewPassword);
		if (!Reset.Succeeded)
		{
			foreach (IdentityError Error in Reset.Errors)
				ModelState.AddModelError(string.Empty, Error.Description);
			return Page();
		}

		await AccountEmailService.ConsumeAsync(Verification, CancellationToken);

		bool NewlyVerified = !Account.EmailConfirmed;
		Account.EmailConfirmed = true;
		Account.DateHumanChecked ??= DateTimeOffset.UtcNow;
		await UserManager.UpdateAsync(Account);
		await UserManager.ResetAccessFailedCountAsync(Account);
		await UserManager.SetLockoutEndDateAsync(Account, null);

		if (NewlyVerified && SiteId != SignInDefaults.SignInSiteId)
			await ArticleRevisionService.TryEnsureUserArticleAsync(SiteId, Culture, Account, CancellationToken);

		await AccountEmailService.SendPasswordChangedNoticeAsync(Account, SiteName,
			AccountFlow.AbsolutePageUrl(this, "/Account/ForgotPassword", null),
			CancellationToken);

		string? ReturnUrl = AccountFlowTokens.GetPending(HttpContext) is { Purpose: EmailVerificationPurpose.Reset } Pending ? Pending.ReturnUrl : null;
		AccountFlowTokens.ClearPending(HttpContext);
		TempData[AccountFlow.LoginNoticeKey] = SharedResource.Text("Your password was changed. Log in with your new password.");
		return RedirectToPage("/Account/Login", new { returnurl = ReturnUrl });
	}

	/// <summary>
	/// Loads the reset email behind the link token or ticket, and its account, setting <see cref="Step"/> and
	/// <see cref="NeedsHumanCheck"/>.
	/// </summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The tracked email and account, or nulls when the link or ticket no longer works.</returns>
	private async Task<(EmailVerification? Verification, User? Account)> LoadAsync(CancellationToken CancellationToken)
	{
		EmailVerification? Verification = null;
		if (!string.IsNullOrEmpty(Token))
		{
			Verification = await AccountEmailService.FindByLinkTokenAsync(Token, EmailVerificationPurpose.Reset, CancellationToken);
		}
		else if (AccountFlowTokens.ReadTicket(Ticket) is { Purpose: EmailVerificationPurpose.Reset } Read)
		{
			Verification = await AccountEmailService.FindByIdAsync(Read.VerificationId, Read.UserId, EmailVerificationPurpose.Reset, CancellationToken);
		}

		User? Account = Verification is null ? null : await UserManager.FindByIdAsync(Verification.UserId.ToString());
		if (Verification is null || Account is null || Account.IsDisabled)
		{
			Step = ResetPasswordStep.Expired;
			return (null, null);
		}

		Step = ResetPasswordStep.ChoosePassword;
		NeedsHumanCheck = Account.DateHumanChecked is null;
		return (Verification, Account);
	}
}
