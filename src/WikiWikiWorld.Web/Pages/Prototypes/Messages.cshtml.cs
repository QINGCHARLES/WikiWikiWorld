namespace WikiWikiWorld.Web.Pages.Prototypes;

/// <summary>Shows fictional correspondence without loading accounts or private conversations.</summary>
/// <param name="SiteResolverService">Supplies the edition for the shared site layout.</param>
/// <param name="Environment">Limits the comparison to development.</param>
public sealed class MessagesModel(SiteResolverService SiteResolverService, IWebHostEnvironment Environment)
	: BasePageModel(SiteResolverService)
{
	/// <summary>Limits the sample thread to the English development edition.</summary>
	/// <returns>The design comparison or a 404 outside development.</returns>
	public IActionResult OnGet()
	{
		AllowSearchEngineIndexingOfPage = false;
		return Environment.IsDevelopment() && SiteId == 1 && Culture == "en" ? Page() : NotFound();
	}

	/// <summary>Renders a sample draft without storing or sending any messages.</summary>
	/// <param name="Message">Markdown typed into the sample reply.</param>
	/// <param name="Markdown">The same restricted renderer used for real messages.</param>
	/// <returns>Sanitized JSON preview, or an error for unavailable or invalid drafts.</returns>
	public IActionResult OnPostPreview([FromForm] string? Message, [FromServices] IMarkdownPipelineFactory Markdown)
	{
		if (!Environment.IsDevelopment() || SiteId != 1 || Culture != "en") return NotFound();
		if (string.IsNullOrWhiteSpace(Message) || Message.Length > PrivateMessagingService.MaxMessageLength) return BadRequest();
		return new JsonResult(Markdown.RenderUserContentMarkdown(Message));
	}
}
