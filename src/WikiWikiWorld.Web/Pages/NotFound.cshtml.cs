using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using WikiWikiWorld.Data;

namespace WikiWikiWorld.Web.Pages;

/// <summary>
/// Page model for handling 404 Not Found errors.
/// </summary>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <remarks>
/// The status code pages re-execute the original request here, keeping its method, so a refused POST (such as a
/// rate-limited sign-in) arrives as a POST. The page changes nothing, so it skips antiforgery validation: the
/// original form's token may no longer match by the time the error is shown.
/// </remarks>
[IgnoreAntiforgeryToken]
public sealed class NotFoundModel(SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
    /// <summary>
    /// Gets or sets the URL slug that was not found (optional).
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string? UrlSlug { get; set; }

    /// <summary>
    /// Gets the missing slug when it could be an article's address, so the page can offer to create it;
    /// <see langword="null"/> for an empty path or one with more than one segment (a missing file or route).
    /// </summary>
    public string? CreatableSlug =>
        string.IsNullOrWhiteSpace(UrlSlug) || UrlSlug.Contains('/') ? null : UrlSlug;

    /// <summary>
    /// Gets whether this page is explaining a refusal by the sign-in or registration rate limit (HTTP 429) rather
    /// than a missing page. The status code pages re-execute here for every empty error response.
    /// </summary>
    public bool IsTooManyRequests { get; private set; }

    /// <summary>
    /// Handles the GET request to display the 404 page, or the "too many attempts" message for a re-executed 429.
    /// </summary>
    public void OnGet()
    {
        var Feature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
        IsTooManyRequests = Feature?.OriginalStatusCode == StatusCodes.Status429TooManyRequests;
        if (Feature is not null && !IsTooManyRequests)
        {
            // If the request was rewritten to Article/View, the real slug is in the query string
            if (Feature.OriginalPath.StartsWith("/Article/View", StringComparison.OrdinalIgnoreCase))
            {
                var Query = QueryHelpers.ParseQuery(Feature.OriginalQueryString);
                if (Query.TryGetValue("UrlSlug", out var Slug))
                {
                    UrlSlug = Slug;
                }
            }

            // Fallback: If UrlSlug is still null (wasn't rewritten or query param missing), use the path
            if (string.IsNullOrEmpty(UrlSlug))
            {
                string Path = Feature.OriginalPath;
                if (Path.StartsWith('/'))
                {
                    Path = Path[1..];
                }
                UrlSlug = Path;
            }
        }
    }

    /// <summary>
    /// Handles a re-executed POST. A rate-limited login or registration gets the same "too many attempts" page
    /// as <see cref="OnGet"/>; any other refused POST keeps the plain 400 it got before this handler existed.
    /// </summary>
    /// <returns>The page for a 429, otherwise an empty 400.</returns>
    public IActionResult OnPost()
    {
        OnGet();
        return IsTooManyRequests ? Page() : BadRequest();
    }
}
