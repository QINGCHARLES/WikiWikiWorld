using System.Text.Json;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Magazedia's identity as an organization: its official profiles elsewhere, shown in the footer, and the structured
/// data that tells search engines those profiles and every language edition belong to one Magazedia.
/// </summary>
/// <remarks>
/// The footer links and the <c>sameAs</c> list both read these URLs, so they cannot drift apart. List only accounts
/// Magazedia runs: TikTok and Flickr were removed on 2026-12-02 because those accounts do not exist. The source code
/// repository is not a Magazedia profile, so it stays out of <see cref="Profiles"/>.
/// </remarks>
public static class MagazediaIdentity
{
	/// <summary>The site ID of Magazedia, the only site this identity describes.</summary>
	public const int SiteId = 1;

	/// <summary>The organization's home: the root domain, which links to every language edition.</summary>
	public const string Url = "https://magazedia.com/";

	/// <summary>The address shown to readers for corrections and general questions.</summary>
	public const string ContactEmail = "hello@magazedia.com";

	/// <summary>The organization's JSON-LD node ID, shared by every page on every language edition.</summary>
	public const string OrganizationId = Url + "#organization";

	/// <summary>The square logo mark, served from the root domain.</summary>
	public const string LogoUrl = Url + "sitefiles/1/logo.svg";

	/// <summary>Magazedia's account on X.</summary>
	public const string XUrl = "https://x.com/magazedia";

	/// <summary>Magazedia's account on Instagram.</summary>
	public const string InstagramUrl = "https://instagram.com/magazedia";

	/// <summary>Magazedia's page on Facebook.</summary>
	public const string FacebookUrl = "https://facebook.com/magazedia";

	/// <summary>Magazedia's blog on Tumblr.</summary>
	public const string TumblrUrl = "https://magazedia.tumblr.com/";

	/// <summary>Magazedia's channel on YouTube.</summary>
	public const string YouTubeUrl = "https://youtube.com/@magazedia";

	/// <summary>Magazedia's account on Pinterest.</summary>
	public const string PinterestUrl = "https://pinterest.com/magazedia";

	/// <summary>Every official profile, in footer order: the organization's <c>sameAs</c> list.</summary>
	public static IReadOnlyList<string> Profiles { get; } = [XUrl, InstagramUrl, FacebookUrl, TumblrUrl, YouTubeUrl, PinterestUrl];

	/// <summary>
	/// Builds the publisher reference for a page's JSON-LD: the organization's node ID with its name, so every page
	/// points at the one organization the home page describes in full.
	/// </summary>
	/// <param name="SiteName">The organization's name.</param>
	/// <returns>A JSON-LD object naming the organization by <see cref="OrganizationId"/>.</returns>
	public static Dictionary<string, string> PublisherReference(string SiteName) =>
		new() { ["@type"] = "Organization", ["@id"] = OrganizationId, ["name"] = SiteName };

	/// <summary>
	/// Builds the home page's JSON-LD: the organization, with its logo and official profiles, and the language edition
	/// as a <c>WebSite</c> it publishes.
	/// </summary>
	/// <param name="HomeUrl">The canonical URL of this language edition's home page.</param>
	/// <param name="Culture">The language edition's culture code, such as <c>en</c>.</param>
	/// <param name="SiteName">The organization's name.</param>
	/// <param name="Description">The language edition's description, or <see langword="null"/> to omit it.</param>
	/// <returns>HTML-safe JSON-LD for a script data block.</returns>
	public static string BuildHomeJsonLd(string HomeUrl, string Culture, string SiteName, string? Description)
	{
		Dictionary<string, object> Organization = new()
		{
			["@type"] = "Organization", ["@id"] = OrganizationId, ["name"] = SiteName, ["url"] = Url,
			["logo"] = new Dictionary<string, string> { ["@type"] = "ImageObject", ["url"] = LogoUrl },
			["sameAs"] = Profiles
		};
		Dictionary<string, object> WebSite = new()
		{
			["@type"] = "WebSite", ["@id"] = HomeUrl + "#website", ["url"] = HomeUrl, ["name"] = SiteName,
			["inLanguage"] = Culture, ["publisher"] = new Dictionary<string, string> { ["@id"] = OrganizationId }
		};
		if (!string.IsNullOrWhiteSpace(Description)) WebSite["description"] = Description;

		// The default encoder escapes <, > and &, so the result is safe inside <script type="application/ld+json">.
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["@context"] = "https://schema.org", ["@graph"] = new object[] { Organization, WebSite }
		});
	}
}
