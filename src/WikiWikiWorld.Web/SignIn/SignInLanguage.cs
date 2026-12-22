namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Chooses the login site's language. Its address has no language subdomain, so it follows the browser's preference.
/// </summary>
public static class SignInLanguage
{
	/// <summary>The languages with translated interface text; the first is the default.</summary>
	private static readonly string[] Supported = ["en", "ja", "ar"];

	/// <summary>Reads the language to show.</summary>
	/// <param name="Request">The current request.</param>
	/// <returns>A supported language code.</returns>
	public static string Resolve(HttpRequest Request) =>
		Request.GetTypedHeaders().AcceptLanguage
			.OrderByDescending(l => l.Quality ?? 1)
			.Select(l => Match(l.Value.Value))
			.FirstOrDefault(m => m is not null) ?? Supported[0];

	/// <summary>Matches a language tag to a supported language by its primary subtag.</summary>
	/// <param name="Tag">A tag such as <c>ja-JP</c>.</param>
	/// <returns>The supported code, or <see langword="null"/>.</returns>
	private static string? Match(string? Tag) =>
		Supported.FirstOrDefault(s => string.Equals(s, Tag?.Split('-')[0], StringComparison.OrdinalIgnoreCase));
}
