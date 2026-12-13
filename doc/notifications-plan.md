# Notifications for Magazedia

12 December 2026 · Phase 1 is live. See [production verification and rollback](release-notifications-2026-12-12.md). [Phase 2](#2-add-public-mentions) is implemented in development.

Give contributors a private inbox at `/@{Username}/notifications`. Start with replies to real discussions. A reader should be able to see who replied, read enough to recognize the conversation, jump to the exact post, and quiet a busy thread in a few seconds.

## Phase 1 implementation

Open **Avatar → Notifications** or the owner-only profile tab. A general Talk reply alerts the topic starter. A nested reply alerts only the parent author. New topics, self-replies and historical posts generate no alerts. The post and receipt commit together. The avatar totals unread replies and pending trusted-domain reviews for authorized reviewers. Each menu entry shows its own count.

The inbox supports All, Unread, paging, mark read or unread, hide with undo, mute, unmute and an edition-specific reply preference. Opening the row acknowledges the alert and navigates to the current post anchor. The count refreshes on navigation and after inbox actions. No background polling runs.

Run `dotnet test tests/WikiWikiWorld.Web.Tests -c Release --filter FullyQualifiedName~NotificationTests` for SQLite delivery and state checks. For an existing database, use the [maintenance runner](database-maintenance.md) with [precheck](../src/WikiWikiWorld.Data/SqliteScripts/CheckNotificationsBefore.sql), [update](../src/WikiWikiWorld.Data/SqliteScripts/AddNotifications.sql) and [verification](../src/WikiWikiWorld.Data/SqliteScripts/VerifyNotifications.sql) before deploying the app. Existing articles, discussions and accounts are preserved. Older builds tolerate the additive schema on rollback but create no alerts for replies posted during that interval.

## Original audit before implementation

An anonymous GET to [the supplied URL](https://en.magazedia.com/@QINGCHARLES/notifications) returned **404**. The checkout, local Git history and read-only inspection of development `data/app.db` show no personal notification backend. Production database contents were not inspected.

| Existing work | What it provides |
| --- | --- |
| [Account menu](../src/WikiWikiWorld.Web/Pages/Shared/_Layout.cshtml) and [routes](../src/WikiWikiWorld.Web/Program.cs) | A localized Notifications link and SVG bell. No matching page or route. The number on the account menu counts pending trusted domains for reviewers. |
| [Schema](../src/WikiWikiWorld.Data/SqliteScripts/Create.sql), [EF context](../src/WikiWikiWorld.Data/WikiWikiWorldDbContext.cs) and [durability notes](write-durability.md) | No inbox, receipts, preferences or watches. Notifications appear as an example of a possible future write workload. No producer, delivery service or personal feed endpoint was found. |
| [Watch proposal, phase 5](reports-watchlist-takedown-plan.md#phase-5-watch-article-watchlist-and-notifications) | Proposed `ArticleWatches` and a feed calculated from revisions. [Watch article](../src/WikiWikiWorld.Web/Pages/Article/View.cshtml) is a placeholder. So are the [profile tab](../src/WikiWikiWorld.Web/Pages/Profile/_ProfileHeader.cshtml) and [alerts card](../src/WikiWikiWorld.Web/Pages/Profile/View.cshtml). |
| [Talk replies](../src/WikiWikiWorld.Web/Pages/Article/TalkSubject.cshtml.cs) and [topic creation](../src/WikiWikiWorld.Web/Pages/Article/TalkSubjects.cshtml.cs) | Posts already identify the author, optional parent and topic. Threads have stable post anchors. Topic creation also writes the opening post. |
| [Private messaging](private-messaging.md) and [Messages page](../src/WikiWikiWorld.Web/Pages/Profile/Messages.cshtml.cs) | Working participant-only conversations, owner checks and pagination. No per-recipient read markers. |
| [Firehose](../src/WikiWikiWorld.Web/Pages/Article/Firehose.cshtml.cs) | Counts public revisions since a supplied ID. Useful for checking for new activity, but it has no recipient or saved unread state. |

## What the reader sees

Borrow Reddit's [per-type notification controls](https://support.reddithelp.com/hc/en-us/articles/360043034552-How-do-I-opt-in-or-out-of-notifications) and the distinction between [inbox activity and chat](https://support.reddithelp.com/hc/en-us/articles/360043035732-How-do-I-manage-my-chat-notifications). Keep the wiki's existing Messages destination. Make the defaults useful even for someone who visits once a week.

### One circle on the avatar

- On desktop and mobile, open **Avatar → Notifications** to reach the full inbox. Keep the existing account menu and use the circle on the avatar as the only header indicator. Omit the bell and the separate preview.
- The circle shows the number of unread inbox items for this site and language. Each grouped watch counts once. Hide the circle at zero and show **99+** above 99. Opening the menu or inbox leaves the count unchanged.
- **Reviewers.** Preserve the [existing review alert](roles-and-trusted-domains.md) by adding pending trusted-domain reviews to the avatar total only for authorized reviewers. Show separate counts beside **Notifications** and **Admin** (or **Trusted domains**) in the menu. Give the account button an accessible label with both exact counts when applicable.
- For example, three unread replies and two pending reviews put **5** on the avatar. The menu shows **Notifications 3** and **Admin 2**. After **Mark all read**, the avatar still shows **2** until the reviews are resolved. Review tasks stay out of the personal inbox.

### Inbox

- Give the inbox a standalone heading with a link back to the profile. Show **All**, **Unread** and **Mentions** views, newest first, with 50 rows per page. Put **Settings** and **Mark all read** above the list. Show distinct empty states for no activity, no mentions and all caught up.
- Align the Talk avatar with the sender line, followed by a short escaped reply preview and a quieter line with the time, publication and topic. Unread replies use a subtle background, stronger type and a screen-reader label. The main action opens the reply in context, expanding any collapsed ancestors. Hovering or focusing a row reveals a trash can for **Hide**, an envelope for **Mark read** or **Mark unread**, and a muted speaker labeled **Mute thread**. Touch devices and narrow screens show the same controls below each reply. **Undo** restores the notification.
- Opening an item marks only that item read. Use an antiforgery-protected POST followed by a redirect for this action. GET requests never change state.
- Mark all read covers the whole current site and language inbox through the snapshot displayed, including earlier pages. Say so even in a filtered view. Later arrivals stay unread. A mute or category opt-out stops future alerts and preserves existing history. Expose an unmute list in settings.

### Where a click takes you

Give each alert a specific destination. The notification ID identifies the reader's inbox entry. The source ID identifies what happened. For example, if Mira replies to post 17 with post 42, the alert points to **42**. Its parent explains who should receive it.

| Activity | Destination |
| --- | --- |
| Reply or mention | Follow the post ID to its topic and current article. Use the [Talk permalink](../src/WikiWikiWorld.Web/Pages/Article/_TalkSubjectPost.cshtml), for example `/the-face/talk/june-cover#post-42`. Reveal collapsed replies, scroll to the post and highlight it so the reader can see it in context. |
| One watched edit | Use the exact revision ID to generate the same link as [Revision History](../src/WikiWikiWorld.Web/Pages/Article/History.cshtml), with that revision's own slug and full timestamp. |
| Several watched edits | Open the current article's history at the newest edit included in the group. Add a `#revision-{id}` anchor to each history row when watches ship. A newer edit arriving after the inbox loaded stays unread. |
| Private conversation | Check membership, then open the first unacknowledged message in the displayed group. Determine its page in [message order](../src/WikiWikiWorld.Web/Services/PrivateMessagingService.cs) and use `/message/{guid}?pagenumber={page}#message-{id}`. |

On **Open**, the server looks up the viewer's entry in the current site and language, checks access to the source again, builds the local destination and marks the entry read before redirecting. For a computed watch group, verify the watch and displayed revision belong together before advancing its read position. Never accept a destination URL from the form.

If a post disappears or access changes while the inbox is open, return to the refreshed inbox with “This item is no longer available.” Exclude the missing item from the unread count. Never silently substitute a different post or revision.

## Delivery order

### 1. Ship a working inbox with Talk replies

1. Register `/Profile/Notifications` alongside Messages in `Program.cs`. Match the profile owner check, authenticated account, no-store and noindex behavior on every read and write. Resolve the recipient, site and culture on the server. Restrict every update by that scope and notification ID. A moderator gets no special access.
2. For a nested reply, notify the parent post's author. For a general reply, notify the topic starter. Never alert the sender, every prior participant or every editor of the article. An opening post is not a reply. Resolve the parent author as part of the existing same-topic, non-deleted parent check. Take the culture from the resolved article because `ArticleTalkSubjects` carries only the site and canonical article ID.
3. Add a scoped notification service for recipient selection, inbox queries and state changes. Stage the notification with its new post through an EF relationship in the same save. Keep the post's normal durability. Failed saves create neither record. Do not synthesize alerts from old posts at launch.
4. Ship the inbox, avatar and menu counts, read actions, hide, thread mute and reply preference together. Calculate unread activity once per signed-in page and reuse it for the menu and avatar. Refresh both after inbox changes. Reuse Razor partials and the site's Datastar setup for in-place updates. Measure the signed-in header cost. No new package, queue or persistent connection is needed.

### 2. Add public mentions

In a Talk topic body or reply, type `@` and a username prefix. The signed-in editor suggests up to six other contributors. Select one with a click or the up/down arrows and Enter or Tab. Escape dismisses suggestions. Typing the full name works without JavaScript.

[TalkMentions](../src/WikiWikiWorld.Web/Services/TalkMentions.cs) uses the restricted Talk Markdown tree for preview, display and delivery. Known names link to the current profile. Matching ignores case and supports ASCII letters, digits, underscores, hyphens, plus signs and internal periods. Trailing periods are punctuation. Quotes, code, links, images, escaped at signs and email addresses don't trigger mentions. Topic titles, articles and private messages are outside this feature.

Only publishing a new post creates alerts. The first ten distinct, known accounts other than the author are candidates in reading order. Thread mutes suppress both kinds. Reply and mention preferences default to enabled independently in each edition. If both apply, the recipient gets one reply. If replies are disabled, an eligible explicit mention can still reach them. The post and receipts commit together using the Phase 1 schema. No migration or historical backfill is needed.

The **Mentions** filter (`?mentions=true`) lists mention deliveries. Opening one marks it read and follows the same post anchor used for replies. **Mark all read** includes replies and mentions across the edition through the displayed snapshot, even in a filtered view. See [NotificationTests](../tests/WikiWikiWorld.Web.Tests/NotificationTests.cs) for SQLite coverage.

### 3. Add Watching without flooding the inbox

Keep phase 5's private watchlist, watch/unwatch control, canonical identity, auto-watch for newly created pages only, and bot filter. Replace the profile placeholders when this works. Bookmarks remain independent. Cover both web and API creation paths.

- Use one `ArticleWatches` row per user, site, culture and canonical article ID. Record the starting revision ID and last acknowledged revision ID. IDs distinguish simultaneous edits. Start at the current revision. Never alert for the reader's own changes. Hide bot edits by default with a visible opt-in.
- Calculate one row per changed watch from eligible revisions, e.g. **4 new edits to The Face**. Use the destinations above. Keep the watchlist as the history and management view. Reading the group advances only through the revision shown. A later edit remains unread. **Stop watching** ends alerts for that page.
- Once watches ship, label the row actions **Mark seen** and **Stop watching**. Seen groups leave the inbox. Use the same eligible changes for Watchlist, inbox and badge. Merge groups with direct activity before paging, using a stable time, source and ID order. Carry a revision cutoff alongside the direct inbox cutoff for bulk reads. Test SQLite query plans before adding indexes. This costs more on reads but avoids writing a notification for every watcher on every bot edit.

### 4. Extend only where useful

Offer private-message alerts as an opt-in with one generic row per conversation. Preserve the existing Messages folders and membership checks. Never copy a subject, body or participant list into notification text. Opening the conversation can acknowledge the corresponding alert without creating a sender-visible read receipt. Integrate with [the messaging transaction and retry cleanup](../src/WikiWikiWorld.Web/Services/PrivateMessagingService.cs). Later candidates include upload decisions and trusted-domain decisions for the submitter. Keep email, push and recommendation traffic out of the initial delivery.

## Storage and query contract for the first release

| Table | Minimum data and constraints |
| --- | --- |
| `Notifications` | Increasing integer ID, recipient user ID, site ID, culture, kind, Talk post FK, UTC creation time, nullable read and hidden times. Unique per recipient and source post across reply and mention kinds. Resolve author, topic, title and excerpt from the source. |
| `NotificationPreferences` | One enabled/disabled override per recipient, site, culture and kind. Missing rows use the documented default. Replies and mentions start enabled. |
| `MutedTalkSubjects` | Unique recipient, site, culture and subject FK. Suppress future deliveries for that thread until unmuted. |

Page by descending notification ID with a lowercase `before` cursor. Index recipient, site, culture and descending ID for visible rows. Check a partial unread index against actual query plans. Use the same visibility rules for the list, count and open action. Suppress deleted or inaccessible posts, subjects and articles. Resolve current URLs using `ArticleUrlHelper` and `#post-{id}`. Batch-load display data for the page. Keep rendered HTML and arbitrary redirect URLs out of storage.

Use the highest in-scope ID captured for the displayed snapshot for **Mark all read**. Apply explicit desired states so repeats are harmless. Keep hidden items out of both list and count. Introduce additional typed source keys with constraints when their features land. No automatic history purge is proposed.

## Verification and rollout

- On disposable SQLite data, exercise a general reply, nested reply, self-reply, duplicate mention, muted thread, failed write, deleted target, rename and a new arrival during mark-all. Verify the Notifications menu count matches visible unread items across pages and devices. Reject another account's ID, another site or culture, anonymous writes and missing antiforgery tokens.
- Check the avatar at zero, one and over 99. Verify the reviewer example above, including that losing review permission removes the review count from the circle, menu and accessible label. Opening the menu or inbox must leave unread items intact.
- Verify a deep link lands on a nested post. Check narrow and wide Chromium layouts, keyboard use, JavaScript on/off, English, Japanese and Arabic RTL, localized counts and failed requests. Run `dotnet test tests/WikiWikiWorld.Web.Tests -c Release` and `python scripts/localization.py check`. Compare signed-in header timings with an empty and a busy inbox.
- Update EF mappings and `Create.sql` together. Prepare `CheckNotificationsBefore.sql`, `AddNotifications.sql` and `VerifyNotifications.sql` under `src/WikiWikiWorld.Data/SqliteScripts`. Follow [database maintenance](database-maintenance.md) on a disposable copy, checking fresh-schema parity, existing data, integrity and foreign keys. Apply the additive schema before the app with production approval. An app rollback leaves the tables intact. Alerts are not generated while older writers run.
