using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Services;

/// <summary>Identifies a private inbox independently of the display name in the URL.</summary>
/// <param name="UserId">Account resolved from the authenticated viewer.</param>
/// <param name="SiteId">Host site.</param>
/// <param name="Culture">Host language edition.</param>
public readonly record struct InboxOwner(Guid UserId, int SiteId, string Culture);

/// <summary>Visible reply and its current public context, without any rendered Markdown.</summary>
/// <param name="Id">Recipient's receipt.</param>
/// <param name="Unread">Whether acknowledgement is still outstanding.</param>
/// <param name="DateCreated">Reply instant in UTC.</param>
/// <param name="Author">Public contributor name when available.</param>
/// <param name="AuthorId">Selects the same initial color as the contributor's Talk posts.</param>
/// <param name="Picture">Optional contributor portrait.</param>
/// <param name="Title">Current article title.</param>
/// <param name="Subject">Topic containing the reply.</param>
/// <param name="Excerpt">Plain text preview for Razor to encode.</param>
/// <param name="Muted">Whether new deliveries from this topic are silenced.</param>
public sealed record ReplyAlert(int Id, bool Unread, DateTimeOffset DateCreated, string? Author, Guid? AuthorId, Guid? Picture,
	string Title, string Subject, string Excerpt, bool Muted);

/// <summary>One bounded view with a high water mark shared across pages and filters.</summary>
/// <param name="Items">Visible alerts, newest first.</param>
/// <param name="Through">Inclusive upper ID for marking the entire inbox read.</param>
/// <param name="HasOlder">Whether another page is available.</param>
public sealed record InboxPage(IReadOnlyList<ReplyAlert> Items, int Through, bool HasOlder);

/// <summary>Delivers Talk replies and manages private receipt state within one site and language.</summary>
/// <param name="Context">Request context shared with the reply writer.</param>
public sealed class NotificationService(WikiWikiWorldDbContext Context)
{
	private const string Reply = "Reply";
	private const int PageSize = 50;

	/// <summary>Stages a reply and any eligible receipt for one atomic save. Rejects parents outside the visible thread.</summary>
	/// <param name="Topic">Topic resolved from the current article.</param>
	/// <param name="Culture">Language of the article hosting the topic.</param>
	/// <param name="Post">Validated new reply with its authenticated author.</param>
	/// <param name="CancellationToken">Cancels lookup and persistence.</param>
	/// <returns>False if the selected parent is missing, otherwise true after commit.</returns>
	public async Task<bool> SaveReplyAsync(ArticleTalkSubject Topic, string Culture, ArticleTalkSubjectPost Post, CancellationToken CancellationToken)
	{
		if (Post.ArticleTalkSubjectId != Topic.Id)
			return false;

		Guid Recipient = Topic.CreatedByUserId;
		if (Post.ParentTalkSubjectPostId is int ParentId)
		{
			Guid? Author = await Context.ArticleTalkSubjectPosts
				.Where(p => p.Id == ParentId && p.ArticleTalkSubjectId == Topic.Id)
				.Select(p => (Guid?)p.CreatedByUserId).SingleOrDefaultAsync(CancellationToken);
			if (Author is null)
				return false;

			Recipient = Author.Value;
		}

		InboxOwner Owner = new(Recipient, Topic.SiteId, Culture);
		if (Recipient != Post.CreatedByUserId && await RepliesEnabledAsync(Owner, CancellationToken)
			&& !await Mutes(Owner).AnyAsync(m => m.SubjectId == Topic.Id, CancellationToken))
		{
			Context.Notifications.Add(new()
			{
				RecipientUserId = Recipient, SiteId = Topic.SiteId, Culture = Culture,
				Kind = Reply, Post = Post, DateCreated = Post.DateCreated
			});
		}
		else
		{
			Context.ArticleTalkSubjectPosts.Add(Post);
		}

		await Context.SaveChangesAsync(CancellationToken);
		return true;
	}

	/// <summary>Defines the live source shared by paging, counting, state changes and redirects.</summary>
	private sealed class Source
	{
		/// <summary>Owned delivery and read state.</summary>
		public required Notification Receipt { get; init; }
		/// <summary>Topic to target or mute.</summary>
		public required ArticleTalkSubject Topic { get; init; }
		/// <summary>Resolves the current title and slug after any rename.</summary>
		public required ArticleRevision Article { get; init; }
	}

	/// <summary>Scopes to the recipient before following the original post to a live article.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Hidden">Select only hidden items for undo.</param>
	/// <returns>Composable query retaining all soft-deletion filters.</returns>
	private IQueryable<Source> Sources(InboxOwner Owner, bool Hidden = false)
	{
		IQueryable<Notification> Receipts = Context.Notifications.Where(n => n.RecipientUserId == Owner.UserId
			&& n.SiteId == Owner.SiteId && n.Culture == Owner.Culture);
		Receipts = Hidden ? Receipts.Where(n => n.DateHidden != null) : Receipts.Where(n => n.DateHidden == null);
		return from n in Receipts
			   join t in Context.ArticleTalkSubjects on n.Post.ArticleTalkSubjectId equals t.Id
			   join a in Context.ArticleRevisions on t.CanonicalArticleId equals a.CanonicalArticleId
			   where t.SiteId == Owner.SiteId && a.SiteId == Owner.SiteId && a.Culture == Owner.Culture && a.IsCurrent
			   select new Source { Receipt = n, Topic = t, Article = a };
	}

	/// <summary>Counts the same visible unread receipts as the inbox without loading post bodies.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="CancellationToken">Cancels the header query.</param>
	/// <returns>Exact personal count, excluding review work.</returns>
	public Task<int> CountUnreadAsync(InboxOwner Owner, CancellationToken CancellationToken) =>
		Sources(Owner).CountAsync(s => s.Receipt.DateRead == null, CancellationToken);

	/// <summary>Loads a bounded page and resolves authors and mute status in the same projection.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Unread">Restrict rows to outstanding alerts.</param>
	/// <param name="Before">Exclusive paging cursor, or null for newest.</param>
	/// <param name="Through">Original snapshot when paging, or null to start a new one.</param>
	/// <param name="CancellationToken">Cancels both snapshot and page queries.</param>
	/// <returns>Current public excerpts and local post links.</returns>
	public async Task<InboxPage> LoadAsync(InboxOwner Owner, bool Unread, int? Before, int? Through, CancellationToken CancellationToken)
	{
		IQueryable<Source> Query = Sources(Owner);
		int Cutoff = Through ?? await Query.MaxAsync(s => (int?)s.Receipt.Id, CancellationToken) ?? 0;
		Query = Query.Where(s => s.Receipt.Id <= Cutoff);
		if (Unread)
		{
			Query = Query.Where(s => s.Receipt.DateRead == null);
		}
		if (Before is int Cursor)
		{
			Query = Query.Where(s => s.Receipt.Id < Cursor);
		}

		IQueryable<MutedTalkSubject> Muted = Mutes(Owner);
		var Rows = await Query.LeftJoin(Context.Users, s => s.Receipt.Post.CreatedByUserId, u => u.Id,
			(s, u) => new
			{
				s.Receipt.Id, Unread = s.Receipt.DateRead == null, s.Receipt.DateCreated,
				Author = u == null ? null : u.UserName, AuthorId = u == null ? (Guid?)null : u.Id,
				Picture = u == null ? null : u.ProfilePicGuid,
				s.Article.Title, s.Topic.Subject,
				// SQLite counts Unicode code points here. Slicing the resulting UTF-16 string can split an emoji.
				Text = s.Receipt.Post.Text.Substring(0, 180), Truncated = s.Receipt.Post.Text.Length > 180,
				Muted = Muted.Any(m => m.SubjectId == s.Topic.Id)
			}).OrderByDescending(r => r.Id).Take(PageSize + 1).ToListAsync(CancellationToken);

		return new([.. Rows.Take(PageSize).Select(r => new ReplyAlert(r.Id, r.Unread, r.DateCreated, r.Author,
			r.AuthorId, r.Picture, r.Title, r.Subject, r.Truncated ? r.Text + "…" : r.Text, r.Muted))],
			Cutoff, Rows.Count > PageSize);
	}

	/// <summary>Builds the Talk route from trusted article and topic identifiers.</summary>
	/// <param name="Slug">Current article slug.</param>
	/// <param name="Type">Article namespace.</param>
	/// <param name="TopicSlug">Topic slug in that article.</param>
	/// <param name="PostId">Reply to reveal.</param>
	/// <returns>Local URL with the Talk fragment.</returns>
	private static string PostPath(string Slug, ArticleType Type, string TopicSlug, int PostId) =>
		ArticleUrlHelper.BuildRelativePath(Slug, Type, $"talk/{TopicSlug}#post-{PostId}");

	/// <summary>Rechecks visibility and marks only the clicked reply read.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Id">Receipt chosen in this inbox.</param>
	/// <param name="CancellationToken">Cancels lookup and acknowledgement.</param>
	/// <returns>The current local permalink or null if the item is unavailable.</returns>
	public async Task<string?> OpenAsync(InboxOwner Owner, int Id, CancellationToken CancellationToken)
	{
		var Target = await Sources(Owner).Where(s => s.Receipt.Id == Id)
			.Select(s => new { s.Receipt, s.Article.UrlSlug, s.Article.Type, TopicSlug = s.Topic.UrlSlug })
			.SingleOrDefaultAsync(CancellationToken);
		if (Target is null)
			return null;

		Target.Receipt.DateRead ??= DateTimeOffset.UtcNow;
		await Context.SaveChangesAsync(CancellationToken);
		return PostPath(Target.UrlSlug, Target.Type, Target.TopicSlug, Target.Receipt.PostId);
	}

	/// <summary>Sets read state for one item or acknowledges all visible items through a displayed snapshot.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Id">Receipt ID or inclusive bulk cutoff.</param>
	/// <param name="Read">Desired state.</param>
	/// <param name="All">Apply to all visible entries through the cutoff.</param>
	/// <param name="CancellationToken">Cancels the set update.</param>
	/// <returns>Completion of the scoped update.</returns>
	public Task SetReadAsync(InboxOwner Owner, int Id, bool Read, bool All, CancellationToken CancellationToken)
	{
		IQueryable<Source> Query = Sources(Owner);
		Query = All ? Query.Where(s => s.Receipt.Id <= Id) : Query.Where(s => s.Receipt.Id == Id);
		DateTimeOffset? Time = Read ? DateTimeOffset.UtcNow : null;
		return Query.Where(s => (s.Receipt.DateRead == null) == Read).Select(s => s.Receipt)
			.ExecuteUpdateAsync(p => p.SetProperty(n => n.DateRead, Time), CancellationToken);
	}

	/// <summary>Hides or restores an owned alert without changing its read state.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Id">Receipt ID.</param>
	/// <param name="Hidden">False undoes a previous hide.</param>
	/// <param name="CancellationToken">Cancels the set update.</param>
	/// <returns>Whether a visible state transition occurred.</returns>
	public async Task<bool> SetHiddenAsync(InboxOwner Owner, int Id, bool Hidden, CancellationToken CancellationToken)
	{
		DateTimeOffset? Time = Hidden ? DateTimeOffset.UtcNow : null;
		return await Sources(Owner, !Hidden).Where(s => s.Receipt.Id == Id).Select(s => s.Receipt)
			.ExecuteUpdateAsync(p => p.SetProperty(n => n.DateHidden, Time), CancellationToken) > 0;
	}

	/// <summary>Restricts mute lookups to the current account and edition.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <returns>Only this owner's mute rows.</returns>
	private IQueryable<MutedTalkSubject> Mutes(InboxOwner Owner) =>
		Context.MutedTalkSubjects.Where(m => m.RecipientUserId == Owner.UserId && m.SiteId == Owner.SiteId && m.Culture == Owner.Culture);

	/// <summary>Silences future activity using a visible receipt to identify the topic.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Id">Receipt for the requested topic.</param>
	/// <param name="CancellationToken">Cancels lookup and save.</param>
	/// <returns>Whether the topic was available.</returns>
	public async Task<bool> MuteAsync(InboxOwner Owner, int Id, CancellationToken CancellationToken)
	{
		int? Topic = await Sources(Owner).Where(s => s.Receipt.Id == Id).Select(s => (int?)s.Topic.Id)
			.SingleOrDefaultAsync(CancellationToken);
		if (Topic is null)
			return false;

		if (!await Mutes(Owner).AnyAsync(m => m.SubjectId == Topic.Value, CancellationToken))
		{
			Context.MutedTalkSubjects.Add(new()
			{
				RecipientUserId = Owner.UserId, SiteId = Owner.SiteId, Culture = Owner.Culture, SubjectId = Topic.Value
			});
			await Context.SaveChangesAsync(CancellationToken);
		}
		return true;
	}

	/// <summary>Restores future delivery even when the alert that muted the topic was hidden.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="SubjectId">Topic selected in settings.</param>
	/// <param name="CancellationToken">Cancels removal.</param>
	/// <returns>Completion of the scoped removal.</returns>
	public Task UnmuteAsync(InboxOwner Owner, int SubjectId, CancellationToken CancellationToken) =>
		Mutes(Owner).Where(m => m.SubjectId == SubjectId).ExecuteDeleteAsync(CancellationToken);

	/// <summary>Lists muted discussions with their current article titles for the settings view.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="CancellationToken">Cancels the lookup.</param>
	/// <returns>Topic names keyed by ID so identically titled topics remain distinct.</returns>
	public async Task<IReadOnlyDictionary<int, string>> MutedTopicsAsync(InboxOwner Owner, CancellationToken CancellationToken) =>
		await (from m in Mutes(Owner)
			   join t in Context.ArticleTalkSubjects on m.SubjectId equals t.Id
			   join a in Context.ArticleRevisions on t.CanonicalArticleId equals a.CanonicalArticleId
			   where t.SiteId == Owner.SiteId && a.SiteId == Owner.SiteId && a.Culture == Owner.Culture && a.IsCurrent
			   orderby t.Subject, t.Id
			   select new { t.Id, t.Subject, a.Title })
			.ToDictionaryAsync(t => t.Id, t => $"{t.Subject} · {t.Title}", CancellationToken);

	/// <summary>Queries the reply override without sharing preferences across editions.</summary>
	/// <param name="Owner">Recipient of future replies.</param>
	/// <returns>At most one preference.</returns>
	private IQueryable<NotificationPreference> Preference(InboxOwner Owner) =>
		Context.NotificationPreferences.Where(p => p.RecipientUserId == Owner.UserId && p.SiteId == Owner.SiteId
			&& p.Culture == Owner.Culture && p.Kind == Reply);

	/// <summary>Replies are enabled until the owner opts out.</summary>
	/// <param name="Owner">Recipient of future replies.</param>
	/// <param name="CancellationToken">Cancels preference lookup.</param>
	/// <returns>Whether future replies are enabled in this edition.</returns>
	public async Task<bool> RepliesEnabledAsync(InboxOwner Owner, CancellationToken CancellationToken) =>
		!await Preference(Owner).AnyAsync(p => !p.Enabled, CancellationToken);

	/// <summary>Changes delivery for future replies only, retaining all individual thread mutes.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Enabled">Desired delivery state.</param>
	/// <param name="CancellationToken">Cancels lookup and persistence.</param>
	/// <returns>Completion after the preference has been saved.</returns>
	public async Task SetRepliesAsync(InboxOwner Owner, bool Enabled, CancellationToken CancellationToken)
	{
		NotificationPreference? Setting = await Preference(Owner).SingleOrDefaultAsync(CancellationToken);
		if (Setting is null)
		{
			Context.NotificationPreferences.Add(new()
			{
				RecipientUserId = Owner.UserId, SiteId = Owner.SiteId, Culture = Owner.Culture, Kind = Reply, Enabled = Enabled
			});
		}
		else
		{
			Setting.Enabled = Enabled;
		}
		await Context.SaveChangesAsync(CancellationToken);
	}
}
