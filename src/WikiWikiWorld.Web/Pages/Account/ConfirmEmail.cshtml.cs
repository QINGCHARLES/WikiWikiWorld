using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.SignIn;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// "One last check": the captcha that completes email verification, reached from the email's link or after its code
/// was accepted. Passing it verifies the account, records the human check, creates the person's @page and signs
/// them in on this device.
/// </summary>
/// <param name="UserManager">Loads and updates the account.</param>
/// <param name="SignInManager">Signs the person in.</param>
/// <param name="AccountEmailService">Finds and consumes the verification email.</param>
/// <param name="AccountFlowTokens">Reads code tickets and clears the pending account.</param>
/// <param name="TurnstileVerifier">Checks the captcha.</param>
/// <param name="ArticleRevisionService">Creates the person's @page.</param>
/// <param name="AuthEventLog">Records failed captchas.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <remarks>
/// The GET changes nothing, because mail scanners open links before people do; only the POST, which needs the
/// captcha, verifies. Cloudflare being unreachable fails closed.
/// </remarks>
[EnableRateLimiting(AuthRateLimiting.CodePolicy)]
public sealed class ConfirmEmailModel(
	UserManager<User> UserManager,
	SignInManager<User> SignInManager,
	AccountEmailService AccountEmailService,
	AccountFlowTokens AccountFlowTokens,
	TurnstileVerifier TurnstileVerifier,
	ArticleRevisionService ArticleRevisionService,
	AuthEventLog AuthEventLog,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the link token from the email, when the person followed the link.</summary>
	[BindProperty(SupportsGet = true, Name = "token")]
	public string? Token { get; set; }

	/// <summary>Gets or sets the ticket issued when the person's code was accepted.</summary>
	[BindProperty(SupportsGet = true, Name = "ticket")]
	public string? Ticket { get; set; }

	/// <summary>Gets a value indicating whether the link or ticket still works.</summary>
	public bool IsUsable { get; private set; }

	/// <summary>Shows the captcha if the link or ticket works, or explains that it doesn't.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the page model is ready.</returns>
	public async Task OnGetAsync(CancellationToken CancellationToken) =>
		IsUsable = (await FindVerificationAsync(CancellationToken)).Verification is not null;

	/// <summary>Checks the captcha, then verifies the account and signs the person in.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect to the home page, or this page with an error.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		(EmailVerification? Verification, User? Account) = await FindVerificationAsync(CancellationToken);
		IsUsable = Verification is not null;
		if (Verification is null || Account is null)
			return Page();

		TurnstileOutcome Outcome = await TurnstileVerifier.VerifyAsync(Request.Form[TurnstileVerifier.ResponseFieldName],
			HttpContext.Connection.RemoteIpAddress, Request.Host.Host, CancellationToken);
		if (Outcome != TurnstileOutcome.Passed)
		{
			AuthEventLog.CaptchaFailed("confirm-email", HttpContext.Connection.RemoteIpAddress, Outcome.ToString());
			ModelState.AddModelError(string.Empty, Outcome == TurnstileOutcome.Unavailable
				? SharedResource.Text("We couldn't run the check just now. Please try again in a minute.")
				: SharedResource.Text("The check didn't go through. Please try again."));
			return Page();
		}

		await AccountEmailService.ConsumeAsync(Verification, CancellationToken);
		Account.EmailConfirmed = true;
		Account.DateHumanChecked ??= DateTimeOffset.UtcNow;
		IdentityResult Updated = await UserManager.UpdateAsync(Account);
		if (!Updated.Succeeded)
			throw new InvalidOperationException($"Could not mark account {Account.Id} verified: {string.Join("; ", Updated.Errors.Select(e => e.Code))}");

		// Best-effort: a failure here must never block verification; the @page is recreated on demand when viewed.
		// The login site has no articles, so there it is always left to that.
		if (SiteId != SignInDefaults.SignInSiteId)
			await ArticleRevisionService.TryEnsureUserArticleAsync(SiteId, Culture, Account, CancellationToken);

		string? ReturnUrl = AccountFlowTokens.GetPending(HttpContext) is { } Pending && Pending.UserId == Account.Id ? Pending.ReturnUrl : null;
		AccountFlowTokens.ClearPending(HttpContext);
		await SignInManager.SignInAsync(Account, isPersistent: false);
		return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl) : RedirectToPage("/Index");
	}

	/// <summary>
	/// Finds the usable verification email behind the link token or the code ticket, and its account. An account that
	/// is already verified (by an earlier link, or by a password reset) or disabled makes the email unusable, so a
	/// leftover link never signs anyone in.
	/// </summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>The tracked row and its account, or nulls if neither the link nor the ticket works.</returns>
	private async Task<(EmailVerification? Verification, User? Account)> FindVerificationAsync(CancellationToken CancellationToken)
	{
		EmailVerification? Verification = null;
		if (!string.IsNullOrEmpty(Token))
		{
			Verification = await AccountEmailService.FindByLinkTokenAsync(Token, EmailVerificationPurpose.Verify, CancellationToken);
		}
		else if (AccountFlowTokens.ReadTicket(Ticket) is { Purpose: EmailVerificationPurpose.Verify } Read)
		{
			Verification = await AccountEmailService.FindByIdAsync(Read.VerificationId, Read.UserId, EmailVerificationPurpose.Verify, CancellationToken);
		}

		User? Account = Verification is null ? null : await UserManager.FindByIdAsync(Verification.UserId.ToString());
		return Account is { EmailConfirmed: false, IsDisabled: false } ? (Verification, Account) : (null, null);
	}
}
