using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>
/// Page model for the login page, handling user authentication.
/// </summary>
/// <param name="SignInManager">The sign-in manager.</param>
/// <param name="UserManager">The user manager.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="Environment">The web host environment.</param>
/// <param name="AuthEventLog">Records refused sign-ins for abuse monitoring.</param>
/// <param name="AccountFlowTokens">Remembers an unverified account so the check-your-email page can resend to it.</param>
/// <remarks>Sign-in POSTs share the <see cref="AuthRateLimiting.SignInPolicy"/> per-client limit with the API token endpoint.</remarks>
[EnableRateLimiting(AuthRateLimiting.SignInPolicy)]
public sealed class LoginModel(
	SignInManager<User> SignInManager,
	UserManager<User> UserManager,
	SiteResolverService SiteResolverService,
	IWebHostEnvironment Environment,
	AuthEventLog AuthEventLog,
	AccountFlowTokens AccountFlowTokens) : BasePageModel(SiteResolverService)
{
	private readonly SignInManager<User> SignInManager = SignInManager;
	private readonly UserManager<User> UserManager = UserManager;

	/// <summary>
	/// Gets or sets the login input model.
	/// </summary>
	[BindProperty]
	public required LoginInputModel Input { get; set; }

	/// <summary>
	/// Gets or sets the URL to redirect to after a successful login.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string? ReturnUrl { get; set; }

	/// <summary>Gets a one-off notice from the previous page, such as "Your password was changed".</summary>
	public string? Notice { get; private set; }

	/// <summary>Gets a value indicating whether the right password was given for an account that isn't verified yet.</summary>
	public bool NeedsVerification { get; private set; }

	/// <summary>
	/// Handles the GET request to display the login page.
	/// </summary>
	/// <param name="ReturnUrl">The URL to redirect to after login.</param>
	public void OnGet(string? ReturnUrl = null)
	{
		this.ReturnUrl = ReturnUrl;
		Notice = TempData[AccountFlow.LoginNoticeKey] as string;
		ViewData["SiteId"] = SiteId;
		ViewData["Culture"] = Culture;
	}

	/// <summary>
	/// Handles the POST request to authenticate an enabled account.
	/// </summary>
	/// <returns>A redirect to <see cref="ReturnUrl"/> (or the home page) on success, or the page with errors on failure.</returns>
	public async Task<IActionResult> OnPostAsync()
	{
		if (!ModelState.IsValid)
		{
			return Page();
		}

		// Find user by UserName (instead of Email)
		User? TargetUser = await UserManager.FindByNameAsync(Input.UserName);
		if (TargetUser is null || TargetUser.IsDisabled)
		{
			AuthEventLog.SignInFailed("login", HttpContext.Connection.RemoteIpAddress,
				TargetUser is null ? SignInFailureReason.UnknownAccount : SignInFailureReason.DisabledAccount);
			ModelState.AddModelError(string.Empty, SharedResource.Text("Invalid username or password."));
			return Page();
		}

		// Restrict DevvyTheBot and its legacy aliases to Development.
		if (DevelopmentAccountPolicy.IsBlocked(Environment.EnvironmentName, TargetUser.UserName, TargetUser.Email))
		{
			AuthEventLog.SignInFailed("login", HttpContext.Connection.RemoteIpAddress, SignInFailureReason.ReservedAccount);
			ModelState.AddModelError(string.Empty, SharedResource.Text("Invalid username or password."));
			return Page();
		}

		// Authenticate user by username & password
		Microsoft.AspNetCore.Identity.SignInResult Result = await SignInManager.PasswordSignInAsync(TargetUser, Input.Password, Input.RememberMe, lockoutOnFailure: true);

		if (Result.Succeeded)
		{
			// The user's @page (their home page) is no longer ensured here: it exists from registration and is
			// otherwise created on demand when its public article is viewed. Keeping login off this
			// write avoids turning a successful sign-in into a 500 if the write were to fail.
			if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
				return LocalRedirect(ReturnUrl);
			return RedirectToPage("/Index");
		}
		else if (Result.IsLockedOut)
		{
			AuthEventLog.SignInFailed("login", HttpContext.Connection.RemoteIpAddress, SignInFailureReason.LockedOut);
			ModelState.AddModelError("", SharedResource.Text("Your account is locked out."));
		}
		else if (Result.IsNotAllowed && !TargetUser.EmailConfirmed && await UserManager.CheckPasswordAsync(TargetUser, Input.Password))
		{
			// Identity refuses unverified accounts before it checks the password, so check it here: only someone who
			// knows the password learns the account is unverified, and gets the way to finish.
			AuthEventLog.SignInFailed("login", HttpContext.Connection.RemoteIpAddress, SignInFailureReason.NotAllowed);
			AccountFlowTokens.SetPending(HttpContext, new PendingAccount(TargetUser.Id, EmailVerificationPurpose.Verify, ReturnUrl));
			NeedsVerification = true;
		}
		else
		{
			AuthEventLog.SignInFailed("login", HttpContext.Connection.RemoteIpAddress,
				Result.IsNotAllowed ? SignInFailureReason.NotAllowed : SignInFailureReason.WrongPassword);
			ModelState.AddModelError("", SharedResource.Text("Invalid username or password."));
		}

		return Page();
	}

	/// <summary>
	/// Input model for the login form.
	/// </summary>
	public sealed class LoginInputModel
	{
		/// <summary>
		/// Gets or sets the username.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[Display(Name = "Username")]
		public required string UserName { get; set; }

		/// <summary>
		/// Gets or sets the password.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[DataType(DataType.Password)]
		[Display(Name = "Password")]
		public required string Password { get; set; }

		/// <summary>
		/// Gets or sets a value indicating whether to remember the user's login session.
		/// </summary>
		[Display(Name = "Remember me")]
		public bool RememberMe { get; set; }
	}
}
