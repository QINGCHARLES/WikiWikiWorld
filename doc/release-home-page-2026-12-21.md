# New Magazedia home page

Production started `5d3ef2b7eab46ff45dbd0b5fb29f6b168d805214` at 04:24:35 UTC on December 22, 2026 (December 21 CST). It is the only code change since the Instagram release `85ce480`. The home page gained a fixed top ten, "This week in", a Talk carousel and a shelf with a missing issue; the grid is ordered by newest added and shows two columns on phones. No schema change.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Home page | `release-20261222T041732Z-5d3ef2b7eab4` and `latest` | `sha256:1dd3ff97f3875660389d25fb956f8f1cc7a67353f03b4588717c7045c4582e11` |
| Previous Instagram image | `rollback-before-release-20261222T041732Z-5d3ef2b7eab4` on the host and GHCR | `sha256:45da0efd779bac501f4ba8252d92ff59c4804351ca9072be3dd6bf1838f89543` |

## Data

Before the release, `deploy/db-update.sh` added five Talk topics by Magzilla (IDs 10 to 14, one post each) at 03:45 UTC; its verification passed. The SQL is on the host in `/home/deploy/db-maintenance/talk-starters-20261222`. The pre-change backup was deleted during the release to free disk space.

## Verification

- The clean-worktree Release solution build completed with zero warnings and errors. All 692 tests passed.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English, Japanese and Arabic Magazedia, the culture selector, English Cinepedia and a category filter; `api/downloads` returned 401.
- On live, both charts list ten issues, all five conversations appear, the shelf loads, phones show 24 covers in two columns without sideways scrolling, and the console is clean.

## Known issue

`SpreadPublications` spreads runs only within a batch of 100. During a large import the whole batch can be one magazine, as it was with WWD Japan at release time.

## Disk space

The first image push failed because the root disk was full: `sitefiles` moved to a volume that day and its 20 GB copy, `/opt/wiki/data/sitefiles.old`, was still there. The build cache was pruned after the release, so the next build starts cold.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T041732Z-5d3ef2b7eab4'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:45da0efd779bac501f4ba8252d92ff59c4804351ca9072be3dd6bf1838f89543'
```
