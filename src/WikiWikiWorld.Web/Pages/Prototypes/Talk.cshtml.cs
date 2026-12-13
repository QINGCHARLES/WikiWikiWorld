using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Pages.Prototypes;

/// <summary>Previews article discussions with fictional posts and the local edition’s magazine artwork.</summary>
/// <param name="Context">Resolves the current file revisions for the sample article.</param>
/// <param name="SiteResolverService">Supplies the shared layout’s site and language.</param>
/// <param name="Environment">Keeps the preview off public sites.</param>
public sealed class TalkModel(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService,
	IWebHostEnvironment Environment) : BasePageModel(SiteResolverService)
{
	/// <summary>Available artwork keyed by file slug. Missing artwork is omitted from the preview.</summary>
	public IReadOnlyDictionary<string, string> Images { get; private set; } = new Dictionary<string, string>();

	/// <summary>Renders a draft with the same Markdown rules as a discussion post, without saving it.</summary>
	/// <param name="Message">Draft body entered in the development composer.</param>
	/// <param name="Markdown">The application's user-content renderer.</param>
	/// <returns>Safe post markup for the local preview, or an error for unavailable or invalid drafts.</returns>
	public IActionResult OnPostPreview([FromForm] string? Message, [FromServices] IMarkdownPipelineFactory Markdown)
	{
		if (!Environment.IsDevelopment() || SiteId != 1 || Culture != "en")
			return NotFound();

		if (string.IsNullOrWhiteSpace(Message) || Message.Length > 10_000)
			return BadRequest();

		return Content(Markdown.RenderUserContentMarkdown(Message), "text/html; charset=utf-8");
	}

	/// <summary>Collects the masthead and covers in one read without loading or modifying any discussions.</summary>
	/// <param name="CancellationToken">Cancels the file lookup if the browser leaves.</param>
	/// <returns>The English Magazedia preview in Development, or a 404 elsewhere.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		if (!Environment.IsDevelopment() || SiteId != 1 || Culture != "en")
			return NotFound();

		AllowSearchEngineIndexingOfPage = false;
		string[] Slugs =
		[
			"the-new-yorker-logo",
			"cover-of-the-new-yorker-march-29-1976",
			"cover-of-the-new-yorker-28-february-1925",
			"cover-of-the-new-yorker-23-february-2-march-2015"
		];
		Images = await Context.ArticleRevisions
			.Where(a => a.SiteId == SiteId && a.Culture == Culture && a.IsCurrent &&
				a.Type == ArticleType.File && Slugs.Contains(a.UrlSlug))
			.Join(Context.FileRevisions.Where(f => f.IsCurrent == true),
				a => a.CanonicalFileId, f => f.CanonicalFileId,
				(a, f) => new { a.UrlSlug, f.CanonicalFileId, f.Id, f.Filename })
			.ToDictionaryAsync(x => x.UrlSlug,
				x => ImageUrlHelper.BuildImageUrl(SiteId, x.CanonicalFileId, x.Id, x.Filename),
				CancellationToken);
		return Page();
	}
}
