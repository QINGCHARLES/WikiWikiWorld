using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.Pages.Account;

/// <summary>Helpers shared by the verification and password-reset pages.</summary>
public static class AccountFlow
{
	/// <summary>The TempData key that carries an <see cref="EmailSendStatus"/> to the next page.</summary>
	public const string SendStatusKey = "AccountEmailStatus";

	/// <summary>The TempData key that carries a refused corrected address back to the check-your-email page.</summary>
	public const string AddressErrorKey = "AccountAddressError";

	/// <summary>The TempData key that carries a one-off notice to the login page.</summary>
	public const string LoginNoticeKey = "LoginNotice";

	/// <summary>
	/// Finds an account by username or email address. Text containing <c>@</c> is tried as an address first.
	/// </summary>
	/// <param name="UserManager">The user manager.</param>
	/// <param name="Identifier">What the person typed.</param>
	/// <returns>The account, or <see langword="null"/> if none matches or the address is shared by several accounts.</returns>
	public static async Task<User?> FindByNameOrEmailAsync(UserManager<User> UserManager, string? Identifier)
	{
		if (string.IsNullOrWhiteSpace(Identifier))
			return null;

		string Trimmed = Identifier.Trim();
		try
		{
			return Trimmed.Contains('@', StringComparison.Ordinal)
				? await UserManager.FindByEmailAsync(Trimmed) ?? await UserManager.FindByNameAsync(Trimmed)
				: await UserManager.FindByNameAsync(Trimmed);
		}
		catch (InvalidOperationException)
		{
			// FindByEmailAsync throws when accounts made before addresses were unique share this one.
			return null;
		}
	}

	/// <summary>
	/// Builds the absolute URL of an account page for an email, on the host and scheme of the current request, so the
	/// link leads back to the site and language the person is using. The colon of a vanity route such as
	/// <c>confirm-email:</c> is written plainly rather than as <c>%3A</c>.
	/// </summary>
	/// <param name="Page">The current page.</param>
	/// <param name="PageName">The target page, such as <c>/Account/ConfirmEmail</c>.</param>
	/// <param name="Values">Query values, or <see langword="null"/>.</param>
	/// <returns>The absolute URL.</returns>
	public static string AbsolutePageUrl(PageModel Page, string PageName, object? Values)
	{
		string Url = Page.Url.Page(PageName, pageHandler: null, values: Values, protocol: Page.Request.Scheme, host: Page.Request.Host.Value)
			?? throw new InvalidOperationException($"No route to {PageName}.");
		int QueryStart = Url.IndexOf('?', StringComparison.Ordinal);
		string Path = QueryStart < 0 ? Url : Url[..QueryStart];
		return Path.Replace("%3A", ":", StringComparison.OrdinalIgnoreCase) + (QueryStart < 0 ? string.Empty : Url[QueryStart..]);
	}

	/// <summary>Returns the sentence that tells the person what happened to their email request.</summary>
	/// <param name="Status">What happened.</param>
	/// <returns>The localized sentence.</returns>
	public static string Describe(EmailSendStatus Status) => Status switch
	{
		EmailSendStatus.Sent => SharedResource.Text("We've sent a new email."),
		EmailSendStatus.CoolingDown => SharedResource.Text("Please wait a minute before asking for another email."),
		EmailSendStatus.RecipientCapped => SharedResource.Text("That address has had several emails from us recently. Please try again later."),
		EmailSendStatus.DeliveryFailed => SharedResource.Text("We couldn't send the email just now. Please try again in a few minutes."),
		_ => throw new ArgumentOutOfRangeException(nameof(Status)),
	};

	/// <summary>Reads an <see cref="EmailSendStatus"/> left in TempData by the previous request.</summary>
	/// <param name="Value">The TempData value.</param>
	/// <returns>The status, or <see langword="null"/> if there is none.</returns>
	public static EmailSendStatus? ReadStatus(object? Value) =>
		Value is string Text && Enum.TryParse(Text, out EmailSendStatus Status) ? Status : null;
}
