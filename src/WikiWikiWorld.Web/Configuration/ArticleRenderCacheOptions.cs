using System.ComponentModel.DataAnnotations;

namespace WikiWikiWorld.Web.Configuration;

/// <summary>Startup limits for shared article bodies, independent of the home grid and other caches.</summary>
public sealed class ArticleRenderCacheOptions
{
	/// <summary>Configuration section bound at startup.</summary>
	public const string SectionName = "ArticleRenderCache";

	/// <summary>Absolute freshness window in seconds. Zero disables reuse.</summary>
	[Range(0, int.MaxValue)]
	public int LifetimeSeconds { get; set; } = 300;

	/// <summary>Estimated entry budget in binary megabytes. Zero disables reuse.</summary>
	[Range(0, int.MaxValue)]
	public int MaxSizeMiB { get; set; } = 64;

	/// <summary>Converts the configured budget to the cache's estimated byte units.</summary>
	internal long MaxSizeBytes => MaxSizeMiB * 1024L * 1024;
}
