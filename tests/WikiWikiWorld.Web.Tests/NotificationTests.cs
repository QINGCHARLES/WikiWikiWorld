using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises Talk delivery, privacy and reader state on SQLite without request filters masking missing scope checks.</summary>
public sealed class NotificationTests : IDisposable
{
	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
	private readonly WikiWikiWorldDbContext Context;
	private readonly NotificationService Service;
	private readonly TalkMentions Mentions;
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
		Mentions = new(Context, new MarkdownPipelineFactory(new TrustedLinkDomainList()), new UpperInvariantLookupNormalizer());
		Service = new(Context, Mentions, new PermissionService(Context));
		Context.Users.AddRange(new User { Id = Starter.UserId, UserName = "Ada", NormalizedUserName = "ADA" }, new User { Id = Writer.UserId, UserName = "Sam", NormalizedUserName = "SAM" });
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
	/// <param name="Text">Markdown body to exercise mention selection.</param>
	/// <returns>The generated source post ID.</returns>
	private async Task<int> ReplyAsync(InboxOwner Author, int? Parent = null, string Text = "The June cover")
	{
		ArticleTalkSubjectPost Post = new()
		{
			ArticleTalkSubjectId = Topic.Id, CreatedByUserId = Author.UserId, ParentTalkSubjectPostId = Parent,
			DateCreated = DateTimeOffset.UtcNow, Text = Text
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
		TalkAlert Alert = Assert.Single((await Service.LoadAsync(Writer, true, false, null, null, default)).Items);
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
			Assert.Empty((await Service.LoadAsync(Other, false, false, null, null, default)).Items);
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
		InboxPage Page = await Service.LoadAsync(Starter, true, false, null, null, default);
		Assert.Equal(50, Page.Items.Count);
		Assert.True(Page.HasOlder);
		await ReplyAsync(Writer);
		InboxPage Older = await Service.LoadAsync(Starter, true, false, Page.Items[^1].Id, Page.Through, default);
		Assert.Single(Older.Items);
		Assert.False(Older.HasOlder);
		await Service.SetReadAsync(Starter, Older.Through, true, true, default);
		int Id = Assert.Single((await Service.LoadAsync(Starter, true, false, null, null, default)).Items).Id;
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
		await Service.SetEnabledAsync(Starter, NotificationService.Reply, false, default);
		Assert.True(await Service.IsEnabledAsync(Starter with { Culture = "ja" }, NotificationService.Reply, default));
		await ReplyAsync(Writer);
		await Service.SetEnabledAsync(Starter, NotificationService.Reply, true, default);
		await ReplyAsync(Writer);
		Assert.Equal(2, await Service.CountUnreadAsync(Starter, default));
		Assert.Equal(5, await Context.ArticleTalkSubjectPosts.CountAsync());
	}

	/// <summary>Opening mentions produce one receipt and open the new thread at its actual opening post.</summary>
	/// <returns>Completion after checking generated IDs, the filtered inbox and exact anchor.</returns>
	[Fact]
	public async Task OpeningMentionsLinkToTheNewPost()
	{
		ArticleTalkSubject NewTopic = new()
		{
			SiteId = 1, CanonicalArticleId = Article.CanonicalArticleId, CreatedByUserId = Writer.UserId,
			Subject = "Dates", UrlSlug = "dates"
		};
		ArticleTalkSubjectPost Opening = new() { Text = "Hello @aDa, @Ada. @Sam @missing", CreatedByUserId = Writer.UserId };
		NewTopic.ArticleTalkSubjectPosts.Add(Opening);
		await Service.SaveTopicAsync(NewTopic, "en", default);
		Context.ChangeTracker.Clear();
		Assert.Single(await Context.Notifications.ToListAsync());
		await ReplyAsync(Writer);
		InboxPage Page = await Service.LoadAsync(Starter, false, true, null, null, default);
		TalkAlert Alert = Assert.Single(Page.Items);
		Assert.True(Alert.IsMention);
		Assert.True(Page.Through > Alert.Id);
		Assert.Equal($"/review/talk/dates#post-{Opening.Id}", await Service.OpenAsync(Starter, Alert.Id, default));
		Assert.Equal(1, await Service.CountUnreadAsync(Starter, default));
		Assert.Empty((await Service.LoadAsync(Starter, true, true, null, null, default)).Items);
	}

	/// <summary>Off switches apply independently before deduplication and thread mutes override both activities.</summary>
	/// <returns>Completion after testing the same recipient as a reply target and explicit mention.</returns>
	[Fact]
	public async Task ReplyWinsWhenBothKindsAreEnabled()
	{
		await ReplyAsync(Writer, Text: "@Ada and @ADA");
		Notification First = Assert.Single(await Context.Notifications.ToListAsync());
		Assert.Equal("Reply", First.Kind);
		await Service.SetEnabledAsync(Starter, NotificationService.Reply, false, default);
		await ReplyAsync(Writer, Text: "@Ada");
		Assert.Single((await Service.LoadAsync(Starter, false, true, null, null, default)).Items);
		await Service.SetEnabledAsync(Starter, NotificationService.Mention, false, default);
		Assert.True(await Service.IsEnabledAsync(Starter with { Culture = "ja" }, NotificationService.Mention, default));
		await ReplyAsync(Writer, Text: "@Ada");
		Assert.Equal(2, await Service.CountUnreadAsync(Starter, default));
		await Service.SetEnabledAsync(Starter, NotificationService.Reply, true, default);
		await ReplyAsync(Writer, Text: "@Ada");
		Assert.Equal(3, await Service.CountUnreadAsync(Starter, default));
		await Service.SetEnabledAsync(Starter, NotificationService.Mention, true, default);
		Assert.True(await Service.MuteAsync(Starter, First.Id, default));
		await ReplyAsync(Writer, Text: "@Ada");
		Assert.Equal(3, await Service.CountUnreadAsync(Starter, default));
	}

	/// <summary>Only authored prose becomes a profile link or mention, with no unsupported markup reaching HTML.</summary>
	/// <returns>Completion after comparing directory resolution, rendered output and delivery candidates.</returns>
	[Fact]
	public async Task MentionLinksRespectMarkdownAndTokenBoundaries()
	{
		string Excluded = """
			> @Ada
			> **@Sam**

			`@Ada` [@Ada](https://example.org/@Sam) ![alt @Ada](/x.png)
			hello@Ada @Ada@example.org @Ada_More x@Sam @Samé /@Ada/profile \@Ada

			```
			@Sam
			```
			""";
		Assert.Empty(await Mentions.RecipientsAsync(new() { Text = Excluded, CreatedByUserId = Guid.NewGuid() }, default));
		IReadOnlyList<string> Html = await Mentions.RenderAsync([Excluded, "**@aDa** (@Sam), @unknown, @Ada. <script>alert(1)</script>"], default);
		Assert.DoesNotContain("href=\"/@Sam\"", Html[0]);
		Assert.DoesNotContain("href=\"/@Ada\"", Html[0]);
		Assert.Contains("<strong><a href=\"/@Ada\">@aDa</a></strong>", Html[1]);
		Assert.Contains("(<a href=\"/@Sam\">@Sam</a>), @unknown, <a href=\"/@Ada\">@Ada</a>.", Html[1]);
		Assert.DoesNotContain("<script>", Html[1]);
		Assert.Empty(await Context.Notifications.ToListAsync());
	}

	/// <summary>A nested reply can alert the parent directly and the starter by name, with one shared anchor.</summary>
	/// <returns>Completion after checking both accounts and a second post after the starter mutes the thread.</returns>
	[Fact]
	public async Task NestedReplyAlsoMentionsAnotherAccount()
	{
		int Parent = await ReplyAsync(Writer);
		InboxOwner Contributor = new(Guid.NewGuid(), 1, "en");
		Context.Users.Add(new User { Id = Contributor.UserId, UserName = "Jay", NormalizedUserName = "JAY" });
		await Context.SaveChangesAsync();
		int Post = await ReplyAsync(Contributor, Parent, "@Sam, ask @Ada. @ada might know.");
		TalkAlert Mention = Assert.Single((await Service.LoadAsync(Starter, false, true, null, null, default)).Items);
		TalkAlert Reply = Assert.Single((await Service.LoadAsync(Writer, false, false, null, null, default)).Items);
		Assert.False(Reply.IsMention);
		string Path = $"/review/talk/covers#post-{Post}";
		Assert.Equal(Path, await Service.OpenAsync(Starter, Mention.Id, default));
		Assert.Equal(Path, await Service.OpenAsync(Writer, Reply.Id, default));
		Assert.True(await Service.MuteAsync(Starter, Mention.Id, default));
		await ReplyAsync(Contributor, Parent, "Again @Ada");
		Assert.Single((await Service.LoadAsync(Starter, false, true, null, null, default)).Items);
		Assert.Equal(1, await Service.CountUnreadAsync(Writer, default));
	}

	/// <summary>Bounded suggestions and actual delivery preserve public username punctuation and posting order.</summary>
	/// <returns>Completion after a reply with more valid tags than the recipient limit.</returns>
	[Fact]
	public async Task BoundedMentionsAreIndependentOfTheParentAlert()
	{
		string[] Names = [.. Enumerable.Range(0, 12).Select(i => $"Test_{i}.a+b-c")];
		User[] Accounts = [.. Names.Select(n => new User { Id = Guid.NewGuid(), UserName = n, NormalizedUserName = n.ToUpperInvariant() })];
		Context.Users.AddRange(Accounts);
		await Context.SaveChangesAsync();
		Assert.Equal(6, (await Mentions.SuggestAsync("te", Writer.UserId, default)).Count);
		Assert.Empty(await Mentions.SuggestAsync("sam", Writer.UserId, default));
		Assert.Empty(await Mentions.SuggestAsync("someone@example", Writer.UserId, default));
		Assert.Equal(Names[2], Assert.Single(await Mentions.SuggestAsync("test_2.", Writer.UserId, default)));
		await ReplyAsync(Writer, Text: "@Missing @Sam " + string.Join(" ", Names.Select(n => "@" + n)));
		List<Notification> Receipts = await Context.Notifications.ToListAsync();
		Assert.Equal(Starter.UserId, Assert.Single(Receipts, n => n.Kind == "Reply").RecipientUserId);
		Assert.Equal(Accounts.Take(TalkMentions.RecipientLimit).Select(a => a.Id).Order(),
			Receipts.Where(n => n.Kind == "Mention").Select(n => n.RecipientUserId).Order());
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
