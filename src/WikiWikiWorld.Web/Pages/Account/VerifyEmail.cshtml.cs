using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// The "Check your email" page: says where the verification email went and takes the six-digit code from it. An
/// accepted code leads to the one-off captcha on <see cref="ConfirmEmailModel"/>.
/// </summary>
/// <param name="UserManager">Looks up the account.</param>
/// <param name="AccountEmailService">Checks the code.</param>
/// <param name="AccountFlowTokens">Reads the pending account and issues the ticket for an accepted code.</param>
/// <param name="AuthEventLog">Records refused codes.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <remarks>
/// In the browser that signed up (or tried to log in unverified), the pending account cookie says which account
/// to check, and the page offers to resend the email or correct the address. In any other browser the person
/// gives their username or email address with the code. Code entries are limited per client by
/// <see cref="AuthRateLimiting.CodePolicy"/>, and each email's code dies after five wrong tries.
/// </remarks>
[EnableRateLimiting(AuthRateLimiting.CodePolicy)]
public sealed class VerifyEmailModel(
	UserManager<User> UserManager,
	AccountEmailService AccountEmailService,
	AccountFlowTokens AccountFlowTokens,
	AuthEventLog AuthEventLog,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets the address the email went to, when this browser is waiting for an unverified account.</summary>
	public string? PendingEmail { get; private set; }

	/// <summary>Gets a value indicating whether the pending account has already been verified.</summary>
	public bool AlreadyVerified { get; private set; }

	/// <summary>Gets the outcome of a resend, carried over from <see cref="ResendVerificationModel"/>.</summary>
	public EmailSendStatus? SendStatus { get; private set; }

	/// <summary>Gets why a corrected address was refused, carried over from <see cref="ResendVerificationModel"/>.</summary>
	public string? AddressError { get; private set; }

	/// <summary>Gets or sets the code as typed.</summary>
	[BindProperty]
	public string? Code { get; set; }

	/// <summary>Gets or sets the username or email address, asked for when this browser has no pending account.</summary>
	[BindProperty]
	public string? Identifier { get; set; }

	/// <summary>Shows the page for the pending account, or the form for another device.</summary>
	/// <returns>A task that completes when the page model is ready.</returns>
	public async Task OnGetAsync()
	{
		SendStatus = AccountFlow.ReadStatus(TempData[AccountFlow.SendStatusKey]);
		AddressError = TempData[AccountFlow.AddressErrorKey] as string;
		await LoadPendingAsync();
	}

	/// <summary>Checks the code and, when it is accepted, continues to the captcha.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect to the captcha page, or this page with an error.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		User? Account = await LoadPendingAsync() ?? await AccountFlow.FindByNameOrEmailAsync(UserManager, Identifier);
		if (AlreadyVerified)
			return Page();

		CodeCheckResult Result = Account is null || Account.EmailConfirmed
			? new CodeRejected(CodeRejectionReason.NoneWaiting)
			: await AccountEmailService.CheckCodeAsync(Account.Id, EmailVerificationPurpose.Verify, Code, CancellationToken);

		switch (Result)
		{
			case CodeAccepted Accepted:
				string Ticket = AccountFlowTokens.IssueTicket(new CodeTicket(Accepted.Verification.Id, Accepted.Verification.UserId, EmailVerificationPurpose.Verify));
				return RedirectToPage("/Account/ConfirmEmail", pageHandler: null, routeValues: null, fragment: "ticket=" + Ticket);
			case CodeRejected Rejected:
				AuthEventLog.CodeRejected(nameof(EmailVerificationPurpose.Verify), HttpContext.Connection.RemoteIpAddress, Rejected.Reason);
				ModelState.AddModelError(string.Empty, Rejected.Reason switch
				{
					_ when PendingEmail is null => SharedResource.Text("Check the account and code. If the code expired or was already used, log in to continue."),
					CodeRejectionReason.WrongCode => SharedResource.Text("That code isn't right. Check the email and try again."),
					_ => SharedResource.Text("That code has expired or has been tried too many times. Ask for a new email."),
				});
				return Page();
			case null:
				throw new InvalidOperationException("No code check result.");
		}
	}

	/// <summary>
	/// Loads the account this browser is waiting to verify, filling <see cref="PendingEmail"/> and
	/// <see cref="AlreadyVerified"/>.
	/// </summary>
	/// <returns>The pending account, or <see langword="null"/> if this browser is not waiting for one.</returns>
	private async Task<User?> LoadPendingAsync()
	{
		if (AccountFlowTokens.GetPending(HttpContext) is not { Purpose: EmailVerificationPurpose.Verify, UserId: Guid UserId })
			return null;

		User? Account = await UserManager.FindByIdAsync(UserId.ToString());
		if (Account is null)
			return null;

		PendingEmail = Account.Email;
		AlreadyVerified = Account.EmailConfirmed;
		return Account;
	}
}
