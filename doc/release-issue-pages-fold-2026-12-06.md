# Issue pages: header width and a row-and-a-half fold — December 6, 2026

Production moved to `f921e45c97d1` at 2:50 a.m. CST on December 6 (08:50 UTC).

- **`{{IssuePages}}`** (`f921e45`) changes how the pages are laid out and folded
  ([reference](../MARKDIG_EXTENSIONS.md#issuepages-and-issuethumbnailsdata)).
  - The block is as wide as the header's contents, not the text column. It repeats `nav.header`'s width, gutter
    and feather, centres on the column and clears floats. On a phone it is the column's width.
  - Every mat is written once, in one wrapping row. The first row is no longer written twice.
  - An issue on more than ten mats (was six) folds. One row and half of the next show, with the half row fading out
    and the "Show all N pages" button over the fade. Opening it shows every mat and hides the button; there is no
    "Show less". The fold is an empty `<details>` and needs no JavaScript. Print shows every mat.
  - `wiki:issue-pages` describes the new fold.

There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261206T084922Z-f921e45c97d1` and `latest` | `sha256:7afd3c7ffd29a25f79c2e62a4a140af9af57a8b0f1cc349d83b22d28948488d1` |
| Previous active image (`54cfff7765ad`, issue pages) | `rollback-before-release-20261206T084922Z-f921e45c97d1` (pinned on host and in GHCR) | `sha256:a1a5b5e21fb202f875ad03888b61acb3af06e9ea58f909730a09a42dd04b04d5` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed, and
  `python scripts/localization.py check` reported nothing missing. Four `CanonicalDomainMiddlewareTests` cases need
  the Git-ignored `appsettings.Development.json`; it was copied in for the test run and removed before publishing.
- On development, with GQ March 1998 (181 mats) and Dragon 147, the block's edges matched the header's contents at
  2400 px wide and on a 375 px phone. Between those, at 1100 and 1600 px, the block was about 8 px wider on each
  side, because the scrollbar's width is counted in `100vw`. There was no horizontal overflow. Folded, the mats
  showed a row and a half with the button over the fade. Pressing it showed all 181 mats and hid the button.
- The deploy confirmed production was still on `a1a5b5e…` before pinning it. The host's `/home/deploy/update.sh`
  matched `deploy/update.sh` (`f741e4619f005e27…`). The host had 25 GB free; the deploy removed one superseded image.
- In production, the container ran as UID 1654 with zero restarts and no error lines at startup.
  - These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, English Cinepedia,
    `/stern` and `wiki:issue-pages`.
  - `gq-style-usa-summer-2017` shows 85 mats (168 pages) once each, with "Show all 168 pages" and no
    `<!-- IssuePages: … -->` comment. The served `issue-pages.css` is the new one.
  - `wiki:issue-pages` was published; `python scripts/check_wiki_docs.py prod` then reported all 24 pages
    **Current**.
- Still untested: iPhone and iPad rendering of a long issue.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261206T084922Z-f921e45c97d1'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a1a5b5e21fb202f875ad03888b61acb3af06e9ea58f909730a09a42dd04b04d5
```

A rollback leaves `wiki:issue-pages` describing the new fold; republish the seed as of `54cfff7` if that matters.
