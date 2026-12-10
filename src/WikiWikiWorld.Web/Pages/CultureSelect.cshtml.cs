using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Pages
{
	/// <summary>
	/// Page model for the culture selection page, served at the root of a culture-selector root domain such as the bare
	/// <c>magazedia.com</c>. A browser whose <c>Accept-Language</c> names one of the site's cultures is sent straight to
	/// that culture's home page; everyone else, including crawlers that send no header, gets the list of languages.
	/// </summary>
	/// <param name="SiteResolverService">The site resolver service.</param>
	/// <param name="SiteConfigurationOptions">The site configuration options.</param>
	public sealed class CultureSelectModel(
		SiteResolverService SiteResolverService,
		IOptions<SiteConfiguration> SiteConfigurationOptions) : BasePageModel(SiteResolverService)
	{
		private readonly SiteConfiguration SiteConfiguration = SiteConfigurationOptions.Value;

		/// <inheritdoc/>
		protected override bool AllowsCultureSelectorRootDomain => true;

		/// <summary>
		/// Gets the available culture links for the current site.
		/// </summary>
		public IReadOnlyList<CultureLink> CultureLinks { get; private set; } = [];

		/// <summary>
		/// Gets the <c>hreflang</c> alternates: every culture's home page, and this page as <c>x-default</c>.
		/// </summary>
		public IReadOnlyList<LanguageAlternate> LanguageAlternates { get; private set; } = [];

		/// <summary>
		/// Handles the GET (and HEAD) request for the culture selection page.
		/// </summary>
		/// <returns>
		/// A temporary (302) redirect to the home page of the culture the browser prefers, keeping the query string
		/// (social apps add tracking parameters), when this is the culture-selector root and <c>Accept-Language</c>
		/// matches a culture the site serves; otherwise the language list. Both vary by <c>Accept-Language</c>.
		/// </returns>
		/// <remarks>
		/// The redirect is temporary and the list stays as the fallback because search engines advise against
		/// automatic language redirects: crawlers usually send no <c>Accept-Language</c> and so see the list, which,
		/// like each home page, declares the cultures as <c>hreflang</c> alternates with this page as <c>x-default</c>.
		/// Readers who arrive in the wrong language switch with the header's language menu.
		/// </remarks>
		public IActionResult OnGet()
		{
			SiteInfo CurrentSite = SiteConfiguration.Sites.First(Site => Site.SiteId == SiteId);
			string RootDomain = SiteCultureHelper.GetRootDomain(CurrentSite, Request.Host.Host);
			Response.Headers.AppendCommaSeparatedValues(HeaderNames.Vary, HeaderNames.AcceptLanguage);

			// A culture subdomain reaching /CultureSelect directly already has a language, so only the bare root redirects.
			if (string.IsNullOrEmpty(Culture)
				&& SiteCultureHelper.MatchAcceptLanguage(Request.GetTypedHeaders().AcceptLanguage, SiteCultureHelper.GetCultures(CurrentSite, RootDomain)) is { } PreferredCulture)
			{
				Response.Headers.CacheControl = "no-store";
				string Origin = SiteCultureHelper.BuildCultureOrigin(CurrentSite, RootDomain, Request.Scheme, Request.Host.Port, PreferredCulture);
				return Redirect($"{Origin}/{Request.QueryString.ToUriComponent()}");
			}

			SetShareCard(SharePreview.ForHome(CurrentSite, Request));
			LanguageAlternates = LanguageEditions.BuildHomeAlternates(CurrentSite, Request);

			CultureLinks = [.. CurrentSite.Domains
				.Where(Domain => Domain.EndsWith($".{RootDomain}", StringComparison.OrdinalIgnoreCase))
				.Select(Domain =>
				{
					string CultureCode = Domain[..^(RootDomain.Length + 1)];
					return new CultureLink(
						CultureCode,
						SiteCultureHelper.GetDisplayName(CultureCode),
						SiteCultureHelper.BuildCultureOrigin(CurrentSite, RootDomain, Request.Scheme, Request.Host.Port, CultureCode));
				})
				.OrderBy(Link => Link.DisplayName, StringComparer.OrdinalIgnoreCase)];
			return Page();
		}
	}

	/// <summary>
	/// Represents a culture selector link.
	/// </summary>
	/// <param name="CultureCode">The culture code.</param>
	/// <param name="DisplayName">The user-facing display name.</param>
	/// <param name="Url">The destination URL.</param>
	public sealed record CultureLink(string CultureCode, string DisplayName, string Url);
}
