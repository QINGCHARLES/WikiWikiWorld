using System.Collections.Concurrent;

namespace WikiWikiWorld.Web.Services;

/// <summary>Versions home grids and rendered articles together when linked content changes in an edition.</summary>
public sealed class EditionCacheVersions
{
	private readonly ConcurrentDictionary<(int SiteId, string Culture), long> Versions = new();

	/// <summary>Supplies the cache-key version to capture before reading dependent content.</summary>
	/// <param name="SiteId">The site serving the request.</param>
	/// <param name="Culture">The requested content culture.</param>
	/// <returns>The edition's version, initially zero.</returns>
	public long GetVersion(int SiteId, string Culture) => Versions.GetValueOrDefault((SiteId, Culture));

	/// <summary>Advances the edition after a committed change. In-flight reads can only populate their original version.</summary>
	/// <param name="SiteId">The affected article's site.</param>
	/// <param name="Culture">The affected article's content culture.</param>
	public void Invalidate(int SiteId, string Culture) => Versions.AddOrUpdate((SiteId, Culture), 1, static (_, v) => v + 1);
}
