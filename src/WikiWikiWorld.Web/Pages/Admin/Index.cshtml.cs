using Microsoft.AspNetCore.Authorization;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Pages.Admin;

/// <summary>Provides the entry point to the administrator workspace.</summary>
/// <param name="SiteResolverService">Resolves the current site and language for the workspace.</param>
/// <param name="Permissions">Limits counts to queues this administrator may open.</param>
/// <param name="Domains">Reads pending link proposals across sites.</param>
/// <param name="Downloads">Counts submissions for this site.</param>
/// <param name="Context">Resolves the decorative Magazedia covers using the article grid lookup.</param>
[Authorize(Policy = nameof(Permission.UseAdminTools))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndexModel(SiteResolverService SiteResolverService, PermissionService Permissions,
	TrustedLinkDomainService Domains, DownloadAdminService Downloads, WikiWikiWorldDbContext Context) : BasePageModel(SiteResolverService)
{
	/// <summary>Gets the global proposal count, or zero without review access.</summary>
	public int PendingDomains { get; private set; }

	/// <summary>Gets this site's new uploads, or zero without download access.</summary>
	public int SubmittedUploads { get; private set; }

	/// <summary>Gets the available artwork in stacking order, omitting missing file revisions.</summary>
	internal IReadOnlyList<CoverArticleLookup.Image> Covers { get; private set; } = [];

	/// <summary>Loads the review totals and resolves the masthead artwork in the current edition.</summary>
	/// <param name="CancellationToken">Cancels the reads if the administrator leaves the page.</param>
	/// <returns>A task that completes when the overview is ready.</returns>
	public async Task OnGetAsync(CancellationToken CancellationToken)
	{
		if (await Permissions.HasPermissionAsync(User, Permission.ReviewTrustedLinkDomains, CancellationToken))
		{
			PendingDomains = await Domains.CountPendingAsync(CancellationToken);
		}
		if (await Permissions.HasPermissionAsync(User, Permission.ManageDownloads, CancellationToken))
		{
			SubmittedUploads = await Downloads.CountSubmittedAsync(CancellationToken);
		}

		if (SiteId == MagazediaIdentity.SiteId)
		{
			string[] Slugs = ["cover-of-the-face-no-54-march-1993", "cover-of-monocle-issue-45-july-august-2011", "cover-of-the-new-yorker-28-february-1925"];
			Dictionary<string, CoverArticleLookup.Cover> Artwork = await CoverArticleLookup.FindCoversAsync(
				Context, SiteId, Culture, [.. Slugs], CancellationToken);
			Covers = [.. Slugs.Select(s => Artwork.GetValueOrDefault(s)?.Image).OfType<CoverArticleLookup.Image>()];
		}
	}
}
