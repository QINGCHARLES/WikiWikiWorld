using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises Talk delivery, privacy and reader state on SQLite without request filters masking missing scope checks.</summary>
public sealed class NotificationTests : IDisposable
{
	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
	private readonly WikiWikiWorldDbContext Context;
	private readonly NotificationService Service;
	private readonly InboxOwner Starter = new(Guid.NewGuid(), 1, "en");
	private readonly InboxOwner Writer = new(Guid.NewGuid(), 1, "en");
	private readonly ArticleTalkSubject Topic;
	private readonly ArticleRevision Article;

	/// <summary>Creates a public article with an opening post but no historical deliveries.</summary>
	public NotificationTests()
	{
		Connection.Open();
		Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		Context.Database.EnsureCreated();
		Service = new(Context);
		Context.Users.AddRange(new User { Id = Starter.UserId, UserName = "Ada" }, new User { Id = Writer.UserId, UserName = "Sam" });
		Article = new()
		{
			SiteId = 1, Culture = "en", CanonicalArticleId = Guid.NewGuid(), IsCurrent = true,
			Title = "Review", UrlSlug = "review", Text = "Review", RevisionReason = "Created", CreatedByUserId = Starter.UserId
		};
		Topic = new()
		{
			SiteId = 1, CanonicalArticleId = Article.CanonicalArticleId, CreatedByUserId = Starter.UserId,
			UrlSlug = "covers", Subject = "Covers"
		};
		Topic.ArticleTalkSubjectPosts.Add(new() { Text = "Opening", CreatedByUserId = Starter.UserId });
		Context.AddRange(Article, Topic);
		Context.SaveChanges();
		Context.ChangeTracker.Clear();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Context.Dispose();
		Connection.Dispose();
	}

	/// <summary>Uses the real write boundary, then simulates an independent request.</summary>
	/// <param name="Author">Contributor replying.</param>
	/// <param name="Parent">Specific reply target, omitted for a general reply.</param>
	/// <returns>The generated source post ID.</returns>
	private async Task<int> ReplyAsync(InboxOwner Author, int? Parent = null)
	{
		ArticleTalkSubjectPost Post = new()
		{
			ArticleTalkSubjectId = Topic.Id, CreatedByUserId = Author.UserId, ParentTalkSubjectPostId = Parent,
			DateCreated = DateTimeOffset.UtcNow, Text = "The June cover"
		};
		Assert.True(await Service.SaveReplyAsync(Topic, "en", Post, default));
		Context.ChangeTracker.Clear();
		return Post.Id;
	}

	/// <summary>General replies go to the starter, nested replies to their parent author, and self-replies stay silent.</summary>
	/// <returns>Completion after verifying both inboxes and a renamed destination.</returns>
	[Fact]
	public async Task RepliesFollowTheRightAuthorAndCurrentArticle()
	{
		int First = await ReplyAsync(Writer);
		int Nested = await ReplyAsync(Starter, First);
		await ReplyAsync(Writer, First);
		await ReplyAsync(Starter);
		Assert.Equal(2, await Context.Notifications.CountAsync());
		ReplyAlert Alert = Assert.Single((await Service.LoadAsync(Writer, true, null, null, default)).Items);
		Assert.Equal("Review", Alert.Title);
		Assert.Equal("Covers", Alert.Subject);
		Assert.Equal("Ada", Alert.Author);
		Assert.Equal(Starter.UserId, Alert.AuthorId);
		Assert.Equal(1, await Service.CountUnreadAsync(Writer, default));
		await Context.ArticleRevisions.ExecuteUpdateAsync(p => p.SetProperty(a => a.UrlSlug, "renamed"));
		Assert.Equal($"/renamed/talk/covers#post-{Nested}", await Service.OpenAsync(Writer, Alert.Id, default));
		Assert.Equal(0, await Service.CountUnreadAsync(Writer, default));
		Assert.Equal(1, await Service.CountUnreadAsync(Starter, default));
	}

	/// <summary>Foreign account, site and culture cannot read, hide, acknowledge or mute another inbox.</summary>
	/// <returns>Completion after the source disappears and its badge clears.</returns>
	[Fact]
	public async Task ScopeAndDeletionApplyToEveryDestination()
	{
		int Post = await ReplyAsync(Writer);
		int Id = await Context.Notifications.Select(n => n.Id).SingleAsync();
		foreach (InboxOwner Other in new[] { Writer, Starter with { SiteId = 2 }, Starter with { Culture = "ar" } })
		{
			Assert.Empty((await Service.LoadAsync(Other, false, null, null, default)).Items);
			Assert.Null(await Service.OpenAsync(Other, Id, default));
			Assert.False(await Service.SetHiddenAsync(Other, Id, true, default));
			Assert.False(await Service.MuteAsync(Other, Id, default));
			await Service.SetReadAsync(Other, Id, true, true, default);
		}
		Assert.Equal(1, await Service.CountUnreadAsync(Starter, default));
		await Context.ArticleTalkSubjectPosts.Where(p => p.Id == Post)
			.ExecuteUpdateAsync(p => p.SetProperty(x => x.DateDeleted, DateTimeOffset.UtcNow));
		Assert.Null(await Service.OpenAsync(Starter, Id, default));
		Assert.Equal(0, await Service.CountUnreadAsync(Starter, default));
		Assert.False(await Service.SaveReplyAsync(Topic, "en", new()
		{
			ArticleTalkSubjectId = Topic.Id, CreatedByUserId = Starter.UserId, ParentTalkSubjectPostId = Post, Text = "Late"
		}, default));
		Assert.Equal(2, await Context.ArticleTalkSubjectPosts.IgnoreQueryFilters().CountAsync());
	}

	/// <summary>Acknowledging from page two excludes newer arrivals. Hiding and restoring preserve unread state.</summary>
	/// <returns>Completion after verifying cursors, bulk and individual transitions.</returns>
	[Fact]
	public async Task SnapshotSpansPagesAndPreservesLaterReplies()
	{
		for (int i = 0; i < 51; i++)
		{
			await ReplyAsync(Writer);
		}
		InboxPage Page = await Service.LoadAsync(Starter, true, null, null, default);
		Assert.Equal(50, Page.Items.Count);
		Assert.True(Page.HasOlder);
		await ReplyAsync(Writer);
		InboxPage Older = await Service.LoadAsync(Starter, true, Page.Items[^1].Id, Page.Through, default);
		Assert.Single(Older.Items);
		Assert.False(Older.HasOlder);
		await Service.SetReadAsync(Starter, Older.Through, true, true, default);
		int Id = Assert.Single((await Service.LoadAsync(Starter, true, null, null, default)).Items).Id;
		Assert.True(Id > Page.Through);
		Assert.True(await Service.SetHiddenAsync(Starter, Id, true, default));
		Assert.Equal(0, await Service.CountUnreadAsync(Starter, default));
		Assert.True(await Service.SetHiddenAsync(Starter, Id, false, default));
		Assert.Equal(1, await Service.CountUnreadAsync(Starter, default));
		await Service.SetReadAsync(Starter, Id, true, false, default);
		Assert.Equal(0, await Service.CountUnreadAsync(Starter, default));
		await Service.SetReadAsync(Starter, Id, false, false, default);
		Assert.Equal(1, await Service.CountUnreadAsync(Starter, default));
	}

	/// <summary>Muting and opting out preserve history and never suppress the underlying public reply.</summary>
	/// <returns>Completion after delivery resumes.</returns>
	[Fact]
	public async Task PreferencesControlOnlyFutureDeliveries()
	{
		await ReplyAsync(Writer);
		int Id = await Context.Notifications.Select(n => n.Id).SingleAsync();
		Assert.True(await Service.MuteAsync(Starter, Id, default));
		await ReplyAsync(Writer);
		Assert.Single(await Service.MutedTopicsAsync(Starter, default));
		await Service.UnmuteAsync(Starter, Topic.Id, default);
		await Service.SetRepliesAsync(Starter, false, default);
		Assert.True(await Service.RepliesEnabledAsync(Starter with { Culture = "ja" }, default));
		await ReplyAsync(Writer);
		await Service.SetRepliesAsync(Starter, true, default);
		await ReplyAsync(Writer);
		Assert.Equal(2, await Service.CountUnreadAsync(Starter, default));
		Assert.Equal(5, await Context.ArticleTalkSubjectPosts.CountAsync());
	}

	/// <summary>A constraint failure inserting a receipt must roll back the associated public reply as well.</summary>
	/// <returns>Completion after checking both tables on a clean tracker.</returns>
	[Fact]
	public async Task FailedDeliveryRollsBackReply()
	{
		ArticleTalkSubject MissingRecipient = Topic with { CreatedByUserId = Guid.NewGuid() };
		await Assert.ThrowsAsync<DbUpdateException>(() => Service.SaveReplyAsync(MissingRecipient, "en", new()
		{
			ArticleTalkSubjectId = Topic.Id, CreatedByUserId = Writer.UserId, Text = "Uncommitted"
		}, default));
		Context.ChangeTracker.Clear();
		Assert.Single(await Context.ArticleTalkSubjectPosts.ToListAsync());
		Assert.Empty(await Context.Notifications.ToListAsync());
	}
}
