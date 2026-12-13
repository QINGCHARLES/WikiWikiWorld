using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises permanent deletion of newest article and file revisions against SQLite and real files.</summary>
public sealed class RevisionPurgeTests : IDisposable
{
	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
	private readonly CategoryMembershipSaveInterceptor Interceptor = new(new MarkdownPipelineFactory(new TrustedLinkDomainList()));
	private readonly EditionCacheVersions Versions = new();
	private readonly string StorageRoot = Path.Combine(Path.GetTempPath(), $"WikiWikiWorld.RevisionPurgeTests-{Guid.NewGuid():N}");
	private readonly Guid UserId = Guid.NewGuid();

	/// <summary>Creates an isolated schema with one author.</summary>
	public RevisionPurgeTests()
	{
		Connection.Open();
		using WikiWikiWorldDbContext Context = CreateContext();
		Context.Database.EnsureCreated();
		Context.Users.Add(new() { Id = UserId, UserName = "Editor" });
		Context.SaveChanges();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Connection.Dispose();
		if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, recursive: true);
	}

	/// <summary>
	/// Purging a move restores the earlier revision at its own address with its own categories, removes the purged
	/// revision's memberships, invalidates the edition, and can be repeated down to the last revision.
	/// </summary>
	/// <returns>Completes after checking the database state.</returns>
	[Fact]
	public async Task PurgesNewestArticleRevisionAndRestoresPrevious()
	{
		ArticleRevision First = await SeedArticleAsync("original", "First\n\n{{Category Alpha}}");
		ArticleRevision Second;
		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			Second = await new ArticleRevisionService(Context, NullLogger<ArticleRevisionService>.Instance, Versions)
				.UpdateArticleAsync(new("original", "moved", 1, "en", "Moved", null, ArticleType.Article, null, "Second\n\n{{Category Beta}}", "Move", UserId), default);
		}
		long VersionBefore = Versions.GetVersion(1, "en");

		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			ArticleRevision Restored = await CreateService(Context).PurgeNewestArticleRevisionAsync(First.CanonicalArticleId, Second.Id, UserId, default);
			Assert.Equal(First.Id, Restored.Id);
		}

		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			List<ArticleRevision> Remaining = await Context.ArticleRevisions.IgnoreQueryFilters().ToListAsync();
			ArticleRevision Only = Assert.Single(Remaining);
			Assert.True(Only.IsCurrent);
			Assert.Equal("original", Only.UrlSlug);
			List<ArticleCategoryMembership> Memberships = await Context.ArticleCategoryMemberships.ToListAsync();
			Assert.Equal(First.Id, Assert.Single(Memberships).ArticleRevisionId);
			Assert.True(Versions.GetVersion(1, "en") > VersionBefore);

			ArticleRevisionWorkflowException Last = await Assert.ThrowsAsync<ArticleRevisionWorkflowException>(() =>
				CreateService(Context).PurgeNewestArticleRevisionAsync(First.CanonicalArticleId, First.Id, UserId, default));
			Assert.Equal(ArticleRevisionWorkflowFailureKind.Invalid, Last.Kind);
		}
	}

	/// <summary>
	/// A revision id that is no longer the newest is refused, and a reverted (soft-deleted) revision is skipped: the
	/// revision before it becomes current.
	/// </summary>
	/// <returns>Completes after checking both outcomes.</returns>
	[Fact]
	public async Task RefusesStaleRevisionAndSkipsRevertedOnes()
	{
		ArticleRevision First = await SeedArticleAsync("page", "One");
		ArticleRevision Third;
		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			ArticleRevisionService Revisions = new(Context, NullLogger<ArticleRevisionService>.Instance, Versions);
			ArticleRevisionUpdateCommand Edit = new("page", "page", 1, "en", "Page", null, ArticleType.Article, null, "Two", "Edit", UserId);
			await Revisions.UpdateArticleAsync(Edit, default);
			await Revisions.RevertToPreviousRevisionAsync("page", UserId, default);
			Third = await Revisions.UpdateArticleAsync(Edit with { Text = "Three" }, default);
		}

		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			ArticleRevisionWorkflowException Stale = await Assert.ThrowsAsync<ArticleRevisionWorkflowException>(() =>
				CreateService(Context).PurgeNewestArticleRevisionAsync(First.CanonicalArticleId, First.Id, UserId, default));
			Assert.Equal(ArticleRevisionWorkflowFailureKind.Conflict, Stale.Kind);
		}

		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			ArticleRevision Restored = await CreateService(Context).PurgeNewestArticleRevisionAsync(First.CanonicalArticleId, Third.Id, UserId, default);
			Assert.Equal(First.Id, Restored.Id);
			Assert.Equal(2, await Context.ArticleRevisions.IgnoreQueryFilters().CountAsync());
		}
	}

	/// <summary>When another article has taken the address the purge would restore, nothing changes.</summary>
	/// <returns>Completes after checking the refusal left both articles intact.</returns>
	[Fact]
	public async Task RefusesWhenRestoredAddressIsTaken()
	{
		ArticleRevision First = await SeedArticleAsync("shared", "One");
		ArticleRevision Moved;
		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			Moved = await new ArticleRevisionService(Context, NullLogger<ArticleRevisionService>.Instance, Versions)
				.UpdateArticleAsync(new("shared", "elsewhere", 1, "en", "Elsewhere", null, ArticleType.Article, null, "Two", "Move", UserId), default);
		}
		await SeedArticleAsync("shared", "Squatter");

		await using WikiWikiWorldDbContext Check = CreateContext();
		ArticleRevisionWorkflowException Taken = await Assert.ThrowsAsync<ArticleRevisionWorkflowException>(() =>
			CreateService(Check).PurgeNewestArticleRevisionAsync(First.CanonicalArticleId, Moved.Id, UserId, default));
		Assert.Equal(ArticleRevisionWorkflowFailureKind.Conflict, Taken.Kind);
		Assert.Equal(3, await Check.ArticleRevisions.IgnoreQueryFilters().CountAsync());
	}

	/// <summary>
	/// Purging a file's newest upload removes its row, its original and every copy made from it, leaves other uploads'
	/// files (including one whose id shares a prefix) alone, and makes the previous upload current.
	/// </summary>
	/// <returns>Completes after checking the database and the storage directory.</returns>
	[Fact]
	public async Task PurgesNewestUploadAndItsFiles()
	{
		Guid CanonicalFileId = Guid.NewGuid();
		await SeedArticleAsync("file:cover.jpg", "A cover", ArticleType.File, CanonicalFileId);
		FileRevision Older = await AddFileRevisionAsync(CanonicalFileId, IsCurrent: false, Offset: TimeSpan.FromDays(-1));
		FileRevision Newer = await AddFileRevisionAsync(CanonicalFileId, IsCurrent: true, Offset: TimeSpan.Zero);

		string Directory = Path.Combine(StorageRoot, "1", "images", CanonicalFileId.ToString());
		System.IO.Directory.CreateDirectory(Directory);
		string[] Purged = [$"{Newer.Id}.jpg", $"{Newer.Id}.jpg.w640.avif", $"{Newer.Id}.jpg.cover-social-v3.jpg"];
		string[] Kept = [$"{Older.Id}.jpg", $"{Older.Id}.jpg.w640.avif", $"{Newer.Id}0.jpg"];
		foreach (string Name in Purged.Concat(Kept)) await File.WriteAllTextAsync(Path.Combine(Directory, Name), Name);

		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			FileRevisionPurgeResult Result = await CreateService(Context).PurgeNewestFileRevisionAsync(CanonicalFileId, Newer.Id, UserId, default);
			Assert.Equal(Older.Id, Result.Restored.Id);
			Assert.Empty(Result.UndeletedPaths);
		}

		await using (WikiWikiWorldDbContext Context = CreateContext())
		{
			FileRevision Remaining = Assert.Single(await Context.FileRevisions.IgnoreQueryFilters().ToListAsync());
			Assert.Equal(Older.Id, Remaining.Id);
			Assert.True(Remaining.IsCurrent);
		}
		Assert.Equal(Kept.Order(StringComparer.Ordinal),
			System.IO.Directory.EnumerateFiles(Directory).Select(Path.GetFileName).Order(StringComparer.Ordinal));
	}

	/// <summary>Only administrators hold the purge permission.</summary>
	[Fact]
	public void OnlyAdministratorsMayPurge()
	{
		Assert.True(AppRoles.Grants(new HashSet<string> { AppRoles.Administrator }, Permission.PurgeRevisions));
		Assert.False(AppRoles.Grants(new HashSet<string> { AppRoles.SeniorEditor, AppRoles.Moderator, AppRoles.Bot }, Permission.PurgeRevisions));
	}

	/// <summary>Creates a unit of work on the shared connection with category indexing, as in production.</summary>
	/// <returns>A context disposed by its caller.</returns>
	private WikiWikiWorldDbContext CreateContext() =>
		new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).AddInterceptors(Interceptor).Options);

	/// <summary>Creates the service under test with storage in this test's disposable directory.</summary>
	/// <param name="Context">The unit of work.</param>
	/// <returns>The purge service.</returns>
	private RevisionPurgeService CreateService(WikiWikiWorldDbContext Context) => new(Context,
		new FileUploadStorageService(Context, Options.Create(new FileStorageOptions { SiteFilesPath = StorageRoot })),
		Versions, NullLogger<RevisionPurgeService>.Instance);

	/// <summary>Saves a new current article revision with a fresh identity.</summary>
	/// <param name="UrlSlug">The article address.</param>
	/// <param name="Text">The article text.</param>
	/// <param name="Type">The article type.</param>
	/// <param name="CanonicalFileId">The file the article describes, for file articles.</param>
	/// <returns>The saved revision.</returns>
	private async Task<ArticleRevision> SeedArticleAsync(string UrlSlug, string Text, ArticleType Type = ArticleType.Article, Guid? CanonicalFileId = null)
	{
		await using WikiWikiWorldDbContext Context = CreateContext();
		ArticleRevision Revision = new()
		{
			CanonicalArticleId = Guid.NewGuid(), SiteId = 1, Culture = "en", Title = UrlSlug, UrlSlug = UrlSlug, Type = Type,
			CanonicalFileId = CanonicalFileId, Text = Text, RevisionReason = "Create", CreatedByUserId = UserId,
			DateCreated = DateTimeOffset.UtcNow.AddDays(-2), IsCurrent = true
		};
		Context.ArticleRevisions.Add(Revision);
		await Context.SaveChangesAsync();
		return Revision;
	}

	/// <summary>Saves a JPEG upload row for a file.</summary>
	/// <param name="CanonicalFileId">The file identity.</param>
	/// <param name="IsCurrent">Whether it is the current upload.</param>
	/// <param name="Offset">How long ago, relative to now, it was uploaded.</param>
	/// <returns>The saved upload.</returns>
	private async Task<FileRevision> AddFileRevisionAsync(Guid CanonicalFileId, bool IsCurrent, TimeSpan Offset)
	{
		await using WikiWikiWorldDbContext Context = CreateContext();
		FileRevision Revision = new()
		{
			CanonicalFileId = CanonicalFileId, Type = FileType.Image2D, Filename = "cover.jpg", MimeType = "image/jpeg",
			FileSizeBytes = 10, RevisionReason = "Upload", SourceAndRevisionReasonCulture = "en", CreatedByUserId = UserId,
			DateCreated = DateTimeOffset.UtcNow + Offset, IsCurrent = IsCurrent
		};
		Context.FileRevisions.Add(Revision);
		await Context.SaveChangesAsync();
		return Revision;
	}
}
