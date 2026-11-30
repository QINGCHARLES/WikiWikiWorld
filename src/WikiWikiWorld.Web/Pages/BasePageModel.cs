using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Net.Http.Headers;

namespace WikiWikiWorld.Web.Pages;

/// <summary>
/// Base class for all page models, providing common functionality for site context and metadata.
/// </summary>
public abstract class BasePageModel : PageModel
{
	/// <summary>
	/// Gets the service used to resolve the current site and culture.
	/// </summary>
	protected SiteResolverService SiteResolverService { get; }

	/// <summary>
	/// Initializes a new instance of the <see cref="BasePageModel"/> class.
	/// </summary>
	/// <param name="SiteResolverService">The service used to resolve site context.</param>
	protected BasePageModel(SiteResolverService SiteResolverService)
	{
		this.SiteResolverService = SiteResolverService;
	}

	/// <summary>
	/// Gets the current Site ID resolved from the request.
	/// </summary>
	public int SiteId { get; private set; }

	/// <summary>
	/// Gets the display name of the current site resolved from the request.
	/// </summary>
	public string SiteName { get; private set; } = string.Empty;

	/// <summary>
	/// Gets the current Culture resolved from the request.
	/// </summary>
	public string Culture { get; private set; } = string.Empty;

	/// <summary>
	/// Gets or sets the meta description for the page.
	/// </summary>
	public string MetaDescription { get; set; } = string.Empty;

	/// <summary>Gets the sharing metadata for this public page, when the handler opts in.</summary>
	public SharePreview? ShareCard { get; private set; }

	/// <summary>Sets the share card and allows HTTPS compression if the anonymous request passed the middleware gate.</summary>
	/// <param name="Preview">The canonical public preview for this page.</param>
	protected void SetShareCard(SharePreview Preview)
	{
		ShareCard = Preview;
		Response.Headers.AppendCommaSeparatedValues(HeaderNames.Vary, HeaderNames.AcceptEncoding);
		if (HttpContext.Features.Get<IHttpsCompressionFeature>() is { } Compression)
		{
			Compression.Mode = HttpsCompressionMode.Compress;
		}
	}

	/// <summary>
	/// Gets or sets a value indicating whether search engines should index this page.
	/// </summary>
	public bool AllowSearchEngineIndexingOfPage { get; set; } = true;

	/// <summary>
	/// Gets or sets the URL of the header image for the page.
	/// </summary>
	public string? HeaderImage { get; set; }

	/// <summary>
	/// Gets or sets the header image's <c>srcset</c> of display sizes, or <see langword="null"/> to use the original alone.
	/// </summary>
	public string? HeaderImageSrcSet { get; set; }

	/// <summary>
	/// Gets or sets the header image's vertical focus ("top", "center" or "bottom"); <see langword="null"/> keeps the default top framing.
	/// </summary>
	public string? HeaderImageFocus { get; set; }

	/// <summary>
	/// Gets a value indicating whether the page can execute on a culture-selector root domain without a content culture.
	/// </summary>
	protected virtual bool AllowsCultureSelectorRootDomain => false;

	/// <summary>
	/// Resolves the site and content culture for the page. On a culture-selector root domain (such as the bare
	/// <c>magazedia.com</c>) with no default culture, a page that has not opted in through
	/// <see cref="AllowsCultureSelectorRootDomain"/> has no content to show, so the request ends as a plain-text 404.
	/// </summary>
	/// <remarks>
	/// Crawlers and attack scanners probe such domains for paths like <c>/wp-login.php</c> and <c>/.env</c>; before this,
	/// each probe threw in <see cref="SiteResolverService.ResolveSiteAndCulture"/> and answered 500. The 404 is written here,
	/// with status-code re-execution switched off, because the site's not-found page needs a content culture too.
	/// </remarks>
	/// <param name="Context">The page handler context; its <c>Result</c> is set to the 404 when the page cannot run.</param>
	/// <exception cref="InvalidOperationException">Thrown when the host matches no configured site, or a culture subdomain is missing on a site that has no culture selector or default culture.</exception>
	public override void OnPageHandlerExecuting(PageHandlerExecutingContext Context)
	{
		base.OnPageHandlerExecuting(Context);

		(int ResolvedSiteId, string ResolvedCulture, bool IsCultureSelectorRootDomain) = this.SiteResolverService.ResolveSiteAndCultureWithRootCheck();
		if (IsCultureSelectorRootDomain && string.IsNullOrEmpty(ResolvedCulture) && !AllowsCultureSelectorRootDomain)
		{
			if (Context.HttpContext.Features.Get<IStatusCodePagesFeature>() is { } StatusCodePages)
				StatusCodePages.Enabled = false;
			Context.Result = new ContentResult { StatusCode = StatusCodes.Status404NotFound, Content = "Not found.", ContentType = "text/plain; charset=utf-8" };
			return;
		}

		this.SiteId = ResolvedSiteId;
		this.Culture = ResolvedCulture;
		this.SiteName = this.SiteResolverService.GetSite(this.SiteId)?.SiteName ?? string.Empty;
	}
}
