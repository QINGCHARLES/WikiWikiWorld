using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises the shared cache with the real Markdown pipeline and revision workflows.</summary>
public sealed class ArticleRenderCacheTests : IDisposable
{
	private readonly WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
		.UseSqlite("Data Source=:memory:").Options);
	private readonly ArticleRenderCacheOptions Settings = new() { MaxSizeMiB = 1 };
	private readonly EditionCacheVersions Versions = new();
	private readonly TrustedLinkDomainList Domains = new();
	private readonly ServiceProvider Services;
	private readonly MemoryCache Cache;
	private readonly ArticleRevision Revision = new()
	{
		CanonicalArticleId = Guid.NewGuid(), SiteId = 1, Culture = "en", Title = "Example", UrlSlug = "example",
		Type = ArticleType.Article, Text = "Original [link](https://example.test/page)", RevisionReason = "Test",
		CreatedByUserId = Guid.NewGuid(), DateCreated = DateTimeOffset.UtcNow.AddDays(-1), IsCurrent = true
	};

	/// <summary>Creates an isolated edition with a persisted current revision and a one-MiB cache.</summary>
	public ArticleRenderCacheTests()
	{
		Context.Database.OpenConnection();
		Context.Database.EnsureCreated();
		Context.Add(Revision);
		Context.SaveChanges();
		Services = new ServiceCollection().AddLogging().AddMetrics()
			.AddSingleton(Options.Create(Settings))
			.AddKeyedSingleton(ArticleRenderCacheOptions.SectionName, CachedArticleRenderer.CreateCache)
			.BuildServiceProvider();
		Cache = Services.GetRequiredKeyedService<MemoryCache>(ArticleRenderCacheOptions.SectionName);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Services.Dispose();
		Context.Dispose();
	}

	/// <summary>Creates a new request renderer backed by the same link policy.</summary>
	/// <param name="RequestCache">Optional cache with a controlled clock for expiry checks.</param>
	/// <returns>A fresh renderer using the seeded database.</returns>
	private CachedArticleRenderer CreateRenderer(MemoryCache? RequestCache = null) => new(
		new ArticleRenderer(Context, new MarkdownPipelineFactory(Domains), Options.Create(new SiteConfiguration()), TestInfoboxSchemas.Catalog),
		RequestCache ?? Cache, Options.Create(Settings), Versions, Domains);

	/// <summary>Verifies reuse across requests and isolation of edition, edit links and trusted-domain policy.</summary>
	/// <returns>Completes after checking a policy change against the resulting HTML.</returns>
	[Fact]
	public async Task ReusesOnlyMatchingRenderInputs()
	{
		RenderedArticle First = await CreateRenderer().RenderAsync(Revision, 1, "en", "/edit", default);
		Assert.Contains("nofollow", First.Html);
		CachedArticleRenderer Next = CreateRenderer();
		Assert.Same(First, await Next.RenderAsync(Revision, 1, "en", "/edit", default));
		Assert.NotSame(First, await Next.RenderAsync(Revision, 2, "en", "/edit", default));
		Assert.NotSame(First, await Next.RenderAsync(Revision, 1, "ja", "/edit", default));
		Assert.NotSame(First, await Next.RenderAsync(Revision, 1, "en", "/other", default));
		Assert.Equal(1, Cache.GetCurrentStatistics()!.TotalHits);
		Assert.Equal(4, Cache.GetCurrentStatistics()!.TotalMisses);
		Domains.Replace(["example.test"]);
		Assert.DoesNotContain("nofollow", (await Next.RenderAsync(Revision, 1, "en", "/edit", default)).Html);
	}

	/// <summary>Two editors read the same revision. Only the first conditional edit may commit.</summary>
	/// <returns>Completes after checking the winning revision remains current.</returns>
	[Fact]
	public async Task StaleEditLeavesWinningRevisionIntact()
	{
		ArticleRevisionService Service = new(Context, NullLogger<ArticleRevisionService>.Instance, Versions);
		ArticleRevisionUpdateCommand Edit = new(Revision.UrlSlug, Revision.UrlSlug, 1, "en", Revision.Title,
			null, ArticleType.Article, null, "Winner", "Edit", Revision.CreatedByUserId, Revision.Id);
		ArticleRevision Winner = await Service.UpdateArticleAsync(Edit, default);
		ArticleRevisionWorkflowException Error = await Assert.ThrowsAsync<ArticleRevisionWorkflowException>(
			() => Service.UpdateArticleAsync(Edit with { Text = "Stale" }, default));
		Assert.Equal(ArticleRevisionWorkflowFailureKind.Conflict, Error.Kind);
		Assert.Equal(Winner.Id, await Context.EditionArticles.Where(x => x.IsCurrent && x.UrlSlug == Edit.OriginalUrlSlug)
			.Select(x => x.Id).SingleAsync());
	}

	/// <summary>Exercises the publication grid when a separate issue gains or loses its first cover.</summary>
	/// <returns>Completes after checking rendered tiles across edits with a shared cache.</returns>
	[Fact]
	public async Task IssueCoverChangesRefreshCachedPublicationGrids()
	{
		Guid FileId = Guid.NewGuid();
		Context.FileRevisions.Add(new FileRevision
		{
			CanonicalFileId = FileId, IsCurrent = true, Type = FileType.Image2D, Filename = "test.jpg",
			MimeType = "image/jpeg", FileSizeBytes = 100, ImageWidthPixels = 800, RevisionReason = "Cover",
			SourceAndRevisionReasonCulture = "en", CreatedByUserId = Revision.CreatedByUserId, DateCreated = Revision.DateCreated
		});
		ArticleRevision Parent = Revision with
		{
			Id = 0, CanonicalArticleId = Guid.NewGuid(), UrlSlug = "paper", Title = "Paper",
			Text = "{{CoverGrid\nexample\n}}"
		};
		Context.ArticleRevisions.AddRange(Parent, Parent with
		{
			CanonicalArticleId = Guid.NewGuid(), CanonicalFileId = FileId, Type = ArticleType.File,
			Title = "Cover", UrlSlug = "paper-cover", Text = "Front cover"
		});
		await Context.SaveChangesAsync();
		ArticleRevisionService Service = new(Context, NullLogger<ArticleRevisionService>.Instance, Versions);
		RenderedArticle Before = await CreateRenderer().RenderAsync(Parent, 1, "en", "/edit", default);
		Assert.Contains("cover-grid-placeholder", Before.Html);
		ArticleRevisionUpdateCommand Update = new(Revision.UrlSlug, Revision.UrlSlug, 1, "en", Revision.Title,
			null, ArticleType.Article, null, "{{CoverCarousel CoverImage=file:paper-cover}}", "Cover", Revision.CreatedByUserId);
		await Service.UpdateArticleAsync(Update, default);
		RenderedArticle WithCover = await CreateRenderer().RenderAsync(Parent, 1, "en", "/edit", default);
		Assert.Contains(FileId.ToString(), WithCover.Html);
		Assert.DoesNotContain("cover-grid-placeholder", WithCover.Html);
		await Service.UpdateArticleAsync(Update with { Text = Update.Text + "\n\nNew prose" }, default);
		Assert.Same(WithCover, await CreateRenderer().RenderAsync(Parent, 1, "en", "/edit", default));
		await Service.UpdateArticleAsync(Update with { Text = "No cover" }, default);
		Assert.Contains("cover-grid-placeholder", (await CreateRenderer().RenderAsync(Parent, 1, "en", "/edit", default)).Html);
		Assert.Equal(0, Versions.GetVersion(1, "ja"));
	}

	/// <summary>Checks the revision key on ordinary edits and edition invalidation on moves, reverts and deletion.</summary>
	/// <returns>Completes after confirming old entries are unreachable following committed changes.</returns>
	[Fact]
	public async Task CommittedChangesRefreshTheRightEntries()
	{
		ArticleRevisionService Service = new(Context, NullLogger<ArticleRevisionService>.Instance, Versions);
		CachedArticleRenderer Renderer = CreateRenderer();
		RenderedArticle First = await Renderer.RenderAsync(Revision, 1, "en", "/edit", default);
		ArticleRevisionUpdateCommand Update = new(Revision.UrlSlug, Revision.UrlSlug, 1, "en", Revision.Title,
			null, ArticleType.Article, null, "Changed text", "Edit", Revision.CreatedByUserId);
		ArticleRevision Changed = await Service.UpdateArticleAsync(Update, default);
		Assert.Equal(0, Versions.GetVersion(1, "en"));
		RenderedArticle Second = await Renderer.RenderAsync(Changed, 1, "en", "/edit", default);
		Assert.Contains("Changed text", Second.Html);
		Assert.NotSame(First, Second);
		await Service.UpdateArticleAsync(Update with { NewUrlSlug = "moved" }, default);
		Assert.Equal(1, Versions.GetVersion(1, "en"));
		ArticleRevision Restored = await Service.RevertToPreviousRevisionAsync("moved", Revision.CreatedByUserId, default);
		Assert.Equal(2, Versions.GetVersion(1, "en"));
		Assert.Equal(Changed.Id, Restored.Id);
		Assert.NotSame(Second, await Renderer.RenderAsync(Restored, 1, "en", "/edit", default));
		await Service.DeleteArticleAsync(Restored.UrlSlug, Revision.CreatedByUserId, true, default);
		Assert.Equal(3, Versions.GetVersion(1, "en"));
		Assert.Equal(0, Versions.GetVersion(1, "ja"));
	}

	/// <summary>Ensures dynamic directives, non-article pages, history and previews bypass cache reads and writes.</summary>
	/// <returns>Completes after checking that no cache lookups or entries were recorded.</returns>
	[Fact]
	public async Task DynamicAndNonCurrentRendersBypassCache()
	{
		CachedArticleRenderer Renderer = CreateRenderer();
		foreach (ArticleRevision Other in new[]
		{
			Revision with { IsCurrent = false }, Revision with { Id = 0 }, Revision with { DateDeleted = DateTimeOffset.UtcNow },
			Revision with { Type = ArticleType.User }, Revision with { Type = ArticleType.File },
			Revision with { Type = ArticleType.Category }, Revision with { Text = "{{CategoryMembers SkipLinked}}" },
			Revision with { Text = "{{DownloadsBox abc123}}" }
		})
		{
			await Renderer.RenderAsync(Other, 1, "en", "/edit", default);
		}
		await Renderer.RenderAsync(Revision, 1, "en", "/edit", default, IncludeHeadingAnchors: false);
		await Renderer.RenderAsync(Revision, 1, "en", "/edit", default, CategoryPage: 2);
		Assert.Equal(0, Cache.GetCurrentStatistics()!.TotalMisses);
		Assert.Equal(0, Cache.Count);
	}

	/// <summary>Checks that turning off either limit prevents reads and writes.</summary>
	/// <param name="LifetimeSeconds">Configured expiration window.</param>
	/// <param name="MaxSizeMiB">Configured memory budget.</param>
	/// <returns>Completes after a render with the cache disabled.</returns>
	[Theory]
	[InlineData(0, 1)]
	[InlineData(300, 0)]
	public async Task ZeroDisablesCache(int LifetimeSeconds, int MaxSizeMiB)
	{
		Settings.LifetimeSeconds = LifetimeSeconds;
		Settings.MaxSizeMiB = MaxSizeMiB;
		await CreateRenderer().RenderAsync(Revision, 1, "en", "/edit", default);
		Assert.Equal(0, Cache.GetCurrentStatistics()!.TotalMisses);
		Assert.Equal(0, Cache.Count);
	}

	/// <summary>Verifies that a large result is served without evicting a smaller cached article.</summary>
	/// <returns>Completes after checking the estimated size and the previous entry.</returns>
	[Fact]
	public async Task OversizedArticleIsReturnedWithoutCaching()
	{
		CachedArticleRenderer Renderer = CreateRenderer();
		RenderedArticle Small = await Renderer.RenderAsync(Revision, 1, "en", "/edit", default);
		ArticleRevision Large = Revision with { Id = Revision.Id + 1, Text = new string('x', 300_000) };
		RenderedArticle Result = await Renderer.RenderAsync(Large, 1, "en", "/edit", default);
		Assert.Contains(Large.Text, Result.Html);
		Assert.Equal(1, Cache.Count);
		Assert.InRange(Cache.GetCurrentStatistics()!.CurrentEstimatedSize!.Value, 1, Settings.MaxSizeBytes);
		Assert.Same(Small, await Renderer.RenderAsync(Revision, 1, "en", "/edit", default));
	}

	/// <summary>Advances cache time independently of request scheduling.</summary>
	private sealed class TestClock : Microsoft.Extensions.Internal.ISystemClock
	{
		/// <inheritdoc/>
		public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;
	}

	/// <summary>Checks that a hit just before expiry does not extend the configured lifetime.</summary>
	/// <returns>Completes after rendering again beyond the lifetime.</returns>
	[Fact]
	public async Task ExpiresAfterConfiguredLifetime()
	{
		Settings.LifetimeSeconds = 30;
		TestClock Clock = new();
		using MemoryCache TimedCache = new(new MemoryCacheOptions { Clock = Clock });
		CachedArticleRenderer Renderer = CreateRenderer(TimedCache);
		RenderedArticle First = await Renderer.RenderAsync(Revision, 1, "en", "/edit", default);
		Clock.UtcNow = Clock.UtcNow.AddSeconds(29);
		Assert.Same(First, await Renderer.RenderAsync(Revision, 1, "en", "/edit", default));
		Clock.UtcNow = Clock.UtcNow.AddSeconds(1);
		Assert.NotSame(First, await Renderer.RenderAsync(Revision, 1, "en", "/edit", default));
	}
}
