namespace WikiWikiWorld.Web.Configuration;

/// <summary>
/// A site's designated copyright agent, exactly as registered in the US Copyright Office's DMCA directory.
/// </summary>
/// <remarks>US law ties the site's protection to showing these details, so change them here and in the directory together.</remarks>
public sealed class CopyrightAgentInfo
{
	/// <summary>Gets or sets the registered service provider's name.</summary>
	public string ServiceProvider { get; set; } = string.Empty;

	/// <summary>Gets or sets the agent's name or role.</summary>
	public string Name { get; set; } = string.Empty;

	/// <summary>Gets or sets the registered street address, which the provider and agent share, one entry per line.</summary>
	public string[] AddressLines { get; set; } = [];

	/// <summary>Gets or sets the agent's phone number in international form, with spaces only between groups.</summary>
	public string Phone { get; set; } = string.Empty;

	/// <summary>Gets or sets the agent's email address.</summary>
	public string Email { get; set; } = string.Empty;

	/// <summary>Gets or sets the registration number, such as "DMCA-1234567".</summary>
	public string DesignationNumber { get; set; } = string.Empty;

	/// <summary>Gets whether every detail is present; an incomplete agent must never be published.</summary>
	public bool IsComplete => AddressLines.Length > 0
		&& !new[] { ServiceProvider, Name, Phone, Email, DesignationNumber }.Concat(AddressLines).Any(string.IsNullOrWhiteSpace);
}
