using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Services;

/// <summary>Identifies a private inbox independently of the display name in the URL.</summary>
/// <param name="UserId">Account resolved from the authenticated viewer.</param>
/// <param name="SiteId">Host site.</param>
/// <param name="Culture">Host language edition.</param>
public readonly record struct InboxOwner(Guid UserId, int SiteId, string Culture);

/// <summary>Visible Talk activity and its current public context, without rendered Markdown.</summary>
/// <param name="Id">Recipient's receipt.</param>
/// <param name="Unread">Whether acknowledgement is still outstanding.</param>
/// <param name="IsMention">Selects mention wording for a direct tag in a topic or reply.</param>
/// <param name="DateCreated">Posting instant in UTC.</param>
/// <param name="Author">Public contributor name when available.</param>
/// <param name="AuthorId">Selects the same initial color as the contributor's Talk posts.</param>
/// <param name="Picture">Optional contributor portrait.</param>
/// <param name="Title">Current article title.</param>
/// <param name="Subject">Topic containing the post.</param>
/// <param name="Excerpt">Plain text preview for Razor to encode.</param>
/// <param name="Muted">Whether new deliveries from this topic are silenced.</param>
public sealed record TalkAlert(int Id, bool Unread, bool IsMention, DateTimeOffset DateCreated, string? Author, Guid? AuthorId, Guid? Picture,
	string Title, string Subject, string Excerpt, bool Muted);

/// <summary>One bounded view with a high water mark shared across pages and filters.</summary>
/// <param name="Items">Visible alerts, newest first.</param>
/// <param name="Through">Inclusive upper ID for marking the entire inbox read.</param>
/// <param name="HasOlder">Whether another page is available.</param>
public sealed record InboxPage(IReadOnlyList<TalkAlert> Items, int Through, bool HasOlder);

/// <summary>Delivers Talk replies and mentions and manages private receipts within one edition.</summary>
/// <param name="Context">Request context shared with the Talk writer.</param>
/// <param name="Mentions">Resolves explicit tags from the same prose that produces profile links.</param>
/// <param name="Permissions">Supplies who may see VIP-only topics, so their activity reaches and stays visible to only them.</param>
public sealed class NotificationService(WikiWikiWorldDbContext Context, TalkMentions Mentions, PermissionService Permissions)
{
	/// <summary>Persisted preference and delivery key for replies to a viewer's topic or post.</summary>
	public const string Reply = "Reply";
	/// <summary>Persisted preference and delivery key for direct mentions.</summary>
	public const string Mention = "Mention";
	private const int PageSize = 50;

	/// <summary>Commits a new topic, its opening post and direct mentions together. The opener is never a reply.</summary>
	/// <param name="Topic">New topic containing just its opening post.</param>
	/// <param name="Culture">Edition of the resolved article.</param>
	/// <param name="CancellationToken">Cancels recipient lookup and persistence.</param>
	/// <returns>Completion after the topic and receipts commit.</returns>
	public async Task SaveTopicAsync(ArticleTalkSubject Topic, string Culture, CancellationToken CancellationToken)
	{
		Context.ArticleTalkSubjects.Add(Topic);
		await StageAlertsAsync(Topic, Culture, Topic.ArticleTalkSubjectPosts.Single(), null, CancellationToken);
		await Context.SaveChangesAsync(CancellationToken);
	}

	/// <summary>Stages a reply and eligible alerts for one atomic save. Rejects parents outside the visible thread.</summary>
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

		Context.ArticleTalkSubjectPosts.Add(Post);
		await StageAlertsAsync(Topic, Culture, Post, Recipient, CancellationToken);
		await Context.SaveChangesAsync(CancellationToken);
		return true;
	}

	/// <summary>
	/// Applies thread mutes and independent opt-outs before choosing one alert per recipient, preferring replies. Activity
	/// in a VIP-only topic reaches only accounts that may see it.
	/// </summary>
	/// <param name="Topic">New or existing topic in the posting site.</param>
	/// <param name="Culture">Edition hosting the discussion.</param>
	/// <param name="Post">Tracked post that will supply the receipt foreign key.</param>
	/// <param name="ReplyTo">Parent author or topic starter for replies, null for an opening post.</param>
	/// <param name="CancellationToken">Cancels account and delivery-rule queries.</param>
	/// <returns>Completion after staging eligible receipts without saving the context.</returns>
	private async Task StageAlertsAsync(ArticleTalkSubject Topic, string Culture, ArticleTalkSubjectPost Post,
		Guid? ReplyTo, CancellationToken CancellationToken)
	{
		IReadOnlyList<Guid> Tagged = await Mentions.RecipientsAsync(Post, CancellationToken);
		HashSet<Guid> Recipients = [.. Tagged];
		if (ReplyTo is Guid Recipient && Recipient != Post.CreatedByUserId)
		{
			Recipients.Add(Recipient);
		}
		if (Recipients.Count == 0) return;

		if (Topic.DateRestricted is not null)
		{
			Recipients.IntersectWith(await Permissions.AccountsHolding(Permission.ViewRestrictedTalk)
				.Where(Id => Recipients.Contains(Id)).ToListAsync(CancellationToken));
			if (Recipients.Count == 0) return;
		}

		var Disabled = await Context.NotificationPreferences
			.Where(p => p.SiteId == Topic.SiteId && p.Culture == Culture && !p.Enabled && Recipients.Contains(p.RecipientUserId))
			.Select(p => new { p.RecipientUserId, p.Kind }).ToListAsync(CancellationToken);
		if (Topic.Id != 0)
		{
			Recipients.ExceptWith(await Context.MutedTalkSubjects
				.Where(m => m.SiteId == Topic.SiteId && m.Culture == Culture && m.SubjectId == Topic.Id && Recipients.Contains(m.RecipientUserId))
				.Select(m => m.RecipientUserId).ToListAsync(CancellationToken));
		}
		foreach (Guid Id in Recipients)
		{
			bool IsReply = Id == ReplyTo && !Disabled.Any(p => p.RecipientUserId == Id && p.Kind == Reply);
			if (!IsReply && (!Tagged.Contains(Id) || Disabled.Any(p => p.RecipientUserId == Id && p.Kind == Mention))) continue;
			Context.Notifications.Add(new()
			{
				RecipientUserId = Id, SiteId = Topic.SiteId, Culture = Culture,
				Kind = IsReply ? Reply : Mention, Post = Post, DateCreated = Post.DateCreated
			});
		}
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

	/// <summary>
	/// Scopes to the recipient before following the original post to a live article. Receipts from VIP-only topics stay
	/// out of every inbox view, count and action while the owner cannot see those topics, as when a topic is restricted
	/// after delivery or the owner loses the role.
	/// </summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Hidden">Select only hidden items for undo.</param>
	/// <returns>Composable query retaining all soft-deletion filters.</returns>
	private IQueryable<Source> Sources(InboxOwner Owner, bool Hidden = false)
	{
		IQueryable<Notification> Receipts = Context.Notifications.Where(n => n.RecipientUserId == Owner.UserId
			&& n.SiteId == Owner.SiteId && n.Culture == Owner.Culture);
		Receipts = Hidden ? Receipts.Where(n => n.DateHidden != null) : Receipts.Where(n => n.DateHidden == null);
		IQueryable<Guid> RestrictedReaders = Permissions.AccountsHolding(Permission.ViewRestrictedTalk);
		return from n in Receipts
			   join t in Context.ArticleTalkSubjects on n.Post.ArticleTalkSubjectId equals t.Id
			   join a in Context.ArticleRevisions on t.CanonicalArticleId equals a.CanonicalArticleId
			   where t.SiteId == Owner.SiteId && a.SiteId == Owner.SiteId && a.Culture == Owner.Culture && a.IsCurrent
				   && (t.DateRestricted == null || RestrictedReaders.Contains(Owner.UserId))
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
	/// <param name="MentionsOnly">Restrict rows to explicit mention deliveries without narrowing the bulk cutoff.</param>
	/// <param name="Before">Exclusive paging cursor, or null for newest.</param>
	/// <param name="Through">Original snapshot when paging, or null to start a new one.</param>
	/// <param name="CancellationToken">Cancels both snapshot and page queries.</param>
	/// <returns>Current public excerpts and their activity type.</returns>
	public async Task<InboxPage> LoadAsync(InboxOwner Owner, bool Unread, bool MentionsOnly, int? Before, int? Through, CancellationToken CancellationToken)
	{
		IQueryable<Source> Query = Sources(Owner);
		int Cutoff = Through ?? await Query.MaxAsync(s => (int?)s.Receipt.Id, CancellationToken) ?? 0;
		Query = Query.Where(s => s.Receipt.Id <= Cutoff);
		if (MentionsOnly)
		{
			Query = Query.Where(s => s.Receipt.Kind == Mention);
		}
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
				s.Receipt.Id, Unread = s.Receipt.DateRead == null, IsMention = s.Receipt.Kind == Mention, s.Receipt.DateCreated,
				Author = u == null ? null : u.UserName, AuthorId = u == null ? (Guid?)null : u.Id,
				Picture = u == null ? null : u.ProfilePicGuid,
				s.Article.Title, s.Topic.Subject,
				// SQLite counts Unicode code points here. Slicing the resulting UTF-16 string can split an emoji.
				Text = s.Receipt.Post.Text.Substring(0, 180), Truncated = s.Receipt.Post.Text.Length > 180,
				Muted = Muted.Any(m => m.SubjectId == s.Topic.Id)
			}).OrderByDescending(r => r.Id).Take(PageSize + 1).ToListAsync(CancellationToken);

		return new([.. Rows.Take(PageSize).Select(r => new TalkAlert(r.Id, r.Unread, r.IsMention, r.DateCreated, r.Author,
			r.AuthorId, r.Picture, r.Title, r.Subject, r.Truncated ? r.Text + "…" : r.Text, r.Muted))],
			Cutoff, Rows.Count > PageSize);
	}

	/// <summary>Builds the Talk route from trusted article and topic identifiers.</summary>
	/// <param name="Slug">Current article slug.</param>
	/// <param name="Type">Article namespace.</param>
	/// <param name="TopicSlug">Topic slug in that article.</param>
	/// <param name="PostId">Opening post or reply to reveal.</param>
	/// <returns>Local URL with the Talk fragment.</returns>
	private static string PostPath(string Slug, ArticleType Type, string TopicSlug, int PostId) =>
		ArticleUrlHelper.BuildRelativePath(Slug, Type, $"talk/{TopicSlug}#post-{PostId}");

	/// <summary>Rechecks visibility and marks only the clicked notification read.</summary>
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

	/// <summary>Lists muted discussions with their current article titles for the settings view, leaving out VIP-only topics the owner cannot see.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="CancellationToken">Cancels the lookup.</param>
	/// <returns>Topic names keyed by ID so identically titled topics remain distinct.</returns>
	public async Task<IReadOnlyDictionary<int, string>> MutedTopicsAsync(InboxOwner Owner, CancellationToken CancellationToken)
	{
		IQueryable<Guid> RestrictedReaders = Permissions.AccountsHolding(Permission.ViewRestrictedTalk);
		return await (from m in Mutes(Owner)
			   join t in Context.ArticleTalkSubjects on m.SubjectId equals t.Id
			   join a in Context.ArticleRevisions on t.CanonicalArticleId equals a.CanonicalArticleId
			   where t.SiteId == Owner.SiteId && a.SiteId == Owner.SiteId && a.Culture == Owner.Culture && a.IsCurrent
				   && (t.DateRestricted == null || RestrictedReaders.Contains(Owner.UserId))
			   orderby t.Subject, t.Id
			   select new { t.Id, t.Subject, a.Title })
			.ToDictionaryAsync(t => t.Id, t => $"{t.Subject} · {t.Title}", CancellationToken);
	}

	/// <summary>Queries one activity override without sharing preferences across editions.</summary>
	/// <param name="Owner">Recipient of future notifications.</param>
	/// <param name="Kind">Server-selected activity key.</param>
	/// <returns>At most one preference.</returns>
	private IQueryable<NotificationPreference> Preference(InboxOwner Owner, string Kind) =>
		Context.NotificationPreferences.Where(p => p.RecipientUserId == Owner.UserId && p.SiteId == Owner.SiteId
			&& p.Culture == Owner.Culture && p.Kind == Kind);

	/// <summary>Each notification type is enabled until the owner opts out.</summary>
	/// <param name="Owner">Recipient of future notifications.</param>
	/// <param name="Kind">Server-selected activity key.</param>
	/// <param name="CancellationToken">Cancels preference lookup.</param>
	/// <returns>Whether future deliveries are enabled for this activity in this edition.</returns>
	public async Task<bool> IsEnabledAsync(InboxOwner Owner, string Kind, CancellationToken CancellationToken) =>
		!await Preference(Owner, Kind).AnyAsync(p => !p.Enabled, CancellationToken);

	/// <summary>Changes future delivery for one activity, retaining individual thread mutes.</summary>
	/// <param name="Owner">Authenticated inbox scope.</param>
	/// <param name="Kind">Server-selected activity key.</param>
	/// <param name="Enabled">Desired delivery state.</param>
	/// <param name="CancellationToken">Cancels lookup and persistence.</param>
	/// <returns>Completion after the preference has been saved.</returns>
	public async Task SetEnabledAsync(InboxOwner Owner, string Kind, bool Enabled, CancellationToken CancellationToken)
	{
		NotificationPreference? Setting = await Preference(Owner, Kind).SingleOrDefaultAsync(CancellationToken);
		if (Setting is null)
		{
			Context.NotificationPreferences.Add(new()
			{
				RecipientUserId = Owner.UserId, SiteId = Owner.SiteId, Culture = Owner.Culture, Kind = Kind, Enabled = Enabled
			});
		}
		else
		{
			Setting.Enabled = Enabled;
		}
		await Context.SaveChangesAsync(CancellationToken);
	}
}
