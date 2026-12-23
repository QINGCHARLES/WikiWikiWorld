using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// Page model for the registration page, handling new user creation.
/// </summary>
/// <param name="UserManager">The user manager.</param>
/// <param name="AccountEmailService">Sends the verification email.</param>
/// <param name="AccountFlowTokens">Remembers the new account in this browser so the code page knows it.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Environment">The host environment used to reserve development-only accounts.</param>
/// <param name="DataProtectionProvider">Signs the time the form was served, for the minimum fill time check.</param>
/// <param name="AuthEventLog">Records submissions refused by the bot checks.</param>
/// <remarks>
/// A new account starts unverified and is not signed in. It gets one email with a link and a code; either leads to
/// the one-off captcha on <see cref="ConfirmEmailModel"/>, which verifies the account, signs the person in and
/// creates their @page. Two cheap bot checks run before any account is created: a hidden field people never fill in
/// (<see cref="SignupNote"/>), and a signed issue time (<see cref="FormIssued"/>) that refuses forms sent back
/// sooner than <see cref="MinimumFillTime"/> after they were served. Submissions are also limited per client by
/// <see cref="AuthRateLimiting.RegisterPolicy"/>.
/// </remarks>
[EnableRateLimiting(AuthRateLimiting.RegisterPolicy)]
public sealed class RegisterModel(
	UserManager<User> UserManager,
	AccountEmailService AccountEmailService,
	AccountFlowTokens AccountFlowTokens,
	SiteResolverService SiteResolverService,
	IWebHostEnvironment Environment,
	IDataProtectionProvider DataProtectionProvider,
	AuthEventLog AuthEventLog) : BasePageModel(SiteResolverService)
{
	/// <summary>The shortest time a person plausibly needs to fill in the form after it is served.</summary>
	public static readonly TimeSpan MinimumFillTime = TimeSpan.FromSeconds(3);

	/// <summary>How long a served form stays valid before it must be reloaded.</summary>
	public static readonly TimeSpan FormLifetime = TimeSpan.FromDays(1);

	/// <summary>Data Protection purpose for the signed form issue time.</summary>
	private const string FormIssuedPurpose = "WikiWikiWorld.Register.FormIssued";

	private readonly UserManager<User> UserManager = UserManager;
	private readonly ITimeLimitedDataProtector FormIssuedProtector =
		DataProtectionProvider.CreateProtector(FormIssuedPurpose).ToTimeLimitedDataProtector();

	/// <summary>
	/// Gets or sets the registration input model.
	/// </summary>
	[BindProperty]
	public required RegisterInputModel Input { get; set; }

	/// <summary>
	/// Gets whether the site has terms to agree to. Only a site with a copyright agent does; see <see cref="TermsModel"/>.
	/// </summary>
	public bool HasTerms => SiteResolverService.GetSite(SiteId)?.CopyrightAgent is not null;

	/// <summary>Gets or sets the local address to continue to once the account is ready.</summary>
	[BindProperty(SupportsGet = true)]
	public string? ReturnUrl { get; set; }

	/// <summary>
	/// Gets or sets the honeypot field. It is hidden from people and from assistive technology, so anything in it
	/// came from a bot that fills in every field. Its name matches no browser or password-manager autofill
	/// category, so a person's saved details never land in it.
	/// </summary>
	[BindProperty]
	public string? SignupNote { get; set; }

	/// <summary>Gets or sets the signed time the form was served, as issued by <see cref="IssueFormToken"/>.</summary>
	[BindProperty]
	public string? FormIssued { get; set; }

	/// <summary>
	/// Signs the current time for the form's hidden <c>FormIssued</c> field. Called while rendering, so every
	/// render, including one after a refused submission, starts the fill-time clock again.
	/// </summary>
	/// <returns>The protected token, valid for <see cref="FormLifetime"/>.</returns>
	public string IssueFormToken() =>
		FormIssuedProtector.Protect(DateTimeOffset.UtcNow.UtcTicks.ToString(CultureInfo.InvariantCulture), FormLifetime);

	/// <summary>
	/// Handles the GET request to display the registration page.
	/// </summary>
	public void OnGet()
	{
		ViewData["SiteId"] = SiteId;
		ViewData["Culture"] = Culture;
	}

	/// <summary>
	/// Registers a new user, refusing the reserved development account outside Development.
	/// </summary>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>A redirect to the check-your-email page on success, or the page with errors on failure.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		if (CheckBotSignals() is RegistrationRejectionReason BotReason)
		{
			AuthEventLog.RegistrationRejected(HttpContext.Connection.RemoteIpAddress, BotReason);
			ModelState.AddModelError(string.Empty, SharedResource.Text("We couldn't create your account. Please try again."));
			return Page();
		}

		if (!ModelState.IsValid)
		{
			return Page();
		}

		if (!AccountEmailService.CanSend)
		{
			ModelState.AddModelError(string.Empty, SharedResource.Text("Registration is currently unavailable on this site."));
			return Page();
		}

		if (DevelopmentAccountPolicy.IsBlocked(Environment.EnvironmentName, Input.UserName, Input.Email))
		{
			AuthEventLog.RegistrationRejected(HttpContext.Connection.RemoteIpAddress, RegistrationRejectionReason.ReservedAccount);
			ModelState.AddModelError(string.Empty, SharedResource.Text("This username or email is unavailable."));
			return Page();
		}

		User NewUser = new() { UserName = Input.UserName, Email = Input.Email, DateCreated = DateTimeOffset.UtcNow };
		IdentityResult Result = await UserManager.CreateAsync(NewUser, Input.Password);

		if (Result.Succeeded)
		{
			EmailSendStatus Status = await AccountEmailService.SendAsync(NewUser, EmailVerificationPurpose.Verify, SiteName,
				Token => AccountFlow.AbsolutePageUrl(this, "/Account/ConfirmEmail", null) + "#token=" + Token,
				CancellationToken);
			AccountFlowTokens.SetPending(HttpContext, new PendingAccount(NewUser.Id, EmailVerificationPurpose.Verify, ReturnUrl));
			if (Status != EmailSendStatus.Sent)
				TempData[AccountFlow.SendStatusKey] = Status.ToString();
			return RedirectToPage("/Account/VerifyEmail");
		}

		foreach (IdentityError Error in Result.Errors)
		{
			ModelState.AddModelError(string.Empty, Error.Code is "DuplicateEmail" or "DuplicateUserName"
				? SharedResource.Text("This username or email is unavailable.") : Error.Description);
		}

		return Page();
	}

	/// <summary>
	/// Checks the honeypot field and the signed issue time posted with the form.
	/// </summary>
	/// <returns>The reason to refuse the submission, or <see langword="null"/> when it looks like a person.</returns>
	private RegistrationRejectionReason? CheckBotSignals()
	{
		if (!string.IsNullOrEmpty(SignupNote))
			return RegistrationRejectionReason.Honeypot;

		if (string.IsNullOrEmpty(FormIssued))
			return RegistrationRejectionReason.MissingOrExpiredForm;

		long IssuedTicks;
		try
		{
			string Payload = FormIssuedProtector.Unprotect(FormIssued, out _);
			if (!long.TryParse(Payload, NumberStyles.None, CultureInfo.InvariantCulture, out IssuedTicks))
				return RegistrationRejectionReason.MissingOrExpiredForm;
		}
		catch (System.Security.Cryptography.CryptographicException)
		{
			// Tampered, signed by an unknown key, or past FormLifetime.
			return RegistrationRejectionReason.MissingOrExpiredForm;
		}

		TimeSpan Elapsed = DateTimeOffset.UtcNow - new DateTimeOffset(IssuedTicks, TimeSpan.Zero);
		return Elapsed < MinimumFillTime ? RegistrationRejectionReason.SubmittedTooFast : null;
	}

	/// <summary>
	/// Input model for the registration form.
	/// </summary>
	public sealed class RegisterInputModel
	{
		/// <summary>
		/// Gets or sets the username.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[Display(Name = "Username")]
		public required string UserName { get; set; }

		/// <summary>
		/// Gets or sets the email address.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[MaxLength(256)]
		[EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address.")]
		[Display(Name = "Email")]
		public required string Email { get; set; }

		/// <summary>
		/// Gets or sets the password, with an eight-character minimum matching the account policy.
		/// Identity validates the required character types when creating the account.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 8)]
		[DataType(DataType.Password)]
		[Display(Name = "Password")]
		public required string Password { get; set; }

		/// <summary>
		/// Gets or sets the password confirmation.
		/// </summary>
		[DataType(DataType.Password)]
		[Display(Name = "Confirm password")]
		[Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
		public required string ConfirmPassword { get; set; }
	}
}
