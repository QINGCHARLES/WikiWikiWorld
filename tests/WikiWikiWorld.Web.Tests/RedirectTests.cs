using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Pages;
using WikiWikiWorld.Web.Pages.Article;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies <c>{{Redirect ...}}</c> parsing, HTTP redirect + TempData flash notice behavior,
/// save validation, search integration for <see cref="ArticleType.Redirect"/>, and history across article moves.
/// </summary>
public sealed class RedirectTests : IDisposable
{
	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
	private readonly WikiWikiWorldDbContext Context;
	private readonly UserManager<User> Users;
	private readonly string StorageRoot = Path.Combine(Path.GetTempPath(), $"WikiWikiWorld.RedirectTests-{Guid.NewGuid():N}");
	private readonly User EditorUser = new() { Id = Guid.NewGuid(), UserName = "Editor", NormalizedUserName = "EDITOR" };
	private readonly IOptions<SiteConfiguration> Configuration = Options.Create(new SiteConfiguration
	{
		Sites = [new() { SiteId = 1, Domains = ["example.test"], DefaultCulture = "en" }]
	});

	/// <summary>
	/// Initializes an in-memory SQLite database and Identity user store for redirect tests.
	/// </summary>
	public RedirectTests()
	{
		Connection.Open();
		Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		Context.Database.EnsureCreated();
		Context.Users.Add(EditorUser);
		Context.SaveChanges();
		Users = new(
			new UserStore<User, Role, WikiWikiWorldDbContext, Guid>(Context),
			Options.Create(new IdentityOptions()),
			new PasswordHasher<User>(),
			[],
			[],
			new UpperInvariantLookupNormalizer(),
			new IdentityErrorDescriber(),
			null!,
			NullLogger<UserManager<User>>.Instance);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Users.Dispose();
		Context.Dispose();
		Connection.Dispose();
		if (Directory.Exists(StorageRoot))
		{
			Directory.Delete(StorageRoot, recursive: true);
		}
	}

	/// <summary>
	/// Verifies <see cref="RedirectExtension.TryExtractTarget"/> accepts valid directives outside code blocks and rejects unsafe or malformed targets.
	/// </summary>
	[Fact]
	public void TryExtractTargetParsesValidTargetsAndIgnoresCodeAndUnsafeInputs()
	{
		Assert.True(RedirectExtension.TryExtractTarget("{{Redirect 1994}}", out string Target1, out string? Frag1));
		Assert.Equal("1994", Target1);
		Assert.Null(Frag1);

		Assert.True(RedirectExtension.TryExtractTarget("{{redirect /1994#publishing-history}}", out string Target2, out string? Frag2));
		Assert.Equal("1994", Target2);
		Assert.Equal("publishing-history", Frag2);

		Assert.True(RedirectExtension.TryExtractTarget("{{Redirect file:cover-art}}", out string Target3, out string? Frag3));
		Assert.Equal("cover-art", Target3);
		Assert.Null(Frag3);

		string CodeOnly = """
			`{{Redirect inline-code}}`

			```markdown
			{{Redirect fenced-code}}
			```
			""";
		Assert.False(RedirectExtension.TryExtractTarget(CodeOnly, out _, out _));

		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect }}", out _, out _));
		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect https://evil.test/phish}}", out _, out _));
		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect javascript:alert(1)}}", out _, out _));
		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect ../parent}}", out _, out _));
		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect @Editor}}", out _, out _));
		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect info:sitemap}}", out _, out _));
		Assert.False(RedirectExtension.TryExtractTarget("{{Redirect 1994#bad frag}}", out _, out _));
	}

	/// <summary>
	/// Verifies visiting a redirect issues a query-free 302 redirect and shows a one-time TempData banner only on the destination page.
	/// </summary>
	/// <returns>A task that completes when the end-to-end redirect assertions finish.</returns>
	[Fact]
	public async Task RedirectPageIssuesClean302AndShowsOneTimeTempDataNoticeOnTarget()
	{
		await SeedArticleAsync("1994", "1994", ArticleType.Article, "History of *1994* magazine.");
		await SeedArticleAsync("other-article", "Other Article", ArticleType.Article, "Completely unrelated page.");
		await SeedArticleAsync("1984", "1984", ArticleType.Redirect, "{{Redirect 1994}}");

		StubTempDataProvider TempDataStore = new();
		ViewModel RedirectViewer = CreateViewer("1984", TempDataStore);
		IActionResult FirstResult = await RedirectViewer.OnGetAsync(default);

		RedirectResult HttpRedirect = Assert.IsType<RedirectResult>(FirstResult);
		Assert.False(HttpRedirect.Permanent);
		Assert.Equal("/1994", HttpRedirect.Url);
		Assert.DoesNotContain('?', HttpRedirect.Url);
		RedirectViewer.TempData.Save();

		// Navigating to an unrelated article consumes TempData without showing a stale banner.
		ViewModel UnrelatedViewer = CreateViewer("other-article", TempDataStore);
		Assert.IsType<PageResult>(await UnrelatedViewer.OnGetAsync(default));
		Assert.Null(UnrelatedViewer.RedirectedFromTitle);

		// Re-run redirect cleanly and follow to destination /1994.
		RedirectViewer = CreateViewer("1984", TempDataStore);
		Assert.IsType<RedirectResult>(await RedirectViewer.OnGetAsync(default));
		RedirectViewer.TempData.Save();

		ViewModel TargetViewer = CreateViewer("1994", TempDataStore);
		Assert.IsType<PageResult>(await TargetViewer.OnGetAsync(default));
		Assert.Equal("1984", TargetViewer.RedirectedFromTitle);
		TargetViewer.TempData.Save();

		// Refreshing or visiting /1994 again does not repeat the flash banner.
		ViewModel RepeatViewer = CreateViewer("1994", TempDataStore);
		Assert.IsType<PageResult>(await RepeatViewer.OnGetAsync(default));
		Assert.Null(RepeatViewer.RedirectedFromTitle);
	}

	/// <summary>
	/// Verifies fragment preservation and file-namespace canonical path resolution during redirect execution.
	/// </summary>
	/// <returns>A task that completes when assertions finish.</returns>
	[Fact]
	public async Task RedirectPreservesFragmentAndResolvesFileNamespaceTarget()
	{
		await SeedArticleAsync("target-issue", "Target Issue", ArticleType.Article, "## History\nText.");
		await SeedArticleAsync("issue-alias", "Issue Alias", ArticleType.Redirect, "{{Redirect /target-issue#history}}");
		await SeedArticleAsync("cover-art", "Cover Art", ArticleType.File, "{{Source Example|https://example.test}}");
		await SeedArticleAsync("cover-alias", "Cover Alias", ArticleType.Redirect, "{{Redirect file:cover-art}}");

		StubTempDataProvider TempDataStore = new();

		ViewModel FragmentViewer = CreateViewer("issue-alias", TempDataStore);
		RedirectResult FragmentRedirect = Assert.IsType<RedirectResult>(await FragmentViewer.OnGetAsync(default));
		Assert.Equal("/target-issue#history", FragmentRedirect.Url);

		ViewModel FileViewer = CreateViewer("cover-alias", TempDataStore);
		RedirectResult FileRedirect = Assert.IsType<RedirectResult>(await FileViewer.OnGetAsync(default));
		Assert.Equal("/file:cover-art", FileRedirect.Url);
	}

	/// <summary>
	/// Verifies that reusing a renamed article's former slug keeps both histories and the older source attached to the right article.
	/// </summary>
	/// <returns>A task that completes when both histories, the original revision link, and its source have been checked.</returns>
	[Fact]
	public async Task RenamedArticleHistoryRetainsOriginalRevisionWhenFormerSlugIsReused()
	{
		await SeedArticleAsync("old-title", "Old Title", ArticleType.Article, "Original text.");
		ArticleRevisionService Revisions = new(Context, NullLogger<ArticleRevisionService>.Instance, new());
		await Revisions.UpdateArticleAsync(new(
			OriginalUrlSlug: "old-title",
			NewUrlSlug: "new-title",
			SiteId: 1,
			Culture: "en",
			Title: "New Title",
			DisplayTitle: null,
			Type: ArticleType.Article,
			CanonicalFileId: null,
			Text: "Rewritten text.",
			RevisionReason: "Rename and rewrite",
			CreatedByUserId: EditorUser.Id), default);

		ArticleHistoryModel History = CreateHistory("new-title");
		Assert.IsType<PageResult>(await History.OnGetAsync(default));
		Assert.Equal("/new-title", History.CanonicalArticlePath);
		Assert.Equal("New Title", History.ArticleTitle);
		Assert.Equal(new[] { "new-title", "old-title" }, History.ArticleRevisions.Select(r => r.UrlSlug));
		Assert.True(History.ArticleRevisions[0].IsCurrent);
		ArticleRevision Original = History.ArticleRevisions[1];
		Assert.False(Original.IsCurrent);

		RedirectResult Redirect = Assert.IsType<RedirectResult>(await CreateHistory("old-title").OnGetAsync(default));
		Assert.False(Redirect.Permanent);
		Assert.Equal("/new-title/history", Redirect.Url);

		int LatestId = History.ArticleRevisions[0].Id;
		string ComparisonUrl = $"/new-title/history?fromrevision={Original.Id}&torevision={LatestId}";
		Assert.Equal(ComparisonUrl + "&full=true&source=true", History.CompareUrl(Original.Id, LatestId, true, true));
		ArticleHistoryModel Bookmark = CreateHistory("old-title");
		Bookmark.PassageNumber = 2;
		RedirectResult Updated = Assert.IsType<RedirectResult>(await Bookmark.OnGetAsync(default, Original.Id, LatestId));
		Assert.Equal(ComparisonUrl + "&passagenumber=2", Updated.Url);
		ArticleHistoryModel Legacy = CreateHistory("new-title");
		Assert.IsType<PageResult>(await Legacy.OnGetAsync(default, Original.Id, LatestId));
		Assert.NotNull(Legacy.Comparison);

		await SeedArticleAsync("old-title", "Unrelated Article", ArticleType.Article, "Reused address.");
		ArticleHistoryModel UnrelatedHistory = CreateHistory("old-title");
		Assert.IsType<PageResult>(await UnrelatedHistory.OnGetAsync(default));
		Assert.Equal("Unrelated Article", Assert.Single(UnrelatedHistory.ArticleRevisions).Title);

		History = CreateHistory("new-title");
		Assert.IsType<PageResult>(await History.OnGetAsync(default));
		Assert.Equal(Original.Id, History.ArticleRevisions[1].Id);
		ViewModel OriginalViewer = CreateViewer(Original.UrlSlug, new StubTempDataProvider());
		OriginalViewer.Revision = ArticleHistoryModel.FormatRevisionTimestamp(Original.DateCreated);
		Assert.IsType<PageResult>(await OriginalViewer.OnGetAsync(default));
		Assert.Equal(Original.Id, OriginalViewer.DisplayedRevision?.Id);
		Assert.True(OriginalViewer.IsPriorRevision);
		Assert.Equal("/new-title", OriginalViewer.CurrentArticlePath);
		Assert.Equal($"/old-title/revision/{OriginalViewer.Revision}/source", OriginalViewer.RevisionSourcePath);

		DefaultHttpContext Http = new();
		Http.Request.Host = new("en.example.test");
		SourceModel Source = new(Context, new(Configuration, new HttpContextAccessor { HttpContext = Http }));
		Assert.IsType<PageResult>(await Source.OnGetAsync(Original.UrlSlug, OriginalViewer.Revision, default));
		Assert.Equal("Original text.", Source.Markdown);
		Assert.IsType<NotFoundResult>(await Source.OnGetAsync("new-title", OriginalViewer.Revision, default));
	}

	/// <summary>
	/// Verifies broken targets, chained targets, and historical revisions render the redirect page safely without looping.
	/// </summary>
	/// <returns>A task that completes when assertions finish.</returns>
	[Fact]
	public async Task BrokenChainedAndHistoricalRedirectsDoNot302Redirect()
	{
		await SeedArticleAsync("hop-two", "Hop Two", ArticleType.Redirect, "{{Redirect nonexistent}}");
		await SeedArticleAsync("hop-one", "Hop One", ArticleType.Redirect, "{{Redirect hop-two}}");
		await SeedArticleAsync("valid-target", "Valid Target", ArticleType.Article, "Destination body.");
		DateTimeOffset RevisionDate = await SeedArticleAsync("historical-redirect", "Historical Redirect", ArticleType.Redirect, "{{Redirect valid-target}}");

		StubTempDataProvider TempDataStore = new();

		// Missing target renders notice without 302 into 404.
		ViewModel BrokenViewer = CreateViewer("hop-two", TempDataStore);
		Assert.IsType<PageResult>(await BrokenViewer.OnGetAsync(default));
		Assert.False(BrokenViewer.AllowSearchEngineIndexingOfPage);
		Assert.Contains("does not exist yet", BrokenViewer.ArticleRevisionHtml);

		// Redirect pointing to another redirect does not follow or loop.
		ViewModel ChainedViewer = CreateViewer("hop-one", TempDataStore);
		Assert.IsType<PageResult>(await ChainedViewer.OnGetAsync(default));
		Assert.False(ChainedViewer.AllowSearchEngineIndexingOfPage);
		Assert.Contains("cannot be chained", ChainedViewer.ArticleRevisionHtml);

		// Explicit historical revision renders instead of redirecting.
		ViewModel HistoryViewer = CreateViewer("historical-redirect", TempDataStore);
		HistoryViewer.Revision = RevisionDate.UtcDateTime.ToString("yyyyMMddHHmmssfff");
		Assert.IsType<PageResult>(await HistoryViewer.OnGetAsync(default));
		Assert.Contains("redirect-notice", HistoryViewer.ArticleRevisionHtml);
		Assert.Contains("/valid-target", HistoryViewer.ArticleRevisionHtml);
	}

	/// <summary>
	/// Verifies file articles emit noindex while ordinary articles remain indexable.
	/// </summary>
	/// <returns>A task that completes when indexing assertions finish.</returns>
	[Fact]
	public async Task FileArticleDisablesSearchEngineIndexing()
	{
		await SeedArticleAsync("sample-article", "Sample Article", ArticleType.Article, "Article body.");
		await SeedArticleAsync("sample-cover", "Sample Cover", ArticleType.File, "{{Source Example|https://example.test}}");

		StubTempDataProvider TempDataStore = new();

		ViewModel ArticleViewer = CreateViewer("sample-article", TempDataStore);
		Assert.IsType<PageResult>(await ArticleViewer.OnGetAsync(default));
		Assert.True(ArticleViewer.AllowSearchEngineIndexingOfPage);

		ViewModel FileViewer = CreateViewer("file:sample-cover", TempDataStore);
		Assert.IsType<PageResult>(await FileViewer.OnGetAsync(default));
		Assert.False(FileViewer.AllowSearchEngineIndexingOfPage);
	}

	/// <summary>
	/// Checks canonical links for real pages and temporary redirects when the requested member page exceeds the last page.
	/// </summary>
	/// <returns>A task that completes when category canonical assertions finish.</returns>
	[Fact]
	public async Task CategoryPageRedirectsPageOneAndEmitsCanonicalUrl()
	{
		await SeedArticleAsync("category:fashion", "Fashion", ArticleType.Category, "{{CategoryMembers}}");

		StubTempDataProvider TempDataStore = new();

		// 1) Explicit ?CategoryPage=1 -> 301 permanent redirect to clean /category:fashion
		ViewModel PageOneQueryViewer = CreateViewer("category:fashion", TempDataStore);
		PageOneQueryViewer.PageContext.HttpContext.Request.QueryString = new("?CategoryPage=1");
		PageOneQueryViewer.CategoryPage = 1;
		RedirectResult PageOneRedirect = Assert.IsType<RedirectResult>(await PageOneQueryViewer.OnGetAsync(default));
		Assert.True(PageOneRedirect.Permanent);
		Assert.Equal("/category:fashion", PageOneRedirect.Url);

		// 2) Clean page 1 -> self-referencing canonical without query string
		ViewModel CleanViewer = CreateViewer("category:fashion", TempDataStore);
		Assert.IsType<PageResult>(await CleanViewer.OnGetAsync(default));
		Assert.True(CleanViewer.AllowSearchEngineIndexingOfPage);
		Assert.Equal("https://en.example.test/category:fashion", CleanViewer.CanonicalUrl);

		ViewModel EmptyViewer = CreateViewer("category:fashion", TempDataStore);
		EmptyViewer.PageContext.HttpContext.Request.QueryString = new("?categorypage=2");
		EmptyViewer.CategoryPage = 2;
		RedirectResult EmptyRedirect = Assert.IsType<RedirectResult>(await EmptyViewer.OnGetAsync(default));
		Assert.False(EmptyRedirect.Permanent);
		Assert.Equal("/category:fashion", EmptyRedirect.Url);

		// The formerly invalid page becomes valid when the list grows past the first hundred.
		for (int i = 1; i <= 101; i++)
		{
			Context.ArticleRevisions.Add(new ArticleRevision
			{
				CanonicalArticleId = Guid.NewGuid(),
				SiteId = 1,
				Culture = "en",
				Title = $"Issue {i}",
				UrlSlug = $"issue-{i}",
				Type = ArticleType.Article,
				Text = "Issue",
				IsCurrent = true,
				RevisionReason = "Seeded",
				CreatedByUserId = EditorUser.Id,
				DateCreated = DateTimeOffset.UtcNow,
				CategoryMemberships = [new() { CategorySlug = "fashion" }]
			});
		}
		await Context.SaveChangesAsync();

		// 3) Page 2 (even with legacy mixed-case query) -> lowercase canonical URL
		ViewModel PageTwoViewer = CreateViewer("category:fashion", TempDataStore);
		PageTwoViewer.PageContext.HttpContext.Request.QueryString = new("?CategoryPage=2");
		PageTwoViewer.CategoryPage = 2;
		Assert.IsType<PageResult>(await PageTwoViewer.OnGetAsync(default));
		Assert.True(PageTwoViewer.AllowSearchEngineIndexingOfPage);
		Assert.Equal("https://en.example.test/category:fashion?categorypage=2", PageTwoViewer.CanonicalUrl);

		ViewModel Beyond = CreateViewer("category:fashion", TempDataStore);
		Beyond.PageContext.HttpContext.Request.QueryString = new("?categorypage=1000000");
		Beyond.CategoryPage = 1_000_000;
		RedirectResult Last = Assert.IsType<RedirectResult>(await Beyond.OnGetAsync(default));
		Assert.False(Last.Permanent);
		Assert.Equal("/category:fashion?categorypage=2", Last.Url);
	}

	/// <summary>Checks that an editorial category without a member list cannot publish numbered copies.</summary>
	/// <returns>A task completing after the redirect target is checked.</returns>
	[Fact]
	public async Task UnpaginatedCategoryRedirectsToItsBasePath()
	{
		await SeedArticleAsync("category:art", "Art", ArticleType.Category, "An introduction.");
		ViewModel Viewer = CreateViewer("category:art", new StubTempDataProvider());
		Viewer.PageContext.HttpContext.Request.QueryString = new("?categorypage=3");
		Viewer.CategoryPage = 3;
		RedirectResult Result = Assert.IsType<RedirectResult>(await Viewer.OnGetAsync(default));
		Assert.False(Result.Permanent);
		Assert.Equal("/category:art", Result.Url);
	}

	/// <summary>
	/// Verifies create/edit workflow validation rejects missing directives, self-redirects, chains, and file uploads.
	/// </summary>
	/// <returns>A task that completes when validation assertions finish.</returns>
	[Fact]
	public async Task CreateEditAndServiceRejectInvalidSelfChainedAndFileRedirects()
	{
		await SeedArticleAsync("1994", "1994", ArticleType.Article, "Destination body.");
		await SeedArticleAsync("already-redirect", "Already Redirect", ArticleType.Redirect, "{{Redirect 1994}}");

		// Missing directive
		CreateEditModel MissingDirective = CreateEditor(null);
		MissingDirective.Title = "Bad Redirect";
		MissingDirective.UrlSlug = "bad-redirect";
		MissingDirective.SelectedType = ArticleType.Redirect;
		MissingDirective.ArticleText = "Just plain prose.";
		Assert.IsType<PageResult>(await MissingDirective.OnPostAsync(default));
		Assert.Contains("{{Redirect target-slug}}", MissingDirective.ErrorMessage);

		// Self-redirect
		CreateEditModel SelfRedirect = CreateEditor(null);
		SelfRedirect.Title = "Self Loop";
		SelfRedirect.UrlSlug = "self-loop";
		SelfRedirect.SelectedType = ArticleType.Redirect;
		SelfRedirect.ArticleText = "{{Redirect self-loop}}";
		Assert.IsType<PageResult>(await SelfRedirect.OnPostAsync(default));
		Assert.Contains("redirect to itself", SelfRedirect.ErrorMessage);

		// Chain to existing redirect
		CreateEditModel ChainedRedirect = CreateEditor(null);
		ChainedRedirect.Title = "Chain";
		ChainedRedirect.UrlSlug = "chain-attempt";
		ChainedRedirect.SelectedType = ArticleType.Redirect;
		ChainedRedirect.ArticleText = "{{Redirect already-redirect}}";
		Assert.IsType<PageResult>(await ChainedRedirect.OnPostAsync(default));
		Assert.Contains("itself a redirect", ChainedRedirect.ErrorMessage);

		// Redirect with file upload
		CreateEditModel FileRedirect = CreateEditor(null);
		FileRedirect.Title = "File Redirect";
		FileRedirect.UrlSlug = "file-redirect";
		FileRedirect.SelectedType = ArticleType.Redirect;
		FileRedirect.ArticleText = "{{Redirect 1994}}";
		using MemoryStream DummyStream = new(new byte[1]);
		FileRedirect.UploadedFile = new FormFile(DummyStream, 0, 1, "UploadedFile", "image.png");
		Assert.IsType<PageResult>(await FileRedirect.OnPostAsync(default));
		Assert.Contains("cannot have an attached file", FileRedirect.ErrorMessage);

		// Valid creation + update validation via ArticleRevisionService
		CreateEditModel ValidCreate = CreateEditor(null);
		ValidCreate.Title = "1984";
		ValidCreate.UrlSlug = "1984";
		ValidCreate.SelectedType = ArticleType.Redirect;
		ValidCreate.ArticleText = "{{Redirect 1994}}";
		RedirectResult Created = Assert.IsType<RedirectResult>(await ValidCreate.OnPostAsync(default));
		Assert.Equal("/1984", Created.Url);

		ArticleRevisionService Revisions = new(Context, NullLogger<ArticleRevisionService>.Instance, new());
		ArticleRevisionWorkflowException UpdateEx = await Assert.ThrowsAsync<ArticleRevisionWorkflowException>(() =>
			Revisions.UpdateArticleAsync(
				new ArticleRevisionUpdateCommand(
					OriginalUrlSlug: "1984",
					NewUrlSlug: "1984",
					SiteId: 1,
					Culture: "en",
					Title: "1984",
					DisplayTitle: null,
					Type: ArticleType.Redirect,
					CanonicalFileId: null,
					Text: "{{Redirect already-redirect}}",
					RevisionReason: "Bad edit",
					CreatedByUserId: EditorUser.Id),
				default));
		Assert.Equal(ArticleRevisionWorkflowFailureKind.Invalid, UpdateEx.Kind);
	}

	/// <summary>
	/// Verifies redirects match title search as <see cref="ArticleType.Redirect"/> while remaining excluded from body-snippet search.
	/// </summary>
	/// <returns>A task that completes when search assertions finish.</returns>
	[Fact]
	public async Task SearchIncludesRedirectTitlesAndExcludesRedirectBodyDirectives()
	{
		await SeedArticleAsync("1994", "1994", ArticleType.Article, "Warren Publishing renamed the anthology to *1994* in 1983.");
		await SeedArticleAsync("1984", "1984", ArticleType.Redirect, "{{Redirect 1994}}");

		ArticleSearchService Search = new(Context);

		IReadOnlyList<ArticleSearchResult> RedirectTitleHits = await Search.SuggestAsync("1984", default);
		ArticleSearchResult FirstHit = Assert.Single(RedirectTitleHits);
		Assert.Equal("1984", FirstHit.Title);
		Assert.Equal(ArticleType.Redirect, FirstHit.Type);
		Assert.True(FirstHit.IsTitleMatch);

		// Searching "1994" must not surface /1984 via its "{{Redirect 1994}}" directive body text.
		IReadOnlyList<ArticleSearchResult> TargetSearchHits = await Search.SearchAsync("1994", default);
		ArticleSearchResult TargetHit = Assert.Single(TargetSearchHits);
		Assert.Equal("1994", TargetHit.Title);
		Assert.Equal(ArticleType.Article, TargetHit.Type);
	}

	/// <summary>Checks that a former citation URL still requests a file when the article redirects to a section.</summary>
	/// <param name="Kind">The requested citation type.</param>
	/// <returns>A task verifying the target, handler and validated citation kind.</returns>
	[Theory]
	[InlineData("issue")]
	[InlineData("page")]
	public async Task CitationRedirectKeepsExportRequest(string Kind)
	{
		await SeedArticleAsync("target-issue", "Target Issue", ArticleType.Article, "{{Infobox PublicationIssue Publication=Example |#| CoverDate=March 1960}}");
		await SeedArticleAsync("old-issue", "Old Issue", ArticleType.Redirect, "{{Redirect /target-issue#history}}");
		ViewModel Export = CreateViewer("old-issue", new StubTempDataProvider());
		RedirectResult Target = Assert.IsType<RedirectResult>(await Export.OnGetCitationAsync(Kind, default));
		Assert.False(Target.Permanent);
		Assert.Equal($"/target-issue?handler=citation&kind={Kind}#history", Target.Url);
	}

	/// <summary>Ensures citation links still export the displayed revision after an intervening edit.</summary>
	/// <returns>A task verifying both RIS records and rejection of an unresolved revision.</returns>
	[Fact]
	public async Task CitationLinksRemainPinnedAcrossEdits()
	{
		const string Source = "{{Infobox PublicationIssue Publication=Example |#| Issue=№ 12 |#| CoverDate=May 2001}}";
		DateTimeOffset Created = await SeedArticleAsync("example", "Original", ArticleType.Article, Source);
		string Timestamp = ArticleHistoryModel.FormatRevisionTimestamp(Created);
		ViewModel Initial = CreateViewer("example", new StubTempDataProvider());
		Assert.IsType<PageResult>(await Initial.OnGetAsync(default));
		Assert.True(Initial.CanCiteIssue);
		Assert.Equal($"/example/revision/{Timestamp}", Initial.CitationRevisionPath);

		ArticleRevision Original = await Context.ArticleRevisions.SingleAsync();
		Original.IsCurrent = false;
		await Context.SaveChangesAsync();
		Context.ArticleRevisions.Add(Original with { Id = 0, IsCurrent = true, Title = "Updated", DateCreated = Created.AddDays(1) });
		await Context.SaveChangesAsync();

		ViewModel Historical = CreateViewer("example", new StubTempDataProvider());
		Historical.Revision = Timestamp;
		Assert.IsType<PageResult>(await Historical.OnGetAsync(default));
		Assert.False(Historical.AllowSearchEngineIndexingOfPage);
		Assert.Null(Historical.Head);

		foreach (string Kind in new[] { "issue", "page" })
		{
			ViewModel Export = CreateViewer("example", new StubTempDataProvider());
			Export.Revision = Timestamp;
			FileContentResult Result = Assert.IsType<FileContentResult>(await Export.OnGetCitationAsync(Kind, default));
			string Ris = System.Text.Encoding.UTF8.GetString(Result.FileContents);
			Assert.Contains("TI  - Original", Ris);
			Assert.DoesNotContain("Updated", Ris);
			Assert.Contains(Kind == "page" ? $"/example/revision/{Timestamp}" : "JF  - Example", Ris);
			Assert.Equal("noindex", Export.Response.Headers["X-Robots-Tag"].ToString());
		}

		ViewModel Missing = CreateViewer("example", new StubTempDataProvider());
		Missing.Revision = ArticleHistoryModel.FormatRevisionTimestamp(Created.AddHours(1));
		Assert.IsType<NotFoundResult>(await Missing.OnGetCitationAsync("page", default));
		ViewModel Latest = CreateViewer("example", new StubTempDataProvider());
		FileContentResult Current = Assert.IsType<FileContentResult>(await Latest.OnGetCitationAsync("page", default));
		Assert.Contains("TI  - Updated", System.Text.Encoding.UTF8.GetString(Current.FileContents));
	}

	/// <summary>Prevents a serial record from being offered or exported as a magazine issue.</summary>
	/// <returns>A task verifying the publication and ordinary article controls.</returns>
	[Fact]
	public async Task OnlyIssuesOfferMagazineRecords()
	{
		await SeedArticleAsync("journal", "Journal", ArticleType.Article, "{{Infobox Publication Publisher=Press}}");
		await SeedArticleAsync("story", "Story", ArticleType.Article, "Plain text.");
		ViewModel Serial = CreateViewer("journal", new StubTempDataProvider());
		Assert.IsType<NotFoundResult>(await Serial.OnGetCitationAsync("issue", default));
		Assert.False(Serial.CanCiteIssue);
		Assert.NotNull(Serial.CitationRevisionPath);
		ViewModel Story = CreateViewer("story", new StubTempDataProvider());
		Assert.IsType<PageResult>(await Story.OnGetAsync(default));
		Assert.Null(Story.CitationRevisionPath);
	}

	/// <summary>
	/// Seeds a current article revision in SQLite and returns its creation timestamp.
	/// </summary>
	private async Task<DateTimeOffset> SeedArticleAsync(string Slug, string Title, ArticleType Type, string Text)
	{
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = 1,
			Culture = "en",
			Title = Title,
			UrlSlug = Slug,
			Type = Type,
			Text = Text,
			IsCurrent = true,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorUser.Id,
			DateCreated = Now
		});
		await Context.SaveChangesAsync();
		return Now;
	}

	/// <summary>
	/// Creates an initialized <see cref="ViewModel"/> backed by the given <see cref="ITempDataProvider"/>.
	/// </summary>
	private ViewModel CreateViewer(string Slug, ITempDataProvider TempDataStore)
	{
		DefaultHttpContext Http = CreateHttpContext();
		SiteResolverService Resolver = new(Configuration, new HttpContextAccessor { HttpContext = Http });
		ArticleRevisionService Revisions = new(Context, NullLogger<ArticleRevisionService>.Instance, new());
		MarkdownPipelineFactory Pipeline = new(new TrustedLinkDomainList());
		ArticleRenderer Renderer = new(Context, Pipeline, Configuration, TestInfoboxSchemas.Catalog);
		ViewModel Viewer = new(Context, Resolver, Users, Renderer, Revisions, new(Context),
			new(Context, Pipeline, TestInfoboxSchemas.Catalog, new(Context),
				new(Options.Create(new FileStorageOptions()), NullLogger<PublicationShareImageCache>.Instance)), Pipeline)
		{ UrlSlug = Slug };
		Viewer.PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() };
		Viewer.TempData = new TempDataDictionary(Http, TempDataStore);
		Viewer.OnPageHandlerExecuting(new(Viewer.PageContext, [], new HandlerMethodDescriptor(), new Dictionary<string, object?>(), Viewer));
		return Viewer;
	}

	/// <summary>
	/// Creates an initialized history page that uses the same site and culture as the article viewer.
	/// </summary>
	/// <param name="Slug">The article slug from the requested history route.</param>
	/// <returns>The history page backed by the test SQLite database.</returns>
	private ArticleHistoryModel CreateHistory(string Slug)
	{
		DefaultHttpContext Http = CreateHttpContext();
		SiteResolverService Resolver = new(Configuration, new HttpContextAccessor { HttpContext = Http });
		ArticleHistoryModel Page = new(Context, Resolver) { UrlSlug = Slug };
		Page.PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() };
		Page.OnPageHandlerExecuting(new(Page.PageContext, [], new HandlerMethodDescriptor(), new Dictionary<string, object?>(), Page));
		return Page;
	}

	/// <summary>
	/// Creates an initialized <see cref="CreateEditModel"/> for editor validation tests.
	/// </summary>
	private CreateEditModel CreateEditor(string? Slug)
	{
		DefaultHttpContext Http = CreateHttpContext();
		SiteResolverService Resolver = new(Configuration, new HttpContextAccessor { HttpContext = Http });
		CreateEditModel Page = new(
			Context,
			Users,
			Resolver,
			new(Context, NullLogger<ArticleRevisionService>.Instance, new()),
			new(Context, Options.Create(new FileStorageOptions { SiteFilesPath = StorageRoot })),
			new MarkdownPipelineFactory(new TrustedLinkDomainList()),
			TestInfoboxSchemas.Catalog, new(), new(Context))
		{
			UrlSlug = Slug
		};
		Page.PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() };
		Page.OnPageHandlerExecuting(new(Page.PageContext, [], new HandlerMethodDescriptor(), new Dictionary<string, object?>(), Page));
		return Page;
	}

	/// <summary>
	/// Creates a test <see cref="DefaultHttpContext"/> with configured host and authenticated claims.
	/// </summary>
	private DefaultHttpContext CreateHttpContext()
	{
		DefaultHttpContext Http = new();
		Http.Request.Scheme = "https";
		Http.Request.Host = new("en.example.test");
		Http.User = new(new ClaimsIdentity(
			[new(ClaimTypes.NameIdentifier, EditorUser.Id.ToString()), new(ClaimTypes.Name, EditorUser.UserName!)],
			"Test"));
		return Http;
	}

	/// <summary>
	/// In-memory <see cref="ITempDataProvider"/> simulating per-request cookie round-trips across separate handlers.
	/// </summary>
	private sealed class StubTempDataProvider : ITempDataProvider
	{
		private IDictionary<string, object?> StoredValues = new Dictionary<string, object?>(StringComparer.Ordinal);

		/// <inheritdoc/>
		public IDictionary<string, object?> LoadTempData(HttpContext Context)
			=> new Dictionary<string, object?>(StoredValues, StringComparer.Ordinal);

		/// <inheritdoc/>
		public void SaveTempData(HttpContext Context, IDictionary<string, object?> Values)
			=> StoredValues = new Dictionary<string, object?>(Values, StringComparer.Ordinal);
	}
}
