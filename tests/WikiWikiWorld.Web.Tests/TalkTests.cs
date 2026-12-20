using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Pages.Article;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Checks short discussion labels, moderation roles, and Talk page search indexing rules.</summary>
public sealed class TalkTests
{
	/// <summary>Only numeric durations take an elapsed-time suffix. UTC dates decide which day was yesterday.</summary>
	/// <param name="Minutes">Elapsed minutes before the fixed rendering instant.</param>
	/// <param name="Expected">Expected English wording at the boundary.</param>
	[Theory]
	[InlineData(-1, "Just now")]
	[InlineData(0, "Just now")]
	[InlineData(1, "1 min ago")]
	[InlineData(2, "2 mins ago")]
	[InlineData(23, "23 mins ago")]
	[InlineData(59, "59 mins ago")]
	[InlineData(60, "1 hr ago")]
	[InlineData(119, "1 hr ago")]
	[InlineData(120, "2 hrs ago")]
	[InlineData(720, "12 hrs ago")]
	[InlineData(1439, "23 hrs ago")]
	[InlineData(1440, "Yesterday")]
	[InlineData(2161, "2 days ago")]
	[InlineData(8640, "6 days ago")]
	[InlineData(10080, "Dec 5, 2026")]
	public void ShortTimeLabels(int Minutes, string Expected)
	{
		CultureInfo Previous = CultureInfo.CurrentUICulture;
		CultureInfo PreviousFormat = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
			DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
			DateTimeOffset Posted = Now.AddMinutes(-Minutes).ToOffset(TimeSpan.FromHours(9));
			Assert.Equal(Expected, TimeAgo.GetDiscussionTime(Now, Posted));
		}
		finally
		{
			CultureInfo.CurrentUICulture = Previous;
			CultureInfo.CurrentCulture = PreviousFormat;
		}
	}

	/// <summary>Editing rights alone must not give a contributor control over topic ordering.</summary>
	[Fact]
	public void OnlyModerationRolesCanPin()
	{
		Assert.True(AppRoles.Grants(new HashSet<string> { AppRoles.Moderator }, Permission.PinTalkTopics));
		Assert.True(AppRoles.Grants(new HashSet<string> { AppRoles.Administrator }, Permission.PinTalkTopics));
		Assert.False(AppRoles.Grants(new HashSet<string> { AppRoles.SeniorEditor, AppRoles.Bot }, Permission.PinTalkTopics));
		Assert.False(AppRoles.Grants(new HashSet<string>(), Permission.PinTalkTopics));
	}

	/// <summary>
	/// Verifies that the talk topic list is noindexed when empty or filtered by query string, and indexable with a canonical URL when populated.
	/// </summary>
	[Fact]
	public async Task TalkSubjectsIndexingFollowsContentAndQueryString()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		Context.Database.EnsureCreated();

		Guid AuthorId = Guid.NewGuid();
		Guid ArticleId = Guid.NewGuid();
		Context.Users.Add(new User { Id = AuthorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			SiteId = 1,
			Culture = "en",
			CanonicalArticleId = ArticleId,
			IsCurrent = true,
			Title = "Sample Article",
			UrlSlug = "sample-article",
			Text = "Article body.",
			RevisionReason = "Seed",
			CreatedByUserId = AuthorId
		});
		await Context.SaveChangesAsync();

		// 1) Empty talk page -> noindex and no canonical
		TalkSubjectsModel EmptyPage = CreateTalkSubjectsModel(Context, "sample-article");
		Assert.IsType<PageResult>(await EmptyPage.OnGetAsync(default));
		Assert.False(EmptyPage.AllowSearchEngineIndexingOfPage);
		Assert.Null(EmptyPage.CanonicalUrl);

		// 2) Topic with only soft-deleted posts -> still noindex
		ArticleTalkSubject DeletedPostTopic = new()
		{
			SiteId = 1,
			CanonicalArticleId = ArticleId,
			Subject = "Removed Topic",
			UrlSlug = "removed-topic",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow
		};
		DeletedPostTopic.ArticleTalkSubjectPosts.Add(new ArticleTalkSubjectPost
		{
			Text = "Gone",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow,
			DateDeleted = DateTimeOffset.UtcNow
		});
		Context.ArticleTalkSubjects.Add(DeletedPostTopic);
		await Context.SaveChangesAsync();

		TalkSubjectsModel SoftDeletedOnlyPage = CreateTalkSubjectsModel(Context, "sample-article");
		Assert.IsType<PageResult>(await SoftDeletedOnlyPage.OnGetAsync(default));
		Assert.False(SoftDeletedOnlyPage.AllowSearchEngineIndexingOfPage);
		Assert.Null(SoftDeletedOnlyPage.CanonicalUrl);

		// 3) Populated topic on clean URL -> indexable with canonical
		ArticleTalkSubject LiveTopic = new()
		{
			SiteId = 1,
			CanonicalArticleId = ArticleId,
			Subject = "Cover Notes",
			UrlSlug = "cover-notes",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow
		};
		LiveTopic.ArticleTalkSubjectPosts.Add(new ArticleTalkSubjectPost
		{
			Text = "First post.",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow
		});
		Context.ArticleTalkSubjects.Add(LiveTopic);
		await Context.SaveChangesAsync();

		TalkSubjectsModel PopulatedPage = CreateTalkSubjectsModel(Context, "sample-article");
		Assert.IsType<PageResult>(await PopulatedPage.OnGetAsync(default));
		Assert.True(PopulatedPage.AllowSearchEngineIndexingOfPage);
		Assert.Equal("https://en.example.test/sample-article/talk", PopulatedPage.CanonicalUrl);

		// 4) Populated topic with query string (?filter=unanswered) -> noindex, canonical still points to clean URL
		TalkSubjectsModel FilteredPage = CreateTalkSubjectsModel(Context, "sample-article", "?filter=unanswered");
		Assert.IsType<PageResult>(await FilteredPage.OnGetAsync(default));
		Assert.False(FilteredPage.AllowSearchEngineIndexingOfPage);
		Assert.Equal("https://en.example.test/sample-article/talk", FilteredPage.CanonicalUrl);
	}

	/// <summary>
	/// Verifies that a talk thread page is indexable only when it has visible posts and no query parameters.
	/// </summary>
	[Fact]
	public async Task TalkSubjectIndexingFollowsVisiblePostsAndQueryString()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		Context.Database.EnsureCreated();

		Guid AuthorId = Guid.NewGuid();
		Guid ArticleId = Guid.NewGuid();
		Context.Users.Add(new User { Id = AuthorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			SiteId = 1,
			Culture = "en",
			CanonicalArticleId = ArticleId,
			IsCurrent = true,
			Title = "Sample Article",
			UrlSlug = "sample-article",
			Text = "Article body.",
			RevisionReason = "Seed",
			CreatedByUserId = AuthorId
		});

		ArticleTalkSubject LiveTopic = new()
		{
			SiteId = 1,
			CanonicalArticleId = ArticleId,
			Subject = "Cover Notes",
			UrlSlug = "cover-notes",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow
		};
		LiveTopic.ArticleTalkSubjectPosts.Add(new ArticleTalkSubjectPost
		{
			Text = "Opening note.",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow
		});

		ArticleTalkSubject EmptyTopic = new()
		{
			SiteId = 1,
			CanonicalArticleId = ArticleId,
			Subject = "Empty Thread",
			UrlSlug = "empty-thread",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow
		};
		EmptyTopic.ArticleTalkSubjectPosts.Add(new ArticleTalkSubjectPost
		{
			Text = "Deleted note.",
			CreatedByUserId = AuthorId,
			DateCreated = DateTimeOffset.UtcNow,
			DateDeleted = DateTimeOffset.UtcNow
		});

		Context.ArticleTalkSubjects.AddRange(LiveTopic, EmptyTopic);
		await Context.SaveChangesAsync();

		// 1) Clean thread with visible posts -> indexable with canonical
		TalkSubjectModel CleanThread = CreateTalkSubjectModel(Context, "sample-article", "cover-notes");
		Assert.IsType<PageResult>(await CleanThread.OnGetAsync(null, default));
		Assert.True(CleanThread.AllowSearchEngineIndexingOfPage);
		Assert.Equal("https://en.example.test/sample-article/talk/cover-notes", CleanThread.CanonicalUrl);

		// 2) Thread with ?replyto query parameter -> noindex, canonical points to clean URL
		TalkSubjectModel ReplyThread = CreateTalkSubjectModel(Context, "sample-article", "cover-notes", "?replyto=1");
		Assert.IsType<PageResult>(await ReplyThread.OnGetAsync(1, default));
		Assert.False(ReplyThread.AllowSearchEngineIndexingOfPage);
		Assert.Equal("https://en.example.test/sample-article/talk/cover-notes", ReplyThread.CanonicalUrl);

		// 3) Thread with zero visible posts -> noindex and no canonical
		TalkSubjectModel EmptyThread = CreateTalkSubjectModel(Context, "sample-article", "empty-thread");
		Assert.IsType<PageResult>(await EmptyThread.OnGetAsync(null, default));
		Assert.False(EmptyThread.AllowSearchEngineIndexingOfPage);
		Assert.Null(EmptyThread.CanonicalUrl);
	}

	/// <summary>Creates an initialized <see cref="TalkSubjectsModel"/> for testing.</summary>
	/// <param name="Context">The SQLite database context.</param>
	/// <param name="ArticleSlug">The article slug.</param>
	/// <param name="QueryString">Optional raw query string (e.g. <c>?filter=unanswered</c>).</param>
	/// <returns>The configured page model.</returns>
	private static TalkSubjectsModel CreateTalkSubjectsModel(WikiWikiWorldDbContext Context, string ArticleSlug, string? QueryString = null)
	{
		DefaultHttpContext Http = CreateHttpContext(QueryString);
		SiteResolverService Resolver = CreateSiteResolver(Http);
		UserManager<User> Users = CreateUserManager(Context);
		TalkMentions Mentions = new(Context, new MarkdownPipelineFactory(new TrustedLinkDomainList()), new UpperInvariantLookupNormalizer());
		PermissionService Permissions = new(Context);
		NotificationService Notifications = new(Context, Mentions, Permissions);
		TalkSubjectsModel Model = new(Context, Resolver, Users, Mentions, Notifications, Permissions) { ArticleSlug = ArticleSlug };
		Model.PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() };
		Model.OnPageHandlerExecuting(new(Model.PageContext, [], new HandlerMethodDescriptor(), new Dictionary<string, object?>(), Model));
		return Model;
	}

	/// <summary>Creates an initialized <see cref="TalkSubjectModel"/> for testing.</summary>
	/// <param name="Context">The SQLite database context.</param>
	/// <param name="ArticleSlug">The article slug.</param>
	/// <param name="SubjectSlug">The discussion subject slug.</param>
	/// <param name="QueryString">Optional raw query string (e.g. <c>?replyto=1</c>).</param>
	/// <returns>The configured page model.</returns>
	private static TalkSubjectModel CreateTalkSubjectModel(WikiWikiWorldDbContext Context, string ArticleSlug, string SubjectSlug, string? QueryString = null)
	{
		DefaultHttpContext Http = CreateHttpContext(QueryString);
		SiteResolverService Resolver = CreateSiteResolver(Http);
		UserManager<User> Users = CreateUserManager(Context);
		TalkMentions Mentions = new(Context, new MarkdownPipelineFactory(new TrustedLinkDomainList()), new UpperInvariantLookupNormalizer());
		PermissionService Permissions = new(Context);
		NotificationService Notifications = new(Context, Mentions, Permissions);
		TalkSubjectModel Model = new(Context, Resolver, Users, Mentions, Permissions, Notifications)
		{
			ArticleSlug = ArticleSlug,
			SubjectSlug = SubjectSlug
		};
		Model.PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() };
		Model.OnPageHandlerExecuting(new(Model.PageContext, [], new HandlerMethodDescriptor(), new Dictionary<string, object?>(), Model));
		return Model;
	}

	/// <summary>Creates a test HTTP context for <c>https://en.example.test</c>.</summary>
	/// <param name="QueryString">Optional raw query string.</param>
	/// <returns>The initialized HTTP context.</returns>
	private static DefaultHttpContext CreateHttpContext(string? QueryString)
	{
		DefaultHttpContext Http = new();
		Http.Request.Scheme = "https";
		Http.Request.Host = new("en.example.test");
		if (!string.IsNullOrEmpty(QueryString))
		{
			Http.Request.QueryString = new(QueryString);
		}
		return Http;
	}

	/// <summary>Creates a <see cref="SiteResolverService"/> configured for <c>example.test</c>.</summary>
	/// <param name="Http">The request HTTP context.</param>
	/// <returns>The site resolver service.</returns>
	private static SiteResolverService CreateSiteResolver(DefaultHttpContext Http)
	{
		IOptions<SiteConfiguration> Config = Options.Create(new SiteConfiguration
		{
			Sites = [new() { SiteId = 1, Domains = ["example.test"], DefaultCulture = "en" }]
		});
		return new(Config, new HttpContextAccessor { HttpContext = Http });
	}

	/// <summary>Creates a minimal <see cref="UserManager{User}"/> backed by the test SQLite context.</summary>
	/// <param name="Context">The database context.</param>
	/// <returns>The user manager.</returns>
	private static UserManager<User> CreateUserManager(WikiWikiWorldDbContext Context) => new(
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
