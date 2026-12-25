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

	/// <summary>Gets or sets how long changed URLs are collected before they are sent, in seconds.</summary>
	[Range(10, 86_400)]
	public int BatchIntervalSeconds { get; set; } = 300;

	/// <summary>
	/// Gets or sets how many words an edit must add or remove to be announced, unless it completes a stub or adds a
	/// download. Separator and punctuation repairs reach the high thirties; new paragraphs start at about 40.
	/// </summary>
	[Range(1, 10_000)]
	public int MinChangedWords { get; set; } = 40;

	/// <summary>
	/// Gets or sets how many URLs one host may announce in any 24 hours. Pages over the limit wait for room.
	/// </summary>
	[Range(1, 10_000)]
	public int DailyLimit { get; set; } = 1_000;

	/// <summary>
	/// Gets or sets how much of <see cref="DailyLimit"/> stubs may use. The rest is kept for full articles, downloads,
	/// renames and deletions, so a bulk import of covers in the morning cannot hold up an article finished later.
	/// </summary>
	[Range(0, 10_000)]
	public int DailyStubLimit { get; set; } = 500;

	/// <summary>
	/// Gets or sets the file that remembers what was announced in the last 24 hours and what is waiting, so a restart
	/// neither repeats notices nor resets the limit. Set at startup to a file in the data folder.
	/// </summary>
	public string StatePath { get; set; } = string.Empty;

	/// <summary>Gets a value indicating whether a key is configured, which turns submissions on.</summary>
	public bool IsEnabled => !string.IsNullOrWhiteSpace(Key);
}
