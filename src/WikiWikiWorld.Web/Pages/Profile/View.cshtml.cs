using Microsoft.AspNetCore.Identity;

namespace WikiWikiWorld.Web.Pages.Profile;

/// <summary>
/// Shows the contributor’s identity, authored profile article and most recent public activity at <c>/@user</c>.
/// </summary>
/// <param name="ProfileService">Loads the profile header and overview data.</param>
/// <param name="UserManager">Resolves the owner when the site has no user article yet.</param>
/// <param name="Revisions">Provisions the user article on first visit if registration did not create it.</param>
/// <param name="ArticleRenderer">Renders the user's profile article with the full wiki pipeline.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class ViewModel(
	ProfileService ProfileService,
	UserManager<User> UserManager,
	ArticleRevisionService Revisions,
	IArticleRenderer ArticleRenderer,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Gets or sets the user name from the route.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string Username { get; set; } = string.Empty;

	/// <summary>
	/// Gets the shared header data; set by <see cref="OnGetAsync"/> before the page renders.
	/// </summary>
	public ProfileHeader Header { get; private set; } = null!;

	/// <summary>
	/// Gets the overview data; set by <see cref="OnGetAsync"/> before the page renders.
	/// </summary>
	public ProfileOverview Overview { get; private set; } = null!;

	/// <summary>
	/// Gets the rendered profile article HTML, or <see langword="null"/> when the user has not written one.
	/// </summary>
	public string? ProfileArticleHtml { get; private set; }

	/// <summary>One-time feedback for the editor who saved this user page.</summary>
	public IReadOnlyList<string> SaveWarnings { get; private set; } = [];

	/// <summary>
	/// Canonicalizes profile links, retries missing user-page creation and renders the authored profile.
	/// </summary>
	/// <param name="CancellationToken">The request-aborted token.</param>
	/// <returns>The profile, a redirect to the canonical path or fallback editor, or a missing-user result.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		ProfileHeader? LoadedHeader = await ProfileService.GetHeaderAsync(Username, User, SiteId, CancellationToken);
		if (LoadedHeader is null)
		{
			return NotFound();
		}

		Header = LoadedHeader;
		if (!string.Equals(Request.Path.Value, Header.ProfilePath, StringComparison.Ordinal))
			return LocalRedirectPermanent($"/@{Uri.EscapeDataString(Header.UserName)}{Request.QueryString}");

		if (!Header.HasProfileArticle)
		{
			User? Owner = await UserManager.FindByIdAsync(Header.UserId.ToString());
			if (Owner is null)
				return NotFound();

			ArticleRevision? Provisioned = await Revisions.TryEnsureUserArticleAsync(SiteId, Culture, Owner, CancellationToken);
			if (Provisioned is null && Header.IsOwner)
				return Redirect($"/Article/CreateEdit?urlslug={Uri.EscapeDataString($"@{Header.UserName}")}");

			if (Provisioned is not null)
				Header = Header with { HasProfileArticle = true };
		}

		SaveWarnings = ArticleSaveWarnings.Consume(TempData, $"@{Header.UserName}");
		Overview = await ProfileService.GetOverviewAsync(Header, CancellationToken);

		if (Overview.ProfileArticle is { } ProfileArticle)
		{
			RenderedArticle Rendered = await ArticleRenderer.RenderAsync(
				ProfileArticle,
				SiteId,
				Culture,
				$"{Header.ProfilePath}/edit",
				CancellationToken,
				IncludeHeadingAnchors: false);
			ProfileArticleHtml = Rendered.Html;
		}

		MetaDescription = Header.Summary ?? $"{Header.UserName}'s contributor profile: {Header.Stats.EditCount.ToString("N0", CultureInfo.InvariantCulture)} edits, {Header.Stats.ArticlesStartedCount.ToString("N0", CultureInfo.InvariantCulture)} articles started.";

		// Accounts with no edits and no profile article are thin pages; keep them out of search indexes.
		AllowSearchEngineIndexingOfPage = Header.Stats.EditCount > 0 || Header.IsProfileArticleWritten;

		return Page();
	}
}
