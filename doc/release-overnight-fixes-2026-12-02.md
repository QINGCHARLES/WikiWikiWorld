# Overnight fixes — releases 2026-12-02

The owner went to bed and asked for seven tasks to be done and deployed. Two releases went out; a third finding
(below) needed a data repair, which ran after the owner approved it.

## Release 1: `release-20261202T113349Z-fcdfd4dd7e7a` (commit `fcdfd4d`, started 11:34:31 UTC)

1. **Home "Show more" repeated cards** when an article was created or edited after the page loaded: batches were
   fetched by offset. They now continue from the last card shown (revision timestamp and ID, `?before=&beforeid=`,
   as the Firehose pages); old `?offset=` links still load.
2. **Tables on phones**: every article table renders inside a labelled, keyboard-focusable region that scrolls
   sideways (`TableScrollExtension`), cells at least 6.5em wide; the table element is unchanged.
3. **Header-only home cards** (an issue or article with a header image but no cover) always show their title at full
   strength; cover cards keep the hover reveal.
4. **Delete without JavaScript**: the delete page has a required "Yes, delete “…”" checkbox and the server refuses a
   post without it; the dialog posts the confirmation itself.
5. **Footer on phones**: one column on phones, two on tablets, three on desktop (the auto-fit grid broke links
   mid-word).
6. **Footer social links**: every icon has an accessible name and a 44px target. GitHub pointed at `#` and now opens
   the public repository. TikTok (`@magazedia`: "Couldn't find this account") and Flickr (410 Gone) were removed.
   YouTube and Pinterest are Magazedia's. X, Instagram, Facebook and Tumblr could not be confirmed without signing in;
   they were left as they were.
7. **Categories plan**: [categories-plan.md](categories-plan.md). Not built.

## Release 2: `release-20261202T113925Z-1595b50d7271` (commit `1595b50`, started 11:40:11 UTC)

While verifying release 1, the home page's first batch showed 22 cards instead of 100. Cause: since about 09:58 UTC
the running bot (MaggieTheBot) has uploaded covers to `api/article/file:cover-of-…` (and titled them "Front cover
of …"), not the `api/article/cover-of-…` the issue prompt gives. The API stored the slug with the prefix
(`file:cover-of-new-york-31-may-2010`), and every lookup — the `/file:` page, `CoverCarousel`, the home grid — expects
the bare slug, so those covers were unreachable. Both create endpoints now strip a leading `file:` from a File
article's slug, as the lookups do. The bot's uploads after 11:40 are reachable (checked four).

**Repaired 14:34:51 UTC, with the owner's approval.** 87 files uploaded 09:58–11:39 UTC had been stored with the
prefix (list: `.local/broken-file-slugs-20261202.json`, Git-ignored). Each was one current English revision, and no
bare slug was taken. The repair ran through `deploy/db-update.sh production` from
`/home/deploy/db-maintenance/file-slug-repair-20261202/`:

- **Backup:** `/opt/wiki/data/.db-backups/app.db-20261202T143451Z-4l8eolar.db`.
- **Checks:** the precheck, integrity check, foreign key check and verification query all passed.
- **Verification query:** confirms no prefixed slug remains and that each of the 87 revision IDs, taken before the
  repair, has its bare slug.
- **Rehearsal:** first run on a backup copy of production. A second run there was refused by the precheck. The copies
  were then removed.
- **Live results:** all 87 `/cover-of-…` file pages return 200, and the home page's first batch has 100 cards again.
  The issue "Volkskrant Magazine - № 1205" shows its cover, and the logs show no errors.

The precheck and update that ran (`verify.sql`, with its 87-row ID list, is on the host beside them):

```sql
-- precheck.sql: exactly the 87 prefixed File revisions, none of whose bare slug is used by another revision.
SELECT (SELECT COUNT(*) FROM ArticleRevisions WHERE UrlSlug LIKE 'file:%') = 87
   AND (SELECT COUNT(*) FROM ArticleRevisions WHERE UrlSlug LIKE 'file:%' AND Type = 2) = 87
   AND NOT EXISTS (
       SELECT 1 FROM ArticleRevisions a
       JOIN ArticleRevisions b ON b.SiteId = a.SiteId AND b.Culture = a.Culture AND b.UrlSlug = substr(a.UrlSlug, 6)
       WHERE a.UrlSlug LIKE 'file:%' AND a.Type = 2);

-- update.sql
BEGIN IMMEDIATE;
UPDATE ArticleRevisions SET UrlSlug = substr(UrlSlug, 6)
WHERE UrlSlug LIKE 'file:%' AND Type = 2;
COMMIT;
```

The bot's instructions should also be checked: it is not following the issue prompt's upload command or file title.

## Verification (production)

- Both builds: all 504 .NET tests and `localization.py check` passed in clean worktrees; the copied development
  settings were removed before publishing.
- Before release 1, on development: the cursor page started right after the pivot card with no overlap; the Byte
  table scrolls (486px table in a 338px region, no page overflow); header-backed cards (including the issue
  "Cinefex № 1") show their titles without hover while cover cards stay hidden; an unticked delete post was refused
  with the message and a ticked one deleted, and the dialog still deleted in one step; the footer at 375, 700 and
  1280px.
- After release 1: no `fail:`/`crit:`/unhandled lines, `restarts=0`; Magazedia en/ja/ar, Cinepedia, Fanfare, CRTR,
  `/byte`, `/playboy` (three wrapped tables) and `/?offset=100` answered 200; the home page's "Show more" uses the
  cursor; loading two batches gave 0 repeated cards; all seven social labels present, TikTok gone.
- After release 2: same health checks; a prefixed upload on development stored the bare slug and its page loaded.
- GHCR `latest` points at release 2.

## Rollback

| Image | Tag | Digest |
| --- | --- | --- |
| Release 2 (current, `latest`) | `release-20261202T113925Z-1595b50d7271` | `sha256:03b9a406da9a0b63ee1095b0ed31d3b3ca5afa59dd5ab6e1c7c90d51e606eda8` |
| Release 1 | `rollback-before-release-20261202T113925Z-1595b50d7271` | `sha256:7085566f379ee8aee2ec669bd2b9c1251b27c51cdeba6ef8da1b2f106ad19249` |
| Before tonight (article design tidy) | `rollback-before-release-20261202T113349Z-fcdfd4dd7e7a` | `sha256:c189af2c1e91d86c446a29ecbe8f450a1914ce25e9cfab1948785168dcf50205` |

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:<rollback tag>'
```

Then point `latest` back at that digest with `docker buildx imagetools create` on the host. Rolling back release 2
lets the bot's prefixed uploads break again.
