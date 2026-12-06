# Matted cover grids — December 5, 2026

Production moved to `8ac7f5f3feee` at 10:56 p.m. CST on December 5 (04:56 UTC on December 6).

- **Article cover grids look like the home grid** (`8ac7f5f`): each `{{CoverGrid}}` tile is the home page's matted
  cover card, with the cover (or the "Cover unavailable" placeholder) mounted whole on a mat with the same shaped
  shadow and hover lift. The caption is written on the mat's bottom margin on every device, as the home page does on
  touch screens, with the parts of a ` - ` title joined by ` · ` ([reference](../MARKDIG_EXTENSIONS.md#covergrid)).
  There is no sliding label.
  - The shared card styles moved from `pages/home.css` into `components/matted-covers.css`. `home.css` keeps the home
    grid's layout and its sliding label, which still hides the inscription on hover devices.
  - The article grid keeps its 10rem columns and 1rem gap, which the folded first-row bands in `article.css` and
    `MaxPeekColumns` depend on.

There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261206T045545Z-8ac7f5f3feee` and `latest` | `sha256:44261e38ddea83731f48456f85ced7a42a1ea8d74400cb38d8f5bdd75f3563bc` |
| Previous active image (`7eac52c96cae`, download click tracking) | `rollback-before-release-20261206T045545Z-8ac7f5f3feee` (pinned on host and in GHCR) | `sha256:83ef532bdbc381d3fc6e219cb1522f12641e52f2d9d6d875e2c149e8ae9c9bc1` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed, and
  `python scripts/localization.py check` reported nothing missing. Four `CanonicalDomainMiddlewareTests` cases need
  the Git-ignored `appsettings.Development.json`; it was copied in for the test run and removed before publishing.
- On development, The New York Times Magazine article was given an `## Issues` grid of its 52 issues (dev data only).
  All 52 covers loaded on their mats, the captions showed only the dates, and a placeholder tile sat on its mat. The
  home grid's computed styles were unchanged; its label still slid out on hover, and its inscription showed only at
  phone width.
- The deploy confirmed production was still on `83ef532…` before pinning it. The host's `/home/deploy/update.sh`
  matched `deploy/update.sh` (`9e96f7d71f3848bb…`). The host had 3.3 GB free after pulling the image.
- In production, the container ran as UID 1654 with zero restarts and no error lines at startup.
  - These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector,
    English Cinepedia, `/stern`, `file:w-logo` and `the-new-yorker`.
  - `api/downloads` without a token returned 401.
  - `intelligent-life` (41 tiles) and `the-new-yorker` (57 tiles) serve `figure.cover-item` tiles with
    `cover-inscription` captions, and `css/components/matted-covers.css` is served. All 56 of The New Yorker's covers
    loaded and render on their mats.
  - `python scripts/check_wiki_docs.py prod` reported all 23 pages **Current**.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261206T045545Z-8ac7f5f3feee'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:83ef532bdbc381d3fc6e219cb1522f12641e52f2d9d6d875e2c149e8ae9c9bc1
```
