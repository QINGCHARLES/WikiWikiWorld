using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Shares the session cookie between the language editions of one site, so logging in on <c>en.magazedia.com</c> also
/// logs in <c>ja.magazedia.com</c>. Sites with a single address, and the login site, keep a cookie only they receive.
/// </summary>
/// <param name="Sites">The configured sites and their domains.</param>
/// <remarks>Setting the domain here rather than when signing in also covers the renewals and deletions the cookie handler makes itself.</remarks>
public sealed class SharedSiteCookieManager(IOptions<SiteConfiguration> Sites) : ICookieManager
{
	/// <summary>Reads and writes the cookie, splitting it when it is too long for one.</summary>
	private readonly ChunkingCookieManager Inner = new();

	/// <inheritdoc/>
	public string? GetRequestCookie(HttpContext Context, string Key) => Inner.GetRequestCookie(Context, Key);

	/// <inheritdoc/>
	public void AppendResponseCookie(HttpContext Context, string Key, string? Value, CookieOptions Options)
	{
		Options.Domain = FindSharedDomain(Context.Request.Host.Host);
		Inner.AppendResponseCookie(Context, Key, Value, Options);
	}

	/// <inheritdoc/>
	public void DeleteCookie(HttpContext Context, string Key, CookieOptions Options)
	{
		Options.Domain = FindSharedDomain(Context.Request.Host.Host);
		Inner.DeleteCookie(Context, Key, Options);
	}

	/// <summary>Finds the parent domain that a site's editions have in common.</summary>
	/// <param name="Host">The request host, without port.</param>
	/// <returns>The configured parent domain, or <see langword="null"/> when the site has one address or the host is no wiki.</returns>
	private string? FindSharedDomain(string Host) =>
		Sites.Value.Sites
			.Where(s => s.Domains.Count > 1)
			.SelectMany(s => s.Domains)
			.Where(d => Host.Equals(d, StringComparison.OrdinalIgnoreCase) || Host.EndsWith($".{d}", StringComparison.OrdinalIgnoreCase))
			.MinBy(d => d.Length);
}
