using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// "Forgot password?": takes a username or email address and, if it matches an account that may reset, emails a
/// link and a code. The answer is the same whether or not anything matched.
/// </summary>
/// <param name="UserManager">Finds the account.</param>
/// <param name="AccountEmailService">Sends the reset email, applying the cooldown and per-address caps.</param>
/// <param name="AccountFlowTokens">Remembers the request in this browser, so the code works only here.</param>
/// <param name="Environment">The host environment, for the reserved development account check.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <remarks>
/// Disabled accounts and the reserved development account get no email. Requests are limited per client by
/// <see cref="AuthRateLimiting.AccountEmailPolicy"/>.
/// </remarks>
[EnableRateLimiting(AuthRateLimiting.AccountEmailPolicy)]
public sealed class ForgotPasswordModel(
	UserManager<User> UserManager,
	AccountEmailService AccountEmailService,
	AccountFlowTokens AccountFlowTokens,
	IWebHostEnvironment Environment,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the local address to continue to once the account is ready.</summary>
	[BindProperty(SupportsGet = true)]
	public string? ReturnUrl { get; set; }

	/// <summary>Gets or sets the username or email address as typed.</summary>
	[BindProperty]
	public string? Identifier { get; set; }

	/// <summary>Shows the form.</summary>
	public void OnGet()
	{
	}

	/// <summary>Sends the reset email if the identifier matches an account that may reset, then continues to the code page.</summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect to the reset page, whatever matched.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(Identifier))
		{
			ModelState.AddModelError(nameof(Identifier), SharedResource.Text("Enter your username or email address."));
			return Page();
		}

		User? Account = await AccountFlow.FindByNameOrEmailAsync(UserManager, Identifier);
		if (Account is { IsDisabled: false, Email: not null and not "" }
			&& !DevelopmentAccountPolicy.IsBlocked(Environment.EnvironmentName, Account.UserName, Account.Email))
		{
			// The outcome (sent, cooling down, capped) is deliberately not shown: it would tell whether the account exists.
			await AccountEmailService.SendAsync(Account, EmailVerificationPurpose.Reset, SiteName,
				Token => AccountFlow.AbsolutePageUrl(this, "/Account/ResetPassword", new { token = Token }),
				CancellationToken);
			AccountFlowTokens.SetPending(HttpContext, new PendingAccount(Account.Id, EmailVerificationPurpose.Reset, ReturnUrl));
		}
		else
		{
			AccountFlowTokens.SetPending(HttpContext, new PendingAccount(null, EmailVerificationPurpose.Reset, ReturnUrl));
		}

		return RedirectToPage("/Account/ResetPassword");
	}
}
