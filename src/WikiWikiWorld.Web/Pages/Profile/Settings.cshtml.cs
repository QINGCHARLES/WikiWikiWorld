using Microsoft.AspNetCore.Authorization;

namespace WikiWikiWorld.Web.Pages.Profile;

/// <summary>Lets the signed-in profile owner update their shared picture and device theme.</summary>
/// <param name="SiteResolverService">Resolves the current site and culture.</param>
/// <param name="ProfileService">Loads the shared profile identity and ownership information.</param>
[Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[ValidateAntiForgeryToken]
public sealed class SettingsModel(SiteResolverService SiteResolverService, ProfileService ProfileService) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets or sets the submitted device preference; unknown values use the system theme.</summary>
	[BindProperty]
	public string? Theme { get; set; }

	/// <summary>Identifies the authenticated owner after the route has been checked.</summary>
	public ProfileHeader Header { get; private set; } = null!;

	/// <summary>Loads the settings form for the signed-in profile owner.</summary>
	/// <param name="Username">Profile name from the settings URL.</param>
	/// <param name="CancellationToken">Cancels profile loading when the request ends.</param>
	/// <returns>The settings page or an access failure.</returns>
	public async Task<IActionResult> OnGetAsync([FromRoute] string Username, CancellationToken CancellationToken)
	{
		IActionResult? Failure = await LoadHeaderAsync(Username, CancellationToken);
		return Failure ?? Page();
	}

	/// <summary>Saves the device theme after checking ownership and returns to settings.</summary>
	/// <param name="Username">Profile name from the settings URL.</param>
	/// <param name="CancellationToken">Cancels ownership verification when the request ends.</param>
	/// <returns>The settings redirect or an access failure before any cookie is written.</returns>
	public async Task<IActionResult> OnPostAsync([FromRoute] string Username, CancellationToken CancellationToken)
	{
		IActionResult? Failure = await LoadHeaderAsync(Username, CancellationToken);
		if (Failure is not null)
			return Failure;

		string Normalized = Theme?.ToLowerInvariant() switch
		{
			"light" => "light",
			"dark" => "dark",
			_ => "system"
		};
		CookieOptions Options = new()
		{
			Expires = DateTimeOffset.UtcNow.AddYears(2),
			HttpOnly = false,
			SameSite = SameSiteMode.Lax,
			Secure = Request.IsHttps,
			Path = "/"
		};
		Response.Cookies.Append("theme", Normalized, Options);
		TempData["ThemeSaved"] = true;
		return LocalRedirect($"/@{Uri.EscapeDataString(Header.UserName)}/settings");
	}

	/// <summary>Publishes a cropped portrait only for the authenticated route owner.</summary>
	/// <param name="Username">The profile name in the settings route.</param>
	/// <param name="Picture">Browser-generated PNG crop.</param>
	/// <param name="Pictures">Validates and stores account pictures.</param>
	/// <param name="CancellationToken">Cancels ownership verification and persistence.</param>
	/// <returns>Updated settings, a validation message, or an access failure.</returns>
	public async Task<IActionResult> OnPostPictureAsync([FromRoute] string Username, IFormFile? Picture,
		[FromServices] ProfilePictureService Pictures, CancellationToken CancellationToken)
	{
		IActionResult? Failure = await LoadHeaderAsync(Username, CancellationToken);
		if (Failure is not null)
			return Failure;

		TempData["PictureSaved"] = await Pictures.SaveAsync(Header.UserId, Picture, CancellationToken);
		return LocalRedirect($"/@{Uri.EscapeDataString(Header.UserName)}/settings");
	}

	/// <summary>Requires the route to identify the current user before reading or writing settings.</summary>
	/// <param name="Username">Profile name from the settings URL.</param>
	/// <param name="CancellationToken">Cancels database queries for the profile header.</param>
	/// <returns>Null when allowed; otherwise a forbidden or missing-profile result.</returns>
	private async Task<IActionResult?> LoadHeaderAsync(string Username, CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		ProfileHeader? LoadedHeader = await ProfileService.GetHeaderAsync(Username, User, SiteId, CancellationToken);
		if (LoadedHeader is null)
			return NotFound();
		if (!LoadedHeader.IsOwner)
			return Forbid();

		Header = LoadedHeader;
		return null;
	}
}
