using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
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
