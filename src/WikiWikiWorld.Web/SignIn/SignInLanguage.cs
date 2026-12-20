namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Chooses the login site's language. Its address has no language subdomain, so it follows the wiki the visitor came
/// from and otherwise the browser's preference.
/// </summary>
public static class SignInLanguage
{
	/// <summary>The languages with translated interface text; the first is the default.</summary>
	private static readonly string[] Supported = ["en", "ja", "ar"];

	/// <summary>Remembers the language a client asked for, for the rest of the browser session.</summary>
	/// <param name="Context">The current request.</param>
	/// <param name="UiLocales">The space-separated <c>ui_locales</c> preference; unsupported values are ignored.</param>
	public static void Remember(HttpContext Context, string? UiLocales)
	{
		string? Language = (UiLocales ?? string.Empty).Split(' ').Select(Match).FirstOrDefault(m => m is not null);
		if (Language is null)
			return;

		Context.Response.Cookies.Append(SignInDefaults.LanguageCookieName, Language, new CookieOptions
		{
			HttpOnly = true,
			Secure = true,
			SameSite = SameSiteMode.Lax,
			IsEssential = true,
		});
	}

	/// <summary>Reads the language to show.</summary>
	/// <param name="Request">The current request.</param>
	/// <returns>A supported language code.</returns>
	public static string Resolve(HttpRequest Request)
	{
		if (Match(Request.Cookies[SignInDefaults.LanguageCookieName]) is string Remembered)
			return Remembered;

		return Request.GetTypedHeaders().AcceptLanguage
			.OrderByDescending(l => l.Quality ?? 1)
			.Select(l => Match(l.Value.Value))
			.FirstOrDefault(m => m is not null) ?? Supported[0];
	}

	/// <summary>Matches a language tag to a supported language by its primary subtag.</summary>
	/// <param name="Tag">A tag such as <c>ja-JP</c>.</param>
	/// <returns>The supported code, or <see langword="null"/>.</returns>
	private static string? Match(string? Tag) =>
		Supported.FirstOrDefault(s => string.Equals(s, Tag?.Split('-')[0], StringComparison.OrdinalIgnoreCase));
}
