using ImageMagick;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies the profile timestamps, visibility and activity queries against actual SQLite.
/// </summary>
public sealed class ProfileTests : IDisposable
{
	private static readonly MarkdownPipelineFactory PipelineFactory = new(new TrustedLinkDomainList());

	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");

	/// <summary>
	/// Creates a disposable database with the application's EF schema.
	/// </summary>
	public ProfileTests()
	{
		Connection.Open();
		using WikiWikiWorldDbContext Context = CreateContext();
		Context.Database.EnsureCreated();
	}

	/// <inheritdoc/>
	public void Dispose() => Connection.Dispose();

	/// <summary>Checks that invalid crops preserve the active picture and valid crops resolve on both sites.</summary>
	/// <returns>Completion after reloading the shared account from SQLite and checking both files.</returns>
	[Fact]
	public async Task PictureIsSharedOnlyAfterAValidCrop()
	{
		ProfileSeed Seed = await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		DirectoryInfo Root = Directory.CreateTempSubdirectory();
		try
		{
			ProfilePictureService Pictures = new(Context,
				Options.Create(new FileStorageOptions { SiteFilesPath = Root.FullName }),
				Options.Create(new SiteConfiguration { Sites = [new() { SiteId = 1 }, new() { SiteId = 2 }] }));
			using MagickImage Image = new(MagickColors.Blue, 512, 512);
			using MemoryStream Crop = new(Image.ToByteArray(MagickFormat.Png));
			Assert.True(await Pictures.SaveAsync(Seed.Sarah, new FormFile(Crop, 0, Crop.Length, "Picture", "crop.png"), CancellationToken.None));
			Guid? Picture = await Context.Users.Where(u => u.Id == Seed.Sarah).Select(u => u.ProfilePicGuid).SingleAsync();
			Assert.NotNull(Picture);
			foreach (string Site in new[] { "1", "2" })
			{
				using MagickImage Saved = new(Path.Combine(Root.FullName, Site, "profilepics", $"{Picture}.png"));
				Assert.Equal(512u, Saved.Width);
				Assert.Equal(512u, Saved.Height);
			}

			using MemoryStream Invalid = new([1, 2, 3]);
			Assert.False(await Pictures.SaveAsync(Seed.Sarah, new FormFile(Invalid, 0, Invalid.Length, "Picture", "crop.png"), CancellationToken.None));
			Assert.Equal(Picture, await Context.Users.Where(u => u.Id == Seed.Sarah).Select(u => u.ProfilePicGuid).SingleAsync());
		}
		finally
		{
			Root.Delete(recursive: true);
		}
	}

	/// <summary>Checks the admin card against the full contribution list, including older revisions.</summary>
	/// <returns>Completion after checking both directory and single-account queries against SQLite.</returns>
	[Fact]
	public async Task AdminContributionCountMatchesProfileHistory()
	{
		ProfileSeed Seed = await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		UserAdministrationService Directory = new(Context, new UpperInvariantLookupNormalizer());
		RegisteredUsersPage Results = await Directory.FindUsersAsync(null, null, null, false, 1, CancellationToken.None);
		ProfileContributionPage History = await CreateService(Context).GetContributionsAsync(Seed.Sarah, 1, 50, CancellationToken.None);

		Assert.Equal(4, History.Items.Count);
		Assert.Equal(History.Items.Count, Results.Accounts.Single(a => a.Id == Seed.Sarah).ContributionCount);
		Assert.Equal(2, Results.Accounts.Single(a => a.Id != Seed.Sarah).ContributionCount);
		Assert.Equal(History.Items.Count, (await Directory.FindAccountAsync(Seed.Sarah, CancellationToken.None))?.ContributionCount);
	}

	/// <summary>
	/// Relative times drop the "Updated" prefix and treat future instants as now.
	/// </summary>
	[Fact]
	public void RelativeTimeDropsPrefixAndClampsFuture()
	{
		DateTimeOffset Now = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);

		Assert.Equal("two hours ago", ProfileFormatting.ToRelativeTime(Now.AddHours(-2), Now));
		Assert.Equal("less than a minute ago", ProfileFormatting.ToRelativeTime(Now.AddMinutes(5), Now).ToLowerInvariant());
	}

	/// <summary>
	/// Totals are scoped to the current site, exclude user pages, and credit a start only for an article's first revision.
	/// </summary>
	/// <returns>Completion after verifying the profile data against SQLite.</returns>
	[Fact]
	public async Task HeaderTotalsAreSiteScopedAndExcludeUserPages()
	{
		ProfileSeed Seed = await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		ProfileService Service = CreateService(Context);

		ProfileHeader? Header = await Service.GetHeaderAsync("sarah", CreatePrincipal(Seed.Sarah), 1, CancellationToken.None);

		Assert.NotNull(Header);
		Assert.Equal("Sarah", Header.UserName);
		Assert.True(Header.IsOwner);
		Assert.Equal(4, Header.Stats.EditCount);
		Assert.Equal(2, Header.Stats.ArticlesEditedCount);
		Assert.Equal(1, Header.Stats.ArticlesStartedCount);
		Assert.False(Header.HasPublicBookmarkLists);
		Assert.True(Header.HasProfileArticle);
		Assert.False(Header.IsProfileArticleWritten);
		Assert.Null(Header.Summary);
		Assert.Equal(Seed.SarahJoined, Header.DateJoined);
	}

	/// <summary>
	/// A visitor sees the authored bio and no private lists.
	/// Accounts with the default join date fall back to their first revision.
	/// </summary>
	/// <returns>Completion after verifying the profile data against SQLite.</returns>
	[Fact]
	public async Task HeaderForVisitorReadsDirectivesAndFallsBackJoinDate()
	{
		ProfileSeed Seed = await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		ProfileService Service = CreateService(Context);

		ProfileHeader? Header = await Service.GetHeaderAsync("Mags", CreatePrincipal(Seed.Sarah), 1, CancellationToken.None);

		Assert.NotNull(Header);
		Assert.False(Header.IsOwner);
		Assert.False(Header.HasPublicBookmarkLists);
		Assert.True(Header.IsProfileArticleWritten);
		Assert.Equal("Collector of 1990s fashion titles.", Header.Summary);
		Assert.Equal(Seed.MagsFirstRevision, Header.DateJoined);
		Assert.Null(await Service.GetHeaderAsync("nobody", new ClaimsPrincipal(new ClaimsIdentity()), 1, CancellationToken.None));
	}

	/// <summary>
	/// Contributions are ordered by timestamp even when identifiers are not, mark creations, and page correctly.
	/// </summary>
	/// <returns>Completion after verifying the profile data against SQLite.</returns>
	[Fact]
	public async Task ContributionsOrderByTimestampAndPage()
	{
		ProfileSeed Seed = await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		ProfileService Service = CreateService(Context);

		ProfileContributionPage First = await Service.GetContributionsAsync(Seed.Sarah, 1, 3, CancellationToken.None);
		ProfileContributionPage Second = await Service.GetContributionsAsync(Seed.Sarah, 2, 3, CancellationToken.None);

		Assert.True(First.HasNextPage);
		Assert.False(Second.HasNextPage);
		ProfileActivityItem[] All = [.. First.Items, .. Second.Items];
		Assert.Equal(4, All.Length);
		Assert.Equal(All.OrderByDescending(i => i.Date).Select(i => i.Date), All.Select(i => i.Date));
		Assert.Equal(["Beta", "Alpha", "Beta", "Alpha"], All.Select(i => i.Title));
		Assert.Equal(ProfileActivityKind.Created, All[^1].Kind);
		Assert.All(All[..^1], i => Assert.Equal(ProfileActivityKind.Edited, i.Kind));
		Assert.StartsWith("/alpha/revision/", All[^1].Path, StringComparison.Ordinal);
	}

	/// <summary>
	/// Only the three latest public edits and talk posts from this site appear in the overview.
	/// </summary>
	/// <returns>Completion after verifying the profile data against SQLite.</returns>
	[Fact]
	public async Task OverviewMergesAndLimitsPublicActivity()
	{
		ProfileSeed Seed = await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		ProfileService Service = CreateService(Context);
		ProfileHeader Header = (await Service.GetHeaderAsync("Sarah", CreatePrincipal(Seed.Sarah), 1, CancellationToken.None))!;

		ProfileOverview Overview = await Service.GetOverviewAsync(Header, CancellationToken.None);

		Assert.Equal(3, Overview.RecentActivity.Count);
		Assert.Equal(Seed.LatestPost, Overview.RecentActivity[0].Date);
		Assert.Equal("/alpha", Overview.RecentActivity[2].Path);
		Assert.Equal(ProfileActivityKind.Discussed, Overview.RecentActivity[0].Kind);
		Assert.Equal("/beta/talk/sources", Overview.RecentActivity[0].Path);
		Assert.Equal("Beta", Overview.RecentActivity[0].Title);
		Assert.Equal("Sources", Overview.RecentActivity[0].Summary);
		Assert.Equal("/beta", Overview.RecentActivity[1].Path);
		Assert.Null(Overview.ProfileArticle);
	}

	/// <summary>Private lists are undiscoverable. Even an empty public list makes the visitor link available.</summary>
	/// <returns>Completion after checking the same anonymous viewer before and after publication.</returns>
	[Fact]
	public async Task PublicListsLinkTracksListVisibility()
	{
		await SeedAsync();
		await using WikiWikiWorldDbContext Context = CreateContext(SiteId: 1);
		ProfileService Service = CreateService(Context);
		ClaimsPrincipal Visitor = new(new ClaimsIdentity());
		ProfileHeader Before = (await Service.GetHeaderAsync("Sarah", Visitor, 1, default))!;
		Assert.False(Before.IsViewerAuthenticated);
		Assert.False(Before.HasPublicBookmarkLists);
		Context.BookmarkLists.Add(new BookmarkList
		{
			SiteId = 1, Name = "Covers", IsPublic = true, CreatedByUserId = Before.UserId, DateCreated = DateTimeOffset.UtcNow
		});
		await Context.SaveChangesAsync();

		ProfileHeader After = (await Service.GetHeaderAsync("Sarah", Visitor, 1, default))!;
		Assert.True(After.HasPublicBookmarkLists);
	}

	/// <summary>
	/// The IDs and instants created by <see cref="SeedAsync"/>.
	/// </summary>
	/// <param name="Sarah">The main user's identifier.</param>
	/// <param name="SarahJoined">The main user's recorded join date.</param>
	/// <param name="LatestPost">The main user's most recent site-1 talk post.</param>
	/// <param name="MagsFirstRevision">The first revision time of the user with a default join date.</param>
	private sealed record class ProfileSeed(Guid Sarah, DateTimeOffset SarahJoined, DateTimeOffset LatestPost, DateTimeOffset MagsFirstRevision);

	/// <summary>
	/// Seeds two users, two articles with interleaved edits whose identifiers run against time, user pages, talk posts
	/// on two sites, and a bookmark.
	/// </summary>
	/// <returns>The identifiers and instants the tests assert against.</returns>
	private async Task<ProfileSeed> SeedAsync()
	{
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		Guid Sarah = Guid.NewGuid();
		Guid Mags = Guid.NewGuid();
		DateTimeOffset SarahJoined = Now.AddYears(-2);
		DateTimeOffset MagsFirstRevision = Now.AddDays(-30);
		Guid Alpha = Guid.NewGuid();
		Guid Beta = Guid.NewGuid();
		Guid SarahPage = Guid.NewGuid();
		Guid MagsPage = Guid.NewGuid();

		await using WikiWikiWorldDbContext Context = CreateContext();
		Context.Users.AddRange(
			new User { Id = Sarah, UserName = "Sarah", NormalizedUserName = "SARAH", DateCreated = SarahJoined },
			new User { Id = Mags, UserName = "Mags", NormalizedUserName = "MAGS", DateCreated = default });

		// Inserted out of date order so identifier order and time order disagree.
		Context.ArticleRevisions.AddRange(
			Revision(Beta, "Beta", Sarah, Now.AddDays(-1), "{{Category Fashion magazines}}"),
			Revision(Alpha, "Alpha", Sarah, Now.AddDays(-10), "{{Category Fashion magazines}}\n{{Category Photography}}", IsCurrent: false),
			Revision(Alpha, "Alpha", Mags, Now.AddDays(-5), "{{Category Fashion magazines}}\n{{Category Photography}}", IsCurrent: false),
			Revision(Alpha, "Alpha", Sarah, Now.AddDays(-2), "{{Category Fashion magazines}}\n{{Category Photography}}"),
			Revision(Beta, "Beta", Mags, MagsFirstRevision, "{{Category Fashion magazines}}", IsCurrent: false),
			Revision(Beta, "Beta", Sarah, Now.AddDays(-3), "{{Category Fashion magazines}}", IsCurrent: false),
			Revision(SarahPage, "@Sarah", Sarah, Now.AddDays(-40), ArticleRevisionService.GetDefaultUserArticleText("Sarah"), ArticleType.User),
			Revision(MagsPage, "@Mags", Mags, Now.AddDays(-20), "{{Subtitle Style, citation, repeat.}}\n{{ShortDescription Collector of 1990s fashion titles.}}\n\nHello.", ArticleType.User),
			Revision(Guid.NewGuid(), "Elsewhere", Sarah, Now.AddDays(-1), "Other site", SiteId: 2));
		await Context.SaveChangesAsync();

		// Mags's first revision in date order is Beta's first; Sarah's Alpha revision at -10 days starts Alpha.
		ArticleTalkSubject SiteOneSubject = new()
		{
			SiteId = 1, CanonicalArticleId = Beta, Subject = "Sources", UrlSlug = "sources", CreatedByUserId = Mags, DateCreated = Now.AddDays(-4)
		};
		ArticleTalkSubject SiteTwoSubject = new()
		{
			SiteId = 2, CanonicalArticleId = Guid.NewGuid(), Subject = "Other", UrlSlug = "other", CreatedByUserId = Sarah, DateCreated = Now.AddDays(-4)
		};
		Context.ArticleTalkSubjects.AddRange(SiteOneSubject, SiteTwoSubject);
		await Context.SaveChangesAsync();

		DateTimeOffset LatestPost = Now.AddHours(-3);
		Context.ArticleTalkSubjectPosts.AddRange(
			new ArticleTalkSubjectPost { ArticleTalkSubjectId = SiteOneSubject.Id, Text = "Checked.", CreatedByUserId = Sarah, DateCreated = LatestPost },
			new ArticleTalkSubjectPost { ArticleTalkSubjectId = SiteTwoSubject.Id, Text = "Elsewhere.", CreatedByUserId = Sarah, DateCreated = Now.AddHours(-1) });

		BookmarkList List = new() { SiteId = 1, Name = "Bookmarks", IsDefault = true, CreatedByUserId = Sarah, DateCreated = Now };
		Context.BookmarkLists.Add(List);
		await Context.SaveChangesAsync();
		Context.Bookmarks.Add(new Bookmark { BookmarkListId = List.Id, SiteId = 1, CanonicalArticleId = Alpha, CreatedByUserId = Sarah, DateCreated = Now });
		await Context.SaveChangesAsync();

		return new ProfileSeed(Sarah, SarahJoined, LatestPost, MagsFirstRevision);
	}

	/// <summary>
	/// Creates a site-1 English revision whose slug is the lower-cased title, or the exact title for user pages, which
	/// keep the user name's case as the application stores them.
	/// </summary>
	/// <param name="CanonicalArticleId">The article identity.</param>
	/// <param name="Title">The article title, from which the slug is derived.</param>
	/// <param name="UserId">The author.</param>
	/// <param name="DateCreated">When the revision was saved.</param>
	/// <param name="Text">The Markdown source.</param>
	/// <param name="Type">The article namespace.</param>
	/// <param name="IsCurrent">Whether this is the article's current revision.</param>
	/// <param name="SiteId">The owning site.</param>
	/// <returns>An unsaved revision.</returns>
	private static ArticleRevision Revision(Guid CanonicalArticleId, string Title, Guid UserId, DateTimeOffset DateCreated, string Text,
		ArticleType Type = ArticleType.Article, bool IsCurrent = true, int SiteId = 1) => new()
	{
		CanonicalArticleId = CanonicalArticleId,
		SiteId = SiteId,
		Culture = "en",
		Title = Title,
		UrlSlug = Type == ArticleType.User ? Title : Title.ToLowerInvariant(),
		IsCurrent = IsCurrent,
		Type = Type,
		Text = Text,
		RevisionReason = "Test",
		CreatedByUserId = UserId,
		DateCreated = DateCreated
	};

	/// <summary>
	/// Creates a context on the shared connection, scoped to one site and culture when a site is given.
	/// </summary>
	/// <param name="SiteId">The site whose query filters to apply, or <see langword="null"/> for unfiltered seeding.</param>
	/// <returns>A new context with category indexing enabled.</returns>
	private WikiWikiWorldDbContext CreateContext(int? SiteId = null)
	{
		DbContextOptions<WikiWikiWorldDbContext> Options = new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Connection)
			.AddInterceptors(new CategoryMembershipSaveInterceptor(PipelineFactory))
			.Options;
		return SiteId is { } Site ? new(Options, new FixedSiteContext(Site)) : new(Options);
	}

	/// <summary>
	/// Creates the service with a real Identity user manager over the test context.
	/// </summary>
	/// <param name="Context">The site-scoped context.</param>
	/// <returns>The profile service under test.</returns>
	private static ProfileService CreateService(WikiWikiWorldDbContext Context)
	{
		UserStore<User, Role, WikiWikiWorldDbContext, Guid> Store = new(Context);
		UserManager<User> UserManager = new(Store, Microsoft.Extensions.Options.Options.Create(new IdentityOptions()), new PasswordHasher<User>(),
			[], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<User>>.Instance);
		return new ProfileService(Context, UserManager, PipelineFactory, new PermissionService(Context));
	}

	/// <summary>
	/// Creates a signed-in principal carrying the user identifier claim Identity reads.
	/// </summary>
	/// <param name="UserId">The signed-in user.</param>
	/// <returns>An authenticated principal.</returns>
	private static ClaimsPrincipal CreatePrincipal(Guid UserId) =>
		new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId.ToString())], "Test"));

	/// <summary>
	/// A site context fixed to one site and English, so the context applies its site and culture filters.
	/// </summary>
	/// <param name="SiteId">The site to scope queries to.</param>
	private sealed class FixedSiteContext(int SiteId) : ISiteContextService
	{
		/// <inheritdoc/>
		public int? GetCurrentSiteId() => SiteId;

		/// <inheritdoc/>
		public string? GetCurrentCulture() => "en";
	}
}
