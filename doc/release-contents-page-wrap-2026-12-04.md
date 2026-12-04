# Long page lists wrap in the contents box — 4 December 2026

Production moved to commit `170b6fbaeeeb` at 03:46 UTC on 4 December (9:46 p.m. CST on 3 December).

**What changed.** In an `{{IssueContents}}` box, the page-figure column sizes to its widest label. A long list of pages, such as "40, 44, 46, 50, 54, 58, 62, 66", used to stay on one line and squeezed the titles beside it into a narrow strip. Page labels are now capped at 12rem and wrap as a balanced block when they are longer. Labels up to a split such as "18, 106–108", and a featured three-digit range such as "106–125", still fit on one line. The change is CSS only (`wwwroot/css/components/issue-contents.css`).

No database migration was needed. The release also carries version 3 of the cover-grid backfill procedure (`prompts/add-cover-grids.md`) and a fix to its heading filter in `scripts/cover_grid_worklist.py`, which are not part of the site.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261204T034530Z-170b6fbaeeeb` (also `latest`) | `sha256:922386f79fc1a5e882753d2fb6603e1979bd647085cdc3b24cfefc93a2efceb9` |
| Previous active image (`0e0ce1c8ef26`, CoverGrid follows renamed issues) | `rollback-before-release-20261204T034530Z-170b6fbaeeeb` (pinned on host and in GHCR) | `sha256:6890980afefcd9265edd2be0030ec733d8375cfcc13402158c0e6f3e2bf65a7d` |

## Verification

**Before deploying**
- The Release build had no warnings, and all 512 tests passed.
- On development, the 12rem cap was checked at 1440 px and at mobile width. Short labels and ranges stayed on one line, a long page list wrapped into a balanced block, and the page had no horizontal overflow.

**After deploying**
- The live container ran the release digest as UID 1654, with zero restarts and no error lines in its log.
- English, Arabic and Japanese Magazedia, the culture selector at magazedia.com, Cinepedia, `/gq-style-usa-summer-2016` and `/dazed` returned HTTP 200.
- The live `issue-contents.css` serves the 12rem cap and `text-wrap: balance`. The GQ Style Summer 2016 contents box renders correctly, with no horizontal overflow. That article's long page list was already shortened to `Pages=40`, so the wrapping itself was checked on development only.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261204T034530Z-170b6fbaeeeb'
```

If the rollback will stay in place, point `latest` back at the previous digest on the host:

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:6890980afefcd9265edd2be0030ec733d8375cfcc13402158c0e6f3e2bf65a7d
```

After a rollback, long page lists go back to a single line that narrows the titles beside them.
