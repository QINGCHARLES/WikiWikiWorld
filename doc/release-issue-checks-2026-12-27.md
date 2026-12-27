# Duplicate issue warnings and cover grid refresh, 27 December 2026

The combined release started at 09:05:20 UTC on 27 December 2026. Commit `41156368fe7e` includes `c280846dc17c` and the previous production revision `143091801526`. The warning-only build was pushed to the registry. Only the combined build replaced the running container. No schema change was required.

| Image | Tag | Digest |
|---|---|---|
| Combined release | `release-20261227T090104Z-41156368fe7e` | `sha256:0a27d5448ac24f13b12ea34124f9ef12218643171ccb2f3e0502b72f8e623b50` |
| Previous production | `rollback-before-release-20261227T090104Z-41156368fe7e` | `sha256:bdd3720d4d0e0456d1984e3c431df4b34ba149a7cbb5022048a0a88206d4a8ff` |

## Scope

- The editor and article API report up to five other current issues in the same site and language that reference a common carousel file or have the same linked publication and exact cover date. The date check requires an English month or season and a four-digit year. It ignores a year alone. A second upload of the same artwork under another filename can still require manual review.
- An issue and a collector’s edition can share a date. The messages identify candidates for review and leave the save intact.
- Changing the primary cover invalidates the edition’s rendered articles and home grids after commit. Grid entries with explicit image overrides retain those overrides. Prose-only edits keep the existing cache behavior.

## Verification

- A clean Release build had zero warnings and errors. All 704 tests passed. The SQLite regression test reproduced a stale placeholder before the cache fix, then verified cover addition, prose-only reuse, removal and language isolation.
- The container ran as UID 1654 with zero restarts. English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous access to the downloads API returned 401. The startup log check found no failures or unhandled exceptions.
- Both June 2016 Playboy articles (regular and collector’s editions) were cross-linked. The production API identified the other issue in each save response. Both pages retained their downloads, citations and galleries. All 13 cache and grid tests passed locally with the web assembly extracted from the running container. All 41 restored Handloader grid images returned 200 with the expected file IDs after deployment.

## Rollback

The image rollback preserves editorial revisions. Run both commands to restore the previous container and registry default.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261227T090104Z-41156368fe7e'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:bdd3720d4d0e0456d1984e3c431df4b34ba149a7cbb5022048a0a88206d4a8ff'
```
