namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>
/// Decides which pages may use the full Lyon fonts. The web licence covers magazedia.com and its subdomains only,
/// while this application also serves other wikis and the shared login site.
/// </summary>
/// <remarks>
/// The font files are kept out of the public repository (see <c>.gitignore</c>), so a fresh checkout has none.
/// <c>scripts/split_lyon_fonts.py</c> makes them from the originals. Pages without them use the small Lyon subset, which lacks brackets, dashes and accented letters.
/// </remarks>
public static class LicensedFonts
{
	private const string LicensedDomain = "magazedia.com";

	/// <summary>The Latin half of the body text face, also preloaded by the shared layout.</summary>
	public const string BodyPath = "fonts/licensed/LyonText-RegularNo2-Cy-Gr-Web.latin.woff2";

	/// <summary>Checks that the page's host is licensed and that this build includes the fonts.</summary>
	/// <param name="Host">The host the visitor requested.</param>
	/// <param name="Environment">Supplies the published web files and allows the local <c>.localhost</c> copies of the domain.</param>
	/// <returns><see langword="true"/> when the page may reference the licensed files.</returns>
	public static bool AreAvailable(HostString Host, IWebHostEnvironment Environment)
	{
		string Name = Host.Host;
		if (Environment.IsDevelopment() && Name.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
			Name = Name[..^".localhost".Length];

		bool IsLicensedHost = Name.Equals(LicensedDomain, StringComparison.OrdinalIgnoreCase) ||
			Name.EndsWith("." + LicensedDomain, StringComparison.OrdinalIgnoreCase);
		return IsLicensedHost && Environment.WebRootFileProvider.GetFileInfo(BodyPath).Exists;
	}
}
