using System.Diagnostics.Metrics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>Shares published article bodies across requests while leaving request-specific Razor output uncached.</summary>
/// <param name="Renderer">Scoped renderer used for cache misses and dynamic pages.</param>
/// <param name="Cache">Dedicated singleton cache with its own size budget and metrics.</param>
/// <param name="Options">Startup limits for article reuse.</param>
/// <param name="Versions">Edition invalidation after committed changes to linked content.</param>
/// <param name="Domains">Live link policy used by the Markdown pipeline.</param>
public sealed class CachedArticleRenderer(
	ArticleRenderer Renderer,
	[FromKeyedServices(ArticleRenderCacheOptions.SectionName)] MemoryCache Cache,
	IOptions<ArticleRenderCacheOptions> Options,
	EditionCacheVersions Versions,
	TrustedLinkDomainList Domains) : IArticleRenderer
{
	/// <summary>Builds a named, size-limited cache without imposing entry sizes on unrelated IMemoryCache users.</summary>
	/// <param name="Services">Root services supplying options and the standard cache metrics infrastructure.</param>
	/// <param name="Key">The registered cache name.</param>
	/// <returns>A container-owned cache whose size units are estimated bytes.</returns>
	internal static MemoryCache CreateCache(IServiceProvider Services, object? Key)
	{
		ArticleRenderCacheOptions Settings = Services.GetRequiredService<IOptions<ArticleRenderCacheOptions>>().Value;
		MemoryCacheOptions Limits = new()
		{
			Name = ArticleRenderCacheOptions.SectionName,
			SizeLimit = Settings.MaxSizeBytes,
			TrackStatistics = true
		};
		return new MemoryCache(Limits, Services.GetRequiredService<ILoggerFactory>(), Services.GetRequiredService<IMeterFactory>());
	}

	/// <inheritdoc/>
	public async Task<RenderedArticle> RenderAsync(
		ArticleRevision Revision, int SiteId, string Culture, string EditUrl,
		CancellationToken CancellationToken, int CategoryPage = 1, bool IncludeHeadingAnchors = true)
	{
		CancellationToken.ThrowIfCancellationRequested();
		ArticleRenderCacheOptions Settings = Options.Value;
		if (Settings.LifetimeSeconds == 0 || Settings.MaxSizeMiB == 0 || !IncludeHeadingAnchors || CategoryPage != 1
			|| Revision is not { Type: ArticleType.Article, IsCurrent: true, Id: > 0, DateDeleted: null }
			|| Revision.Text.Contains("{{DownloadsBox", StringComparison.OrdinalIgnoreCase)
			|| Revision.Text.Contains("{{CategoryMembers", StringComparison.OrdinalIgnoreCase))
		{
			return await Renderer.RenderAsync(Revision, SiteId, Culture, EditUrl, CancellationToken, CategoryPage, IncludeHeadingAnchors);
		}

		// Capture versions before enrichment so a concurrent invalidation cannot publish old data under a new key.
		var Key = (SiteId, Culture, CultureInfo.CurrentUICulture.Name, Revision.Id, EditUrl,
			Versions.GetVersion(SiteId, Culture), Domains.Version);
		if (Cache.TryGetValue(Key, out RenderedArticle? Hit) && Hit is not null)
			return Hit;

		RenderedArticle Result = await Renderer.RenderAsync(Revision, SiteId, Culture, EditUrl, CancellationToken);
		CancellationToken.ThrowIfCancellationRequested();

		// Charge the UTF-16 HTML plus a source-length allowance for extracted facts and fixed entry overhead.
		long EstimatedBytes = 1024L + sizeof(char) * ((long)Result.Html.Length + Revision.Text.Length);
		if (EstimatedBytes <= Settings.MaxSizeBytes)
		{
			Cache.Set(Key, Result, new MemoryCacheEntryOptions
			{
				Size = EstimatedBytes,
				AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Settings.LifetimeSeconds)
			});
		}
		return Result;
	}
}
