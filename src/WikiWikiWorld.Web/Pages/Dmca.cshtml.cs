using Microsoft.AspNetCore.Mvc;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Pages;

/// <summary>
/// Page model for the copyright page: the site's registered agent, and how to send a notice or counter-notice.
/// </summary>
/// <param name="SiteResolverService">Resolves the current site and its copyright agent.</param>
public sealed class DmcaModel(SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Gets the current site's copyright agent, set by <see cref="OnGet(string?)"/> before the page is shown.
	/// </summary>
	public CopyrightAgentInfo Agent { get; private set; } = null!;

	/// <summary>
	/// Gets whether the reader asked for the agent's postal address and phone number.
	/// </summary>
	public bool ShowAgentDetails { get; private set; }

	/// <summary>
	/// Gets a link that starts an email to the agent that sets out each part of a valid notice.
	/// </summary>
	public string NoticeEmailUrl => $"mailto:{Agent.Email}?subject={Uri.EscapeDataString($"Copyright notice for {SiteName}")}&body={Uri.EscapeDataString(NoticeTemplate)}";

	/// <summary>
	/// The email's starting text, covering the six parts that 17 U.S.C. § 512(c)(3) asks for.
	/// </summary>
	private static readonly string NoticeTemplate = string.Join("\r\n\r\n",
		"The copyrighted work:",
		"The address (URL) of each page, image or download to remove:",
		"My name, postal address, phone number and email address:",
		"I believe in good faith that this use is not authorized by the copyright owner, its agent or the law.",
		"The information in this notice is accurate and, under penalty of perjury, I am the copyright owner or am authorized to act for the owner.",
		"Signature (type your full name):");

	/// <summary>
	/// Shows the page for a site with a registered agent.
	/// </summary>
	/// <param name="AgentDetails">"show" to include the agent's postal address and phone number.</param>
	/// <returns>The page, or "not found" for a site without an agent, since a notice would have nowhere to go.</returns>
	public IActionResult OnGet(string? AgentDetails)
	{
		if (SiteResolverService.GetSite(SiteId)?.CopyrightAgent is not { } SiteAgent) return NotFound();

		Agent = SiteAgent;
		ShowAgentDetails = AgentDetails == "show";
		AllowSearchEngineIndexingOfPage = false;
		return Page();
	}
}
