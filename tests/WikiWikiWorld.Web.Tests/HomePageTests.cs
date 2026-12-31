using System.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Pages;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies the SQLite-backed front-page selection of articles with covers.
/// </summary>
public sealed class HomePageTests : IDisposable
{
	/// <summary>Checks the Monday switch and that losing the collection never suppresses the chosen issue.</summary>
	[Fact]
	public void WeeklyCollectionFollowsPickAndRequiresLivePublicationAndLabel()
	{
		DateOnly Start = new(2026, 12, 21);
		HomeEditorsPickOptions Second = new() { Issue = "second", ReadSlug = "story", RunSlug = "cinefex", RunLabel = "Browse Cinefex" };
		HomeEditionOptions Edition = new()
		{
			EditorsPicksStart = Start,
			EditorsPicks = [new() { Issue = "first", ReadSlug = "story" }, Second]
		};
		Dictionary<string, HomeIssue> Issues = new()
		{
			["first"] = new("First", "first", null),
			["second"] = new("Second", "second", null)
		};
		List<HomeFeaturesRefresher.ArticleName> Names = [new("story", "Story"), new("cinefex", "Cinefex")];
		Assert.Null(HomeFeaturesRefresher.ChooseEditorsPick(Edition, Names, Issues, Start.AddDays(6))!.Run);
		DateOnly Monday = Start.AddDays(7);
		Assert.Equal(("cinefex", "Browse Cinefex"), HomeFeaturesRefresher.ChooseEditorsPick(Edition, Names, Issues, Monday)!.Run);
		HomeEditorsPick Pick = HomeFeaturesRefresher.ChooseEditorsPick(Edition, [Names[0]], Issues, Monday)!;
		Assert.Equal("second", Pick.Issue.UrlSlug);
		Assert.Null(Pick.Run);
		Second.RunLabel = " ";
		Assert.Null(HomeFeaturesRefresher.ChooseEditorsPick(Edition, Names, Issues, Monday)!.Run);
	}

	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
	private readonly WikiWikiWorldDbContext Context;
	private readonly MemoryCache GridCache = new(new MemoryCacheOptions());
	private readonly EditionCacheVersions GridVersions = new();
	private int ExecutedCommands;
	private readonly Guid EditorId = Guid.NewGuid();
	private readonly IOptions<SiteConfiguration> Configuration = Options.Create(new SiteConfiguration
	{
		Sites =
		[
			new() { SiteId = 1, SiteName = "Magazedia", Domains = ["magazedia.test", "en.magazedia.test", "fr.magazedia.test"], RootDomainIsCultureSelectorOnly = true },
			new() { SiteId = 2, SiteName = "Other", Domains = ["other.test"], DefaultCulture = "en" }
		]
	});

	/// <summary>
	/// Creates an isolated in-memory SQLite database with real schema constraints.
	/// </summary>
	public HomePageTests()
	{
		Connection.Open();
		Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection)
			.LogTo(_ => ExecutedCommands++, [RelationalEventId.CommandExecuted]).Options);
		Context.Database.EnsureCreated();
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		Context.SaveChanges();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		GridCache.Dispose();
		Context.Dispose();
		Connection.Dispose();
	}

	/// <summary>Pauses the first cold catalogue read so another scope can request the same edition.</summary>
	private sealed class CatalogueReadProbe : DbCommandInterceptor
	{
		/// <summary>Signals that the first query for downloadable article text has reached SQLite.</summary>
		public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>Lets the test release the paused query after starting a concurrent read.</summary>
		public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>Counts full text reads across the two independent database contexts.</summary>
		public int Reads { get; private set; }

		/// <inheritdoc/>
		public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand Command,
			CommandEventData EventData, InterceptionResult<DbDataReader> Result, CancellationToken CancellationToken = default)
		{
			if (Command.CommandText.Contains("DownloadsBox", StringComparison.Ordinal) && ++Reads == 1)
			{
				Started.SetResult();
				await Resume.Task.WaitAsync(CancellationToken);
			}
			return Result;
		}
	}

	/// <summary>Checks that a cold request shares startup parsing, even when another waiter cancels.</summary>
	/// <returns>Completes when the request, refresh, cancellation and subsequent forced refresh have been checked.</returns>
	[Fact]
	public async Task SearchSharesColdCatalogueWithBackgroundRefresh()
	{
		string Hash = new('a', 64);
		Context.DownloadUrls.Add(new DownloadUrl
		{
			SiteId = 1, HashSha256 = Hash, Filename = "issue.pdf", OriginalFilename = "issue.pdf",
			MimeType = "application/pdf", FileSizeBytes = 2048, DownloadUrls = "https://example.test/issue.pdf",
			UploadedByUserId = EditorId, DateCreated = DateTimeOffset.UtcNow
		});
		AddArticle(1, "en", "issue", "Issue", $"{{{{DownloadsBox {Hash}}}}}\n\nFeature text.", DateTimeOffset.UtcNow);
		await Context.SaveChangesAsync();
		using SqliteConnection Copy = new("Data Source=:memory:");
		Copy.Open();
		Connection.BackupDatabase(Copy);
		CatalogueReadProbe Probe = new();
		using WikiWikiWorldDbContext First = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Connection).AddInterceptors(Probe).Options);
		using WikiWikiWorldDbContext Second = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Copy).AddInterceptors(Probe).Options);
		DownloadCatalogue Background = new(First, GridCache, GridVersions);
		DownloadCatalogue Reader = new(Second, GridCache, GridVersions);
		using CancellationTokenSource Timeout = new(TimeSpan.FromSeconds(15));
		Task Refresh = Background.RefreshAsync(1, "en", Timeout.Token);
		await Probe.Started.Task.WaitAsync(Timeout.Token);
		using CancellationTokenSource Cancel = CancellationTokenSource.CreateLinkedTokenSource(Timeout.Token);
		Task<IReadOnlyDictionary<string, DownloadableArticle>> Cancelled = Reader.GetAsync(1, "en", Cancel.Token);
		Cancel.Cancel();
		Task<IReadOnlyDictionary<string, DownloadableArticle>> Waiting;
		try
		{
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Cancelled);
			Waiting = Reader.GetAsync(1, "en", Timeout.Token);
			Assert.False(Waiting.IsCompleted);
		}
		finally
		{
			Probe.Resume.TrySetResult();
		}
		IReadOnlyDictionary<string, DownloadableArticle> Result = await Waiting;
		await Refresh;
		Assert.Equal(1, Probe.Reads);
		Assert.Contains("Feature text", Result["issue"].Prose);
		Assert.Same(Result, await Background.GetAsync(1, "en", Timeout.Token));

		AddArticle(1, "en", "second", "Second", $"{{{{DownloadsBox {Hash}}}}}", DateTimeOffset.UtcNow);
		await Context.SaveChangesAsync(Timeout.Token);
		GridVersions.Invalidate(1, "en");
		Assert.Equal(2, (await Background.GetAsync(1, "en", Timeout.Token)).Count);
		Assert.Equal(2, Probe.Reads);
		await Background.RefreshAsync(1, "en", Timeout.Token);
		Assert.Equal(3, Probe.Reads);
	}

	/// <summary>Checks that a warm grid retains its cursor and cards together and stays within its site and culture.</summary>
	/// <returns>A task that completes after requests against the shared cache finish.</returns>
	[Fact]
	public async Task WarmGridPreservesItsCursorAndIsScopedToOneEdition()
	{
		SeedImageFile("cover", "cover.jpg");
		DateTimeOffset Created = DateTimeOffset.UtcNow;
		const string Cover = "{{CoverCarousel CoverImage=file:cover}}";
		for (int i = 0; i <= IndexModel.BatchSize; i++)
		{
			AddArticle(1, "en", $"issue-{i}", $"Issue {i}", Cover, Created.AddMinutes(i));
		}
		await Context.SaveChangesAsync();

		IndexModel First = CreateHomePage("en.magazedia.test");
		await First.OnGetAsync(0, 0, null);
		Assert.NotNull(First.NextPageQuery);
		AddArticle(1, "en", "newest-issue", "Newest issue", Cover, Created.AddDays(1));
		await Context.SaveChangesAsync();

		IndexModel Repeat = CreateHomePage("en.magazedia.test");
		await Repeat.OnGetAsync(0, 0, null);
		Assert.Equal(First.ArticlesWithCovers.ToArray(), Repeat.ArticlesWithCovers.ToArray());
		Assert.Equal(First.NextPageQuery, Repeat.NextPageQuery);

		foreach (string Host in new[] { "fr.magazedia.test", "other.test" })
		{
			IndexModel OtherEdition = CreateHomePage(Host);
			await OtherEdition.OnGetAsync(0, 0, null);
			Assert.Empty(OtherEdition.ArticlesWithCovers);
			Assert.Null(OtherEdition.NextPageQuery);
		}
	}

	/// <summary>Checks which filter and paging requests can answer a repeat visit without querying SQLite.</summary>
	/// <param name="Category">The requested category slug.</param>
	/// <param name="Downloads">The requested download toggle.</param>
	/// <param name="UseCursor">Whether the request continues after a card.</param>
	/// <param name="Offset">The legacy paging offset.</param>
	/// <param name="ExpectCached">Whether the second visit should reuse the grid.</param>
	/// <returns>A task completing after both visits.</returns>
	[Theory]
	[InlineData("computing", null, false, 0, true)]
	[InlineData(null, "1", false, 0, true)]
	[InlineData("computing", "1", false, 0, true)]
	[InlineData("custom-category", null, false, 0, false)]
	[InlineData("custom-category", "1", false, 0, false)]
	[InlineData("computing", "1", true, 0, false)]
	[InlineData("computing", null, false, 100, false)]
	public async Task RepeatRequestsCacheOnlyButtonFiltersOnTheFirstPage(string? Category, string? Downloads, bool UseCursor, int Offset, bool ExpectCached)
	{
		int BeforeId = UseCursor ? 1 : 0;
		int BeforeFirst = ExecutedCommands;
		await CreateHomePage("en.magazedia.test").OnGetAsync(BeforeId, Offset, Category, Downloads);
		int AfterFirst = ExecutedCommands;
		Assert.True(AfterFirst > BeforeFirst);
		await CreateHomePage("en.magazedia.test").OnGetAsync(BeforeId, Offset, Category, Downloads);
		Assert.Equal(ExpectCached, AfterFirst == ExecutedCommands);
	}

	/// <summary>
	/// Verifies that the home page shows only articles whose cover resolves (a header image is never used instead,
	/// and an article whose cover is missing is left out), puts the most recently added first, and scopes strictly to
	/// current standard articles in the active site and culture. Checks that grid entries are classified separately
	/// from their artwork and receive the configured logo or fitted text.
	/// </summary>
	/// <returns>A task that completes when the SQLite query and its assertions finish.</returns>
	[Fact]
	public async Task HomePageSelectsResolvedCoversWithinSiteAndCultureScope()
	{
		DateTimeOffset BaseTime = new(2026, 11, 27, 0, 0, 0, TimeSpan.Zero);

		string CoverIssueUrl = SeedImageFile("cover-of-wired-1", "wired-1-cover.jpg");
		string BothCoverUrl = SeedImageFile("cover-of-032c-1", "032c-1-cover.jpg");
		string PlayboyIssueCoverUrl = SeedImageFile("cover-of-playboy-1", "playboy-1-cover.jpg");
		SeedImageFile("header-for-032c-1", "032c-1-header.avif");
		SeedImageFile("header-for-playboy", "playboy-header.avif");
		string PlayboyLogoUrl = SeedImageFile("playboy-logo", "playboy-logo.svg");
		SeedImageFile("header-for-broken-cover-issue", "broken-cover-header.avif");
		SeedImageFile("deleted-file-slug", "deleted.avif", IsDeletedFile: true);

		// Populate >50 newer rows in another site/culture to ensure SiteId/Culture filtering happens before Take(50).
		string OtherSiteCoverSlug = "other-site-cover";
		Guid OtherFileId = Guid.NewGuid();
		Context.FileRevisions.Add(new FileRevision
		{
			CanonicalFileId = OtherFileId,
			IsCurrent = true,
			Type = FileType.Image2D,
			Filename = "other.jpg",
			MimeType = "image/jpeg",
			FileSizeBytes = 100,
			RevisionReason = "Seeded",
			SourceAndRevisionReasonCulture = "en",
			CreatedByUserId = EditorId,
			DateCreated = BaseTime
		});
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			CanonicalArticleId = Guid.NewGuid(),
			CanonicalFileId = OtherFileId,
			SiteId = 2,
			Culture = "en",
			Title = "File:Other",
			UrlSlug = OtherSiteCoverSlug,
			Type = ArticleType.File,
			Text = "File",
			IsCurrent = true,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorId,
			DateCreated = BaseTime
		});
		for (int i = 0; i < 55; i++)
		{
			AddArticle(
				SiteId: 2,
				Culture: "en",
				Slug: $"other-issue-{i}",
				Title: $"Other Issue {i}",
				Text: $"{{{{CoverCarousel CoverImage=file:{OtherSiteCoverSlug}}}}}",
				Created: BaseTime.AddHours(10 + i));
		}

		// Excluded rows in Site 1: French culture, prior revision, deleted revision, deleted file, and File namespace.
		AddArticle(1, "fr", "french-playboy", "Playboy FR", "{{CoverCarousel CoverImage=file:cover-of-playboy-1}}", BaseTime.AddHours(5));
		AddArticle(1, "en", "prior-playboy", "Old Revision", "{{CoverCarousel CoverImage=file:cover-of-playboy-1}}", BaseTime.AddHours(5), IsCurrent: false);
		AddArticle(1, "en", "deleted-playboy", "Deleted Article", "{{CoverCarousel CoverImage=file:cover-of-playboy-1}}", BaseTime.AddHours(5), IsDeleted: true);
		AddArticle(1, "en", "deleted-file-article", "Deleted File Ref", "{{CoverCarousel CoverImage=file:deleted-file-slug}}", BaseTime.AddHours(5));
		AddArticle(1, "en", "file-typed-page", "File Namespace", "{{CoverCarousel CoverImage=file:cover-of-playboy-1}}", BaseTime.AddHours(5), Type: ArticleType.File);

		// Valid Site 1 English articles in chronological order:
		AddArticle(
			1, "en", "wired-1", "Wired Issue 1",
			"{{CoverCarousel CoverImage=file:cover-of-wired-1}}",
			BaseTime.AddMinutes(1));
		AddArticle(
			1, "en", "playboy", "Playboy",
			"{{ShortDescription American men's lifestyle and entertainment magazine}}\n{{Eyebrow MAGAZINE}}\n{{HeaderImage file:header-for-playboy |#| Focus=centre}}",
			BaseTime.AddMinutes(2), DisplayTitle: "[[Playboy|#|playboy-logo]]");
		AddArticle(
			1, "en", "032c-no-1", "032c - No. 1",
			"{{Eyebrow MAGAZINEISSUE}}\n{{HeaderImage file:header-for-032c-1 |#| Focus=bottom}}\n{{CoverCarousel CoverImage=file:cover-of-032c-1}}",
			BaseTime.AddMinutes(3));
		AddArticle(
			1, "en", "playboy-1", "Playboy - Issue 1",
			"{{Eyebrow MAGAZINEISSUE}}\n{{CoverCarousel CoverImage=file:cover-of-playboy-1}}",
			BaseTime.AddMinutes(4), DisplayTitle: "[[Playboy|#|playboy-logo]]\nIssue 1");
		AddArticle(
			1, "en", "issue-with-missing-cover", "Issue With Missing Cover",
			"{{HeaderImage file:header-for-broken-cover-issue}}\n{{CoverCarousel CoverImage=file:does-not-exist}}",
			BaseTime.AddMinutes(5), DisplayTitle: "[[Playboy|#|playboy-logo]]\nIssue 2");
		AddArticle(
			1, "en", "header-only-issue", "Header Only Issue",
			"{{HeaderImage file:header-for-broken-cover-issue}}\n{{PublicationIssueInfobox CoverDate=2024-03}}",
			BaseTime.AddMinutes(6));
		AddArticle(
			1, "en", "wired", "Wired",
			"{{CoverCarousel CoverImage=file:cover-of-wired-1}}\n{{Infobox Publication ISSN=1059-1028}}",
			BaseTime.AddMinutes(7));

		await Context.SaveChangesAsync();

		IndexModel Page = CreateHomePage("en.magazedia.test");
		await Page.OnGetAsync(0, 0, null, null, CancellationToken.None);

		Assert.Collection(
			Page.ArticlesWithCovers,
			Item =>
			{
				Assert.Equal("wired", Item.UrlSlug);
				Assert.Equal(CoverIssueUrl, Item.ImageUrl);
				Assert.Equal(HomeCoverKind.Publication, Item.Kind);
				Assert.Equal("Wired", Item.TitleHtml);
				Assert.Contains("--title-word-chars: 5", Item.TitleFitStyle);
			},
			Item =>
			{
				Assert.Equal("playboy-1", Item.UrlSlug);
				Assert.Equal(PlayboyIssueCoverUrl, Item.ImageUrl);
				Assert.Equal(HomeCoverKind.Issue, Item.Kind);
				Assert.Contains(PlayboyLogoUrl, Item.TitleHtml);
				Assert.EndsWith("Issue 1", Item.TitleHtml);
			},
			Item =>
			{
				Assert.Equal("032c-no-1", Item.UrlSlug);
				Assert.Equal(BothCoverUrl, Item.ImageUrl);
				Assert.Equal(HomeCoverKind.Issue, Item.Kind);
			},
			Item =>
			{
				Assert.Equal("wired-1", Item.UrlSlug);
				Assert.Equal(CoverIssueUrl, Item.ImageUrl);
				Assert.Equal(HomeCoverKind.Issue, Item.Kind);
				Assert.Equal("Wired Issue 1", Item.TitleHtml);
			});
	}

	/// <summary>
	/// Verifies that the "With downloads" filter returns only articles whose <c>{{DownloadsBox}}</c> hash resolves
	/// to an active, non-rejected download with an absolute HTTP(S) URL, combines cleanly with category filtering,
	/// marks filtered views non-indexable, and generates lowercase query-string URLs.
	/// </summary>
	/// <returns>A task that completes when the SQLite queries and assertions finish.</returns>
	[Fact]
	public async Task HomePageDownloadsFilterSelectsOnlyActiveValidDownloadsAndCombinesWithCategory()
	{
		DateTimeOffset BaseTime = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
		string CoverUrl = SeedImageFile("cover-dl-test", "dl-cover.jpg");

		DownloadUrlStatus ApprovedStatus = new() { Status = "VERIFIED" };
		DownloadUrlStatus RejectedStatus = new() { Status = "REJECTED" };
		Context.DownloadUrlStatuses.AddRange(ApprovedStatus, RejectedStatus);
		await Context.SaveChangesAsync();

		string ValidHashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
		string ValidHashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
		string RejectedHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";
		string DeletedHash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
		string NonHttpHash = "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee";

		Context.DownloadUrls.AddRange(
			new DownloadUrl
			{
				SiteId = 1,
				HashSha256 = ValidHashA,
				Filename = "valid-a.pdf",
				OriginalFilename = "valid-a.pdf",
				MimeType = "application/pdf",
				FileSizeBytes = 2048,
				DownloadUrls = "https://example.test/valid-a.pdf",
				DownloadUrlStatusId = ApprovedStatus.Id,
				UploadedByUserId = EditorId,
				DateCreated = BaseTime
			},
			new DownloadUrl
			{
				SiteId = 1,
				HashSha256 = ValidHashB,
				Filename = "valid-b.pdf",
				OriginalFilename = "valid-b.pdf",
				MimeType = "application/pdf",
				FileSizeBytes = 4096,
				DownloadUrls = "https://example.test/valid-b.pdf",
				DownloadUrlStatusId = ApprovedStatus.Id,
				UploadedByUserId = EditorId,
				DateCreated = BaseTime
			},
			new DownloadUrl
			{
				SiteId = 1,
				HashSha256 = RejectedHash,
				Filename = "rejected.pdf",
				OriginalFilename = "rejected.pdf",
				MimeType = "application/pdf",
				FileSizeBytes = 1024,
				DownloadUrls = "https://example.test/rejected.pdf",
				DownloadUrlStatusId = RejectedStatus.Id,
				UploadedByUserId = EditorId,
				DateCreated = BaseTime
			},
			new DownloadUrl
			{
				SiteId = 1,
				HashSha256 = DeletedHash,
				Filename = "deleted.pdf",
				OriginalFilename = "deleted.pdf",
				MimeType = "application/pdf",
				FileSizeBytes = 1024,
				DownloadUrls = "https://example.test/deleted.pdf",
				DownloadUrlStatusId = ApprovedStatus.Id,
				UploadedByUserId = EditorId,
				DateCreated = BaseTime,
				DateDeleted = BaseTime
			},
			new DownloadUrl
			{
				SiteId = 1,
				HashSha256 = NonHttpHash,
				Filename = "bad-url.pdf",
				OriginalFilename = "bad-url.pdf",
				MimeType = "application/pdf",
				FileSizeBytes = 1024,
				DownloadUrls = "ftp://example.test/bad-url.pdf",
				DownloadUrlStatusId = ApprovedStatus.Id,
				UploadedByUserId = EditorId,
				DateCreated = BaseTime
			});

		// Should be excluded when DownloadsOnly is true:
		AddArticle(1, "en", "no-download", "No Download", "{{CoverCarousel CoverImage=file:cover-dl-test}}", BaseTime.AddMinutes(1));
		AddArticle(1, "en", "placeholder-hash", "Placeholder Hash", "{{CoverCarousel CoverImage=file:cover-dl-test}}\n{{DownloadsBox Hash=fakeplaceholder}}", BaseTime.AddMinutes(2));
		AddArticle(1, "en", "rejected-download", "Rejected Download", $"{{{{CoverCarousel CoverImage=file:cover-dl-test}}}}\n{{{{DownloadsBox {RejectedHash}}}}}", BaseTime.AddMinutes(3));
		AddArticle(1, "en", "deleted-download", "Deleted Download", $"{{{{CoverCarousel CoverImage=file:cover-dl-test}}}}\n{{{{DownloadsBox {DeletedHash}}}}}", BaseTime.AddMinutes(4));
		AddArticle(1, "en", "non-http-download", "Non Http Download", $"{{{{CoverCarousel CoverImage=file:cover-dl-test}}}}\n{{{{DownloadsBox {NonHttpHash}}}}}", BaseTime.AddMinutes(5));

		// Should be included (mixed case hash in article text also resolves):
		ArticleRevision TechIssue = new()
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = 1,
			Culture = "en",
			Title = "Byte Issue 1",
			UrlSlug = "byte-issue-1",
			Type = ArticleType.Article,
			Text = $"{{{{CoverCarousel CoverImage=file:cover-dl-test}}}}\n{{{{DownloadsBox {ValidHashA.ToUpperInvariant()}}}}}",
			IsCurrent = true,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorId,
			DateCreated = BaseTime.AddMinutes(6),
			CategoryMemberships = [new ArticleCategoryMembership { CategorySlug = "computing" }]
		};
		ArticleRevision FoodIssue = new()
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = 1,
			Culture = "en",
			Title = "Fine Cooking 1",
			UrlSlug = "fine-cooking-1",
			Type = ArticleType.Article,
			Text = $"{{{{CoverCarousel CoverImage=file:cover-dl-test}}}}\n{{{{DownloadsBox {ValidHashB}}}}}",
			IsCurrent = true,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorId,
			DateCreated = BaseTime.AddMinutes(7),
			CategoryMemberships = [new ArticleCategoryMembership { CategorySlug = "food-drink" }]
		};
		Context.ArticleRevisions.AddRange(TechIssue, FoodIssue);
		await Context.SaveChangesAsync();

		// 1. Downloads-only across all categories:
		IndexModel AllDownloadsPage = CreateHomePage("en.magazedia.test");
		await AllDownloadsPage.OnGetAsync(0, 0, null, "1", CancellationToken.None);

		Assert.True(AllDownloadsPage.DownloadsOnly);
		Assert.False(AllDownloadsPage.AllowSearchEngineIndexingOfPage);
		Assert.Collection(
			AllDownloadsPage.ArticlesWithCovers,
			Item =>
			{
				Assert.Equal("fine-cooking-1", Item.UrlSlug);
				Assert.Equal(CoverUrl, Item.ImageUrl);
			},
			Item =>
			{
				Assert.Equal("byte-issue-1", Item.UrlSlug);
				Assert.Equal(CoverUrl, Item.ImageUrl);
			});

		// 2. Downloads-only combined with category filter:
		IndexModel ComputingDownloadsPage = CreateHomePage("en.magazedia.test");
		await ComputingDownloadsPage.OnGetAsync(0, 0, "computing", "true", CancellationToken.None);

		Assert.True(ComputingDownloadsPage.DownloadsOnly);
		Assert.Equal("computing", ComputingDownloadsPage.SelectedCategory);
		Assert.Single(ComputingDownloadsPage.ArticlesWithCovers, Item => Item.UrlSlug == "byte-issue-1");

		// 3. Canonical lowercase FilterUrl generation:
		Assert.Equal("/", IndexModel.FilterUrl(null, false));
		Assert.Equal("/?downloads=1", IndexModel.FilterUrl(null, true));
		Assert.Equal("/?category=computing", IndexModel.FilterUrl("computing", false));
		Assert.Equal("/?category=computing&downloads=1", IndexModel.FilterUrl("computing", true));

		// Both warm grids must lose the deleted issue on the first request after commit.
		ArticleRevisionService Revisions = new(Context, NullLogger<ArticleRevisionService>.Instance, GridVersions);
		await Revisions.DeleteArticleAsync(TechIssue.UrlSlug, EditorId, MayDeleteArticles: true, CancellationToken.None);
		IndexModel AfterDelete = CreateHomePage("en.magazedia.test");
		await AfterDelete.OnGetAsync(0, 0, null, "1");
		Assert.Equal(FoodIssue.UrlSlug, Assert.Single(AfterDelete.ArticlesWithCovers).UrlSlug);
		IndexModel CategoryAfterDelete = CreateHomePage("en.magazedia.test");
		await CategoryAfterDelete.OnGetAsync(0, 0, "computing", "1");
		Assert.Empty(CategoryAfterDelete.ArticlesWithCovers);
	}

	/// <summary>
	/// Seeds a file article and its current <see cref="FileRevision"/> in Site 1 English, returning the expected public URL.
	/// </summary>
	/// <param name="FileSlug">The file article's URL slug.</param>
	/// <param name="Filename">The stored filename.</param>
	/// <param name="IsDeletedFile">Whether to mark the file revision soft-deleted.</param>
	/// <returns>The expected public image URL for the seeded revision.</returns>
	private string SeedImageFile(string FileSlug, string Filename, bool IsDeletedFile = false)
	{
		Guid CanonicalFileId = Guid.NewGuid();
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		FileRevision FileRev = new()
		{
			CanonicalFileId = CanonicalFileId,
			IsCurrent = true,
			Type = FileType.Image2D,
			Filename = Filename,
			MimeType = "image/avif",
			FileSizeBytes = 1024,
			RevisionReason = "Seeded",
			SourceAndRevisionReasonCulture = "en",
			CreatedByUserId = EditorId,
			DateCreated = Now,
			DateDeleted = IsDeletedFile ? Now : null
		};
		Context.FileRevisions.Add(FileRev);
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			CanonicalArticleId = Guid.NewGuid(),
			CanonicalFileId = CanonicalFileId,
			SiteId = 1,
			Culture = "en",
			Title = $"File:{FileSlug}",
			UrlSlug = FileSlug,
			Type = ArticleType.File,
			Text = "Seeded file article",
			IsCurrent = true,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorId,
			DateCreated = Now
		});
		Context.SaveChanges();
		return Helpers.ImageUrlHelper.BuildImageUrl(1, CanonicalFileId, FileRev.Id, Filename);
	}

	/// <summary>
	/// Queues an <see cref="ArticleRevision"/> in the test database context.
	/// </summary>
	/// <param name="SiteId">The owning site ID.</param>
	/// <param name="Culture">The article culture.</param>
	/// <param name="Slug">The URL slug.</param>
	/// <param name="Title">The display title.</param>
	/// <param name="Text">The Markdown text.</param>
	/// <param name="Created">The revision timestamp.</param>
	/// <param name="IsCurrent">Whether the revision is current.</param>
	/// <param name="IsDeleted">Whether the revision is soft-deleted.</param>
	/// <param name="Type">The article namespace type.</param>
	/// <param name="DisplayTitle">An optional authored heading, including logo tokens.</param>
	private void AddArticle(
		int SiteId,
		string Culture,
		string Slug,
		string Title,
		string Text,
		DateTimeOffset Created,
		bool IsCurrent = true,
		bool IsDeleted = false,
		ArticleType Type = ArticleType.Article,
		string? DisplayTitle = null)
	{
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = SiteId,
			Culture = Culture,
			Title = Title,
			DisplayTitle = DisplayTitle,
			UrlSlug = Slug,
			Type = Type,
			Text = Text,
			IsCurrent = IsCurrent,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorId,
			DateCreated = Created,
			DateDeleted = IsDeleted ? Created : null
		});
	}

	/// <summary>
	/// Creates an initialized <see cref="IndexModel"/> bound to <paramref name="Host"/>.
	/// </summary>
	/// <param name="Host">The request host header.</param>
	/// <returns>The initialized page model.</returns>
	private IndexModel CreateHomePage(string Host)
	{
		DefaultHttpContext Http = new();
		Http.Request.Scheme = "https";
		Http.Request.Host = new HostString(Host);
		SiteResolverService Resolver = new(Configuration, new HttpContextAccessor { HttpContext = Http });
		// Never started, so the page sees no counts or sections, as before the first background round.
		CatalogueCountsRefresher Counts = new(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
			NullLogger<CatalogueCountsRefresher>.Instance);
		HomeFeaturesRefresher Features = new(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
			new ServiceCollection().AddOptions().BuildServiceProvider().GetRequiredService<IOptionsMonitor<HomePageOptions>>(),
			NullLogger<HomeFeaturesRefresher>.Instance);
		IndexModel Page = new(Context, Resolver, GridCache, GridVersions, Counts, Features)
		{
			PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() }
		};
		Page.OnPageHandlerExecuting(new(Page.PageContext, [], new HandlerMethodDescriptor(), new Dictionary<string, object?>(), Page));
		return Page;
	}
}
