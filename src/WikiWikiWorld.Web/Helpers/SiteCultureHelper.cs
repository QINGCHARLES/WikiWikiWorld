using Microsoft.Net.Http.Headers;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Helpers;

/// <summary>
/// Derives a site's languages and their per-culture origins from the configured domains,
/// where each culture is served from a <c>{culture}.{root domain}</c> subdomain.
/// </summary>
public static class SiteCultureHelper
{
	/// <summary>
	/// Gets the root domain of a site for the current request host.
	/// </summary>
	/// <param name="Site">The current site configuration.</param>
	/// <param name="CurrentHost">The current request host name, without a port.</param>
	/// <returns>
	/// The shortest configured domain that equals <paramref name="CurrentHost"/> or is a parent of it,
	/// so <c>ja.magazedia.com</c> resolves to <c>magazedia.com</c> even when <c>ja.magazedia.com</c>
	/// is itself configured.
	/// </returns>
	/// <exception cref="InvalidOperationException">Thrown when no configured domain matches the host.</exception>
	public static string GetRootDomain(SiteInfo Site, string CurrentHost)
	{
		ArgumentNullException.ThrowIfNull(Site);

		return Site.Domains
			.Where(Domain => CurrentHost.Equals(Domain, StringComparison.OrdinalIgnoreCase)
				|| CurrentHost.EndsWith($".{Domain}", StringComparison.OrdinalIgnoreCase))
			.OrderBy(Domain => Domain.Length)
			.FirstOrDefault()
			?? throw new InvalidOperationException($"Unable to determine the root domain for host '{CurrentHost}'.");
	}

	/// <summary>
	/// Gets the culture codes a site serves.
	/// </summary>
	/// <param name="Site">The site configuration.</param>
	/// <param name="RootDomain">The site's root domain, from <see cref="GetRootDomain"/>.</param>
	/// <returns>
	/// The subdomain prefix of every configured <c>{culture}.{root domain}</c> domain, plus the site's
	/// default culture when it has one, without duplicates and in configuration order.
	/// </returns>
	public static IReadOnlyList<string> GetCultures(SiteInfo Site, string RootDomain)
	{
		ArgumentNullException.ThrowIfNull(Site);

		IEnumerable<string> SubdomainCultures = Site.Domains
			.Where(Domain => Domain.EndsWith($".{RootDomain}", StringComparison.OrdinalIgnoreCase))
			.Select(Domain => Domain[..^(RootDomain.Length + 1)]);

		IEnumerable<string> DefaultCulture = string.IsNullOrWhiteSpace(Site.DefaultCulture) ? [] : [Site.DefaultCulture];

		return [.. SubdomainCultures.Concat(DefaultCulture).Distinct(StringComparer.OrdinalIgnoreCase)];
	}

	/// <summary>
	/// Builds the scheme, host and port that serve a culture of the current site.
	/// </summary>
	/// <param name="Site">The site configuration.</param>
	/// <param name="RootDomain">The site's root domain, from <see cref="GetRootDomain"/>.</param>
	/// <param name="Scheme">The request scheme, such as <c>https</c>.</param>
	/// <param name="Port">The request port, or <see langword="null"/> for the scheme default.</param>
	/// <param name="CultureCode">The culture to address.</param>
	/// <returns>
	/// An origin without a trailing slash, such as <c>https://ja.localhost:7126</c>. A site's default
	/// culture that has no configured subdomain is addressed at the root domain.
	/// </returns>
	public static string BuildCultureOrigin(SiteInfo Site, string RootDomain, string Scheme, int? Port, string CultureCode)
	{
		ArgumentNullException.ThrowIfNull(Site);
		ArgumentException.ThrowIfNullOrWhiteSpace(CultureCode);

		string CultureHost = $"{CultureCode}.{RootDomain}";
		bool HasCultureSubdomain = Site.Domains.Any(Domain => Domain.Equals(CultureHost, StringComparison.OrdinalIgnoreCase));
		bool IsRootDefaultCulture = !HasCultureSubdomain
			&& !Site.RootDomainIsCultureSelectorOnly
			&& CultureCode.Equals(Site.DefaultCulture, StringComparison.OrdinalIgnoreCase);

		string Host = IsRootDefaultCulture ? RootDomain : CultureHost;
		return Port.HasValue ? $"{Scheme}://{Host}:{Port.Value}" : $"{Scheme}://{Host}";
	}

	/// <summary>
	/// Picks the site culture that best matches a browser's <c>Accept-Language</c> preferences, using the
	/// RFC 4647 "lookup" scheme.
	/// </summary>
	/// <param name="LanguageRanges">The parsed <c>Accept-Language</c> header, in header order.</param>
	/// <param name="Cultures">The cultures the site serves, from <see cref="GetCultures"/>.</param>
	/// <returns>
	/// The matching culture code as configured, or <see langword="null"/> when no range matches. Ranges are tried
	/// from the highest quality down (ties keep header order); each is matched exactly, then with subtags removed
	/// from the end (<c>en-GB</c> finds <c>en</c>). Ranges with <c>q=0</c>, the <c>*</c> wildcard and development
	/// cultures whose code starts with <c>xx-</c> never match.
	/// </returns>
	public static string? MatchAcceptLanguage(IEnumerable<StringWithQualityHeaderValue> LanguageRanges, IReadOnlyList<string> Cultures)
	{
		ArgumentNullException.ThrowIfNull(LanguageRanges);
		ArgumentNullException.ThrowIfNull(Cultures);

		List<string> Candidates = [.. Cultures.Where(Culture => !Culture.StartsWith("xx-", StringComparison.OrdinalIgnoreCase))];
		IEnumerable<string> Ranges = LanguageRanges
			.Where(Range => Range.Quality is not <= 0 && Range.Value.HasValue && Range.Value.Value != "*")
			.OrderByDescending(Range => Range.Quality ?? 1)
			.Select(Range => Range.Value.Value!);

		foreach (string Range in Ranges)
		{
			string Tag = Range;
			while (Tag.Length > 0)
			{
				string? Match = Candidates.FirstOrDefault(Culture => Culture.Equals(Tag, StringComparison.OrdinalIgnoreCase));
				if (Match is not null)
					return Match;

				int LastHyphen = Tag.LastIndexOf('-');
				Tag = LastHyphen < 0 ? string.Empty : Tag[..LastHyphen];
			}
		}

		return null;
	}

	/// <summary>
	/// Gets a display name for the specified culture code, in that culture's own language.
	/// </summary>
	/// <param name="CultureCode">The culture code.</param>
	/// <returns>
	/// The endonym for the culture (for example "English", "日本語", "العربية"), or the
	/// culture code itself when no real culture matches it.
	/// </returns>
	/// <remarks>
	/// Requires ICU. On an image built without it (any <c>*-chiseled</c> family that is not
	/// <c>-extra</c>, which sets <c>DOTNET_SYSTEM_GLOBALIZATION_INVARIANT</c>) the lookup
	/// throws and every language falls back to its bare code.
	/// </remarks>
	public static string GetDisplayName(string CultureCode)
	{
		try
		{
			CultureInfo Culture = CultureInfo.GetCultureInfo(CultureCode);

			// Well-formed but unrecognised tags such as "xx-test" resolve to a synthesised
			// culture rather than throwing, whose name reads worse than the raw code.
			if (Culture.CultureTypes.HasFlag(CultureTypes.UserCustomCulture)
				|| string.IsNullOrWhiteSpace(Culture.NativeName))
			{
				return CultureCode;
			}

			return Culture.NativeName;
		}
		catch (CultureNotFoundException)
		{
			return CultureCode;
		}
	}

	/// <summary>
	/// Determines whether a culture's script is written right to left, for the document's <c>dir</c> attribute.
	/// </summary>
	/// <param name="CultureCode">The culture code, such as <c>ar</c>; empty or unknown codes are treated as left to right.</param>
	/// <returns><see langword="true"/> for right-to-left cultures such as Arabic; otherwise <see langword="false"/>.</returns>
	/// <remarks>
	/// Requires ICU, like <see cref="GetDisplayName"/>. Without it the lookup throws and every culture is treated as left to right.
	/// </remarks>
	public static bool IsRightToLeft(string? CultureCode)
	{
		if (string.IsNullOrWhiteSpace(CultureCode))
			return false;

		try
		{
			return CultureInfo.GetCultureInfo(CultureCode).TextInfo.IsRightToLeft;
		}
		catch (CultureNotFoundException)
		{
			return false;
		}
	}
}
