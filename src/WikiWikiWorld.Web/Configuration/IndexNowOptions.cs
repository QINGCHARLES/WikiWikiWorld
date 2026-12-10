using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.Configuration;

/// <summary>
/// Settings for telling search engines about changed pages through the IndexNow protocol (https://www.indexnow.org).
/// </summary>
/// <remarks>
/// IndexNow is off while <see cref="Key"/> is empty, which is the case outside production. The key is not a secret:
/// every content host serves it at <c>/{key}.txt</c> so the search engines can check that submissions come from the site.
/// </remarks>
public sealed class IndexNowOptions
{
	/// <summary>The configuration section these settings bind to.</summary>
	public const string SectionName = "IndexNow";

	/// <summary>
	/// Gets or sets the site's IndexNow key: 8 to 128 letters, digits or dashes. Empty turns IndexNow off.
	/// </summary>
	[RegularExpression("^[A-Za-z0-9-]{8,128}$", ErrorMessage = "The IndexNow key must be 8 to 128 letters, digits or dashes.")]
	public string? Key { get; set; }

	/// <summary>
	/// Gets or sets the URL batches are posted to. The shared endpoint passes them on to every participating search engine.
	/// </summary>
	[Required]
	[Url]
	public string Endpoint { get; set; } = "https://api.indexnow.org/indexnow";

	/// <summary>
	/// Gets or sets how long changed URLs are collected before they are sent, in seconds. The protocol asks for at
	/// least 5 minutes between submissions of the same URL, so a page saved several times in a row is sent once.
	/// </summary>
	[Range(10, 86_400)]
	public int BatchIntervalSeconds { get; set; } = 300;

	/// <summary>Gets a value indicating whether a key is configured, which turns submissions on.</summary>
	public bool IsEnabled => !string.IsNullOrWhiteSpace(Key);
}
