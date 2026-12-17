using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Pages.Admin;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Checks article naming and the data shown in the administrator workspace.</summary>
public sealed class AdminTests
{
	/// <summary>Allows a magazine named Admin while protecting every tool beneath the wiki namespace.</summary>
	/// <param name="Slug">The candidate article path.</param>
	/// <param name="Restricted">Whether this path belongs to the application.</param>
	[Theory]
	[InlineData("admin", false)]
	[InlineData("Admin", false)]
	[InlineData("admin/users", false)]
	[InlineData("wiki:admin", true)]
	[InlineData("Wiki:Admin/Downloads/Edit", true)]
	[InlineData("wiki:administrator", false)]
	public void AdminArticleAndWorkspaceHaveSeparatePaths(string Slug, bool Restricted)
	{
		Assert.Equal(Restricted, ArticleUrlHelper.IsRestrictedSlug(Slug));
	}

	/// <summary>Checks the home count against the review queue across languages, excluding deleted rows and other sites.</summary>
	/// <returns>A task that completes after both SQLite queries have run.</returns>
	[Fact]
	public async Task SubmittedCountMatchesSiteQueue()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options, new Edition());
		await Context.Database.EnsureCreatedAsync();
		Guid UserId = Guid.NewGuid();
		Context.Users.Add(new User { Id = UserId, UserName = "Contributor", DateCreated = DateTimeOffset.UtcNow });
		Context.PublicationUploadCopyrightExemptions.Add(new() { Id = 1, Code = "PUBLICDOMAIN" });
		Context.PublicationUploadQueueStatuses.AddRange(
			new PublicationUploadQueueStatus { Id = 7, Code = "SUBMITTED" },
			new PublicationUploadQueueStatus { Id = 8, Code = "POSTED" });
		PublicationUploadQueue Submission = new()
		{
			SiteId = 1,
			Culture = "en",
			DownloadUrl = "https://example.test/issue.pdf",
			SubmittedByUserId = UserId,
			DateCreated = DateTimeOffset.UtcNow,
			CopyrightExemptionId = 1,
			StatusId = 7
		};
		Context.PublicationUploadQueue.AddRange(Submission, Submission with { Culture = "ja" },
			Submission with { SiteId = 2 }, Submission with { DateDeleted = DateTimeOffset.UtcNow }, Submission with { StatusId = 8 });
		await Context.SaveChangesAsync();

		DownloadAdminService Downloads = new(Context);
		int Count = await Downloads.CountSubmittedAsync(CancellationToken.None);
		Assert.Equal(2, Count);
		Assert.Equal(Count, (await Downloads.ListQueueAsync(7, 1, CancellationToken.None)).TotalCount);
	}

	/// <summary>Checks the pane credits the same uploader as the editor and keeps files visible after account deletion.</summary>
	/// <param name="Deleted">Whether the file is in the deleted downloads view.</param>
	/// <returns>A task that completes after checking both account states in SQLite.</returns>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task DownloadPaneMatchesEditorAttribution(bool Deleted)
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options, new Edition());
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		await Context.Database.EnsureCreatedAsync();
		User Uploader = new() { Id = Guid.NewGuid(), UserName = "Contributor", DateCreated = Now };
		Context.Users.Add(Uploader);
		Context.DownloadUrls.Add(new DownloadUrl
		{
			SiteId = 1,
			HashSha256 = new string('a', 64),
			Filename = "issue.pdf",
			OriginalFilename = "issue.pdf",
			MimeType = "application/pdf",
			FileSizeBytes = 2048,
			DownloadUrls = "https://example.test/issue.pdf",
			UploadedByUserId = Uploader.Id,
			DateCreated = Now,
			DateDeleted = Deleted ? Now : null
		});
		await Context.SaveChangesAsync();

		DownloadAdminService Downloads = new(Context);
		DownloadListItem Item = Assert.Single((await Downloads.ListAsync(null, null, Deleted, 1, CancellationToken.None)).Items);
		Assert.Equal(Uploader.UserName, Item.UploadedByUserName);
		Assert.Equal(Item.UploadedByUserName, (await Downloads.GetAsync(Item.Id, CancellationToken.None))?.UploadedByUserName);

		Uploader.DateDeleted = Now;
		await Context.SaveChangesAsync();
		Item = Assert.Single((await Downloads.ListAsync(null, null, Deleted, 1, CancellationToken.None)).Items);
		Assert.Null(Item.UploadedByUserName);
	}

	/// <summary>Checks that filtering the directory by one role preserves the other roles in the selected account's details.</summary>
	/// <returns>A task that completes after the SQLite directory query.</returns>
	[Fact]
	public async Task DirectoryShowsAllAssignedRolesWhenFiltered()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid UserId = Guid.NewGuid();
		Context.Users.AddRange(new User { Id = UserId, UserName = "Reviewer" }, new User { Id = Guid.NewGuid(), UserName = "Reader" });
		Role Reviewer = new() { Id = Guid.NewGuid(), Name = "Reviewer" };
		Role Editor = new() { Id = Guid.NewGuid(), Name = "Editor" };
		Context.Roles.AddRange(Reviewer, Editor);
		Context.UserRoles.AddRange(new IdentityUserRole<Guid> { UserId = UserId, RoleId = Reviewer.Id },
			new IdentityUserRole<Guid> { UserId = UserId, RoleId = Editor.Id });
		await Context.SaveChangesAsync();

		UserAdministrationService Directory = new(Context, new UpperInvariantLookupNormalizer());
		RegisteredUsersPage Results = await Directory.FindUsersAsync(null, null, Reviewer.Id, false, 1, CancellationToken.None);
		RegisteredUser Account = Assert.Single(Results.Accounts);
		Assert.Equal(UserId, Account.Id);
		Assert.Equal(["Editor", "Reviewer"], Account.RoleNames);
		Assert.Equal(0, Account.ContributionCount);
	}

	/// <summary>Verifies an access change leaves the selected account available without altering filtered totals.</summary>
	/// <returns>A task that completes after disabling and re-enabling the account in SQLite.</returns>
	[Fact]
	public async Task SelectedAccountRemainsAvailableOutsideStatusFilter()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid Id = Guid.NewGuid();
		Context.Users.Add(new User { Id = Id, UserName = "Editor", DateCreated = DateTimeOffset.UtcNow });
		await Context.SaveChangesAsync();
		UserAdministrationService Directory = new(Context, new UpperInvariantLookupNormalizer());

		DefaultHttpContext Http = new();
		IOptions<SiteConfiguration> Sites = Options.Create(new SiteConfiguration());
		SiteResolverService Resolver = new(Sites, new HttpContextAccessor { HttpContext = Http });
		UsersModel Page = new(Directory, Resolver, Options.Create(new FileStorageOptions()), Sites)
		{
			PageContext = new() { HttpContext = Http, RouteData = new(), ActionDescriptor = new() },
			Search = "Edit",
			Oldest = true
		};
		foreach (bool Disabled in new[] { true, false })
		{
			Page.Disabled = !Disabled;
			RedirectToPageResult Redirect = Assert.IsType<RedirectToPageResult>(await Page.OnPostAsync(Id, Disabled, CancellationToken.None));
			Assert.NotNull(Redirect.RouteValues);
			Assert.Equal(Page.Search, Redirect.RouteValues["search"]);
			Assert.Equal(Page.Disabled, Redirect.RouteValues["disabled"]);
			Assert.Equal(Page.Oldest, Redirect.RouteValues["oldest"]);
			Page.SelectedAccountId = Assert.IsType<Guid>(Redirect.RouteValues["selected"]);
			await Page.OnGetAsync(CancellationToken.None);
			Assert.Empty(Page.Results.Accounts);
			Assert.Equal(0, Page.Results.TotalCount);
			Assert.NotNull(Page.OutsideResults);
			Assert.Equal(Id, Page.OutsideResults.Id);
			Assert.Equal(Disabled, Page.OutsideResults.IsDisabled);
		}
	}

	/// <summary>Applies the same query filters as an English request on site one.</summary>
	private sealed class Edition : ISiteContextService
	{
		/// <inheritdoc/>
		public int? GetCurrentSiteId() => 1;

		/// <inheritdoc/>
		public string? GetCurrentCulture() => "en";
	}
}
