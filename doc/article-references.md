# Stored article references

`ArticleReferences` records what each current page points at, so **What links here** (`/links`) and **What uses this file** (`/uses`) look it up instead of searching every article's text. That search let a crawler stop the site on December 22, 2026 ([record](release-text-search-limit-2026-12-22.md)).

Built and tested locally on 2026-12-22. **Not applied to any shared database and not deployed yet.**

## What is stored

One row per page, target and kind: `(ArticleRevisionId, TargetSlug, Kind)`, with an index on `(TargetSlug, Kind, ArticleRevisionId)`.

- Only current, undeleted revisions have rows. A revision gains them when it becomes current and loses them when it is replaced, reverted or deleted.
- `TargetSlug` is lowercase, without `file:`. The target need not exist. Queries join the article to apply site and language.
- `ArticleReferenceKind` numbers are stored. Never renumber them; only add.
- Kinds 1 to 9 come from the parsed article and feed `/uses`, so code examples do not count. Kinds 10 and 11 are `](slug)` links read from the raw text and feed `/links`, because links inside infobox fields and other directives are not parsed as links. `/links` on a file also counts display-title logos (kind 7).

`ArticleReferenceExtractor` is the only place that reads references. A directive that names files in a new way must be added there, followed by a backfill.

## Keeping it right

`ArticleReferenceSaveInterceptor` writes the rows in the same save as the article. Direct SQL and the maintenance scripts that write `ArticleRevisions` themselves (`scripts/apply_category_slug_plan.py`, `publish_issue_credits_docs.py`, `publish_wiki_docs.py`, `seed_wiki_docs.py`, and the local `.local/migrate-infobox-covers.py`) bypass it. Run the backfill after them:

```powershell
dotnet src/WikiWikiWorld.Web/bin/Release/net11.0/WikiWikiWorld.Web.dll backfill-references data/app.db
```

That only reports. Add `--apply` to save. It repairs missing and stale rows, works in batches of 100 pages, and is safe to repeat; a second run should report no changes.

## Release order

The new code cannot save articles without the table, so the table goes first. **Keep this branch off `main` until the table is in production**: otherwise the next unrelated deploy would make every article save fail. When merging, also apply the table and backfill to the development `data/app.db`, which every local session shares.

Before starting, bring the branch up to date with `origin/main` and check which revision is live.

1. Apply `AddArticleReferences.sql` with `CheckArticleReferencesBefore.sql` and `VerifyArticleReferences.sql` through [`deploy/db-update.sh`](database-maintenance.md), which takes a backup. The running site ignores the new table.
2. Build the image, then fill the table from it while the old version still serves:

   ```sh
   docker run --rm --pull=never --network=none --cpus=1 --user 1654:1654 -v /opt/wiki/data:/app/data IMAGE backfill-references /app/data/app.db --apply
   ```

3. Compare the stored links with the old text rule on production, read-only and on one CPU: for every current page, the pages whose text contains `](slug)` or `](/slug)` must all be stored. Any missing link stops the release.
4. Switch the site to the new image.
5. Run the backfill again for pages edited in between, then without `--apply` to confirm there are no changes.

To roll back, start the previous image and leave the table in place. Pages saved by the old version are not recorded, so repeat step 5 after moving forward again.

## Verification on 2026-12-22

On a copy of the development database (38,353 current pages):

- The fill took 12 seconds, added 52,692 rows and about 4 MB. A repeat run found nothing to change. Production has about 66,000 current pages on a slower machine.
- Links for all 55,711 possible targets matched the old text search exactly. The rendered lists on 148 pages, covering every kind of use that occurs, were identical between the old and new builds. Development has no cover grid that names a file and no redirect to one, so those two were checked with made-up pages.
- Creating, editing, a title-only change, renaming, reverting, purging and deleting through the running site each updated both pages. A dry run afterwards found nothing out of step.
- In the simulated crawl of nine requests a second on two processors, all 181 requests were answered and articles took a median of 0.03 seconds, against 6.7 seconds with the old search. The one-at-a-time limit and its "Too many attempts" page were therefore removed. `robots.txt` still asks crawlers to skip both pages.
- All 693 existing tests passed. The display-title test fixture now saves through the interceptor.
