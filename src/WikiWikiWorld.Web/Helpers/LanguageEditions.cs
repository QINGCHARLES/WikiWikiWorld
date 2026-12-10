using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Helpers;

/// <summary>
/// One link to another language edition of the site, as listed in the footer.
/// </summary>
/// <param name="CultureCode">The culture code, such as <c>ja</c>, used for the link's <c>lang</c> and <c>hreflang</c>.</param>
/// <param name="DisplayName">The language's name in its own language, such as "日本語".</param>
/// <param name="Url">The absolute address of that edition's home page.</param>
public sealed record LanguageEdition(string CultureCode, string DisplayName, string Url);

/// <summary>
/// One <c>&lt;link rel="alternate" hreflang&gt;</c> entry.
/// </summary>
/// <param name="HrefLang">The culture code, or <c>x-default</c> for the language-neutral fallback.</param>
/// <param name="Url">The absolute address of that version.</param>
public sealed record LanguageAlternate(string HrefLang, string Url);

/// <summary>
/// Builds the footer's links to the site's other language editions and the home pages' <c>hreflang</c> alternates,
/// from the site's configured culture domains (<see cref="SiteCultureHelper"/>).
/// </summary>
public static class LanguageEditions
{
	/// <summary>
	/// Lists the home pages of the site's language editions other than the one being read.
	/// </summary>
	/// <param name="Site">The current site.</param>
	/// <param name="Request">The current request, for its host, scheme and port.</param>
	/// <param name="CurrentCulture">The page's culture; empty on a culture-selector root domain, which then lists every edition.</param>
	/// <returns>
	/// The other editions, ordered by their own language names, or an empty list when the site serves fewer than two
	/// cultures, so single-language sites list none.
	/// </returns>
	public static IReadOnlyList<LanguageEdition> BuildOtherEditions(SiteInfo Site, HttpRequest Request, string CurrentCulture)
	{
		ArgumentNullException.ThrowIfNull(Site);
		ArgumentNullException.ThrowIfNull(Request);

		string RootDomain = SiteCultureHelper.GetRootDomain(Site, Request.Host.Host);
		IReadOnlyList<string> Cultures = SiteCultureHelper.GetCultures(Site, RootDomain);
		if (Cultures.Count < 2)
			return [];

		return [.. Cultures
			.Where(CultureCode => !CultureCode.Equals(CurrentCulture, StringComparison.OrdinalIgnoreCase))
			.Select(CultureCode => new LanguageEdition(CultureCode, SiteCultureHelper.GetDisplayName(CultureCode),
				SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Request.Scheme, Request.Host.Port, CultureCode) + "/"))
			.OrderBy(Edition => Edition.DisplayName, StringComparer.OrdinalIgnoreCase)];
	}

	/// <summary>
	/// Builds the reciprocal <c>hreflang</c> set shared by the culture home pages and the culture selector.
	/// </summary>
	/// <param name="Site">The current site.</param>
	/// <param name="Request">The current request, for its host, scheme and port.</param>
	/// <returns>
	/// Each public culture's home page, plus <c>x-default</c> at the bare root domain when that domain serves the culture
	/// selector; empty when the site has fewer than two public cultures. Development-only <c>xx-</c> cultures are left out.
	/// </returns>
	public static IReadOnlyList<LanguageAlternate> BuildHomeAlternates(SiteInfo Site, HttpRequest Request)
	{
		ArgumentNullException.ThrowIfNull(Site);
		ArgumentNullException.ThrowIfNull(Request);

		string RootDomain = SiteCultureHelper.GetRootDomain(Site, Request.Host.Host);
		List<LanguageAlternate> Alternates = [.. SiteCultureHelper.GetCultures(Site, RootDomain)
			.Where(CultureCode => !CultureCode.StartsWith("xx-", StringComparison.OrdinalIgnoreCase))
			.Select(CultureCode => new LanguageAlternate(CultureCode,
				SiteCultureHelper.BuildCultureOrigin(Site, RootDomain, Request.Scheme, Request.Host.Port, CultureCode) + "/"))];
		if (Alternates.Count < 2)
			return [];

		if (Site.RootDomainIsCultureSelectorOnly)
		{
			string RootOrigin = Request.Host.Port is int Port ? $"{Request.Scheme}://{RootDomain}:{Port}" : $"{Request.Scheme}://{RootDomain}";
			Alternates.Add(new LanguageAlternate("x-default", $"{RootOrigin}/"));
		}

		return Alternates;
	}
}
