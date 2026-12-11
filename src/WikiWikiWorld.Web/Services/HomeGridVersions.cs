using System.Collections.Concurrent;

namespace WikiWikiWorld.Web.Services;

/// <summary>Tracks the last article deletion per edition so later requests skip every older home-grid snapshot.</summary>
public sealed class HomeGridVersions
{
	private readonly ConcurrentDictionary<(int SiteId, string Culture), long> Versions = new();

	/// <summary>Supplies the cache-key version to capture before reading the grid from the database.</summary>
	/// <param name="SiteId">The site serving the grid.</param>
	/// <param name="Culture">The grid's content culture.</param>
	/// <returns>The edition's version, initially zero.</returns>
	public long GetVersion(int SiteId, string Culture) => Versions.GetValueOrDefault((SiteId, Culture));

	/// <summary>Advances the edition after a committed deletion. In-flight reads can only populate their original version.</summary>
	/// <param name="SiteId">The deleted article's site.</param>
	/// <param name="Culture">The deleted article's content culture.</param>
	public void Invalidate(int SiteId, string Culture) => Versions.AddOrUpdate((SiteId, Culture), 1, static (_, v) => v + 1);
}
