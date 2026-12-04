# CoverGrid follows renamed issues — 4 December 2026

Production moved to commit `0e0ce1c8ef26` at 02:01 UTC on 4 December (8:01 p.m. CST on 3 December).

**What changed.** A CoverGrid slug that no current article holds now resolves to the article that had that slug before a rename, the same way the article page redirects visitors. The tile keeps its caption and cover and links to the article's new address. The stored grid text is not rewritten. Before this release, a renamed issue's tile lost its cover and caption. That mattered because 290 issues still had titles in the older `Name (date)` form, and normalizing those titles changes their slugs.

No database migration was needed. The release also carries the cover-grid backfill procedure (`prompts/add-cover-grids.md`, version 2) and `scripts/cover_grid_worklist.py`, which are not part of the site.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261204T020049Z-0e0ce1c8ef26` (also `latest`) | `sha256:6890980afefcd9265edd2be0030ec733d8375cfcc13402158c0e6f3e2bf65a7d` |
| Previous active image (`8df661012cd1`, CoverGrid folding) | `rollback-before-release-20261204T020049Z-0e0ce1c8ef26` (pinned on host and in GHCR) | `sha256:7db41343d7ff8ee426123c95cee5eb05818542e3a35cb43889602a85abfd7738` |

## Verification

**Before deploying**
- The Release build had no warnings, and all 512 tests passed.
- On development, `intelligent-life-autumn-2007` was renamed to `intelligent-life-autumn-2007-renamed-test`, while the test grid still listed the old slug. The tile kept its cover and the caption "Autumn 2007", and it linked to the new address.
- The issue was then renamed back, and the tile again linked to `/intelligent-life-autumn-2007` with its cover. The browser console showed no errors.

**After deploying**
- The live container ran the release digest as UID 1654, with zero restarts and no error lines in its log.
- English, Arabic and Japanese Magazedia, the culture selector at magazedia.com, Cinepedia and `/1843` returned HTTP 200.
- The 1843 grid still renders its covers, with shortened captions such as "Autumn 2007".
- No production grid yet lists a renamed slug, so the rename lookup was checked on development only.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261204T020049Z-0e0ce1c8ef26'
```

If the rollback will stay in place, point `latest` back at the previous digest on the host:

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7db41343d7ff8ee426123c95cee5eb05818542e3a35cb43889602a85abfd7738
```

After a rollback, a grid tile for a renamed issue becomes an unlinked placeholder captioned "Missing Article", as it did before this release.
