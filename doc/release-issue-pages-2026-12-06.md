# Issue pages on mats — December 6, 2026

Production moved to `54cfff7765ad` at 2:21 a.m. CST on December 6 (08:21 UTC).

- **`{{IssuePages file:slug}}`** (`54cfff7`) shows every page of an issue from one AVIF page sheet: the front cover
  on a mat of its own, the inside pages as open spreads (2-3, 4-5 and so on) with a CSS-gradient fold over the spine,
  and the back cover on a mat of its own ([reference](../MARKDIG_EXTENSIONS.md#issuepages-and-issuethumbnailsdata)).
  - The sheet's File article carries the `{{IssueThumbnailsData Hash=… |#| HeightPixels=… |#| RowWidths=… |#|
    Positions=…}}` line that the PdfToSprite tool writes beside the AVIF. A sheet whose size differs from its line is
    not shown, and the reason is written into the page as an HTML comment.
  - Optional caption lines in the issue article (`2-3 |#| Caption=…`) replace a mat's page label, on one line with
    an ellipsis, so each culture captions its own article.
  - More than six mats fold to one clipped row behind "Show all N pages".
  - Save warnings: an unreadable `{{IssueThumbnailsData}}` line, `{{IssuePages}}` with no file, caption lines that
    cannot be used, and captions longer than their mat has room for.
  - New stylesheet `components/issue-pages.css`; the matted covers' variables now also apply to `.issue-pages`.
  - New help page `wiki:issue-pages`, linked from `wiki:formatting`.

There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261206T082047Z-54cfff7765ad` and `latest` | `sha256:a1a5b5e21fb202f875ad03888b61acb3af06e9ea58f909730a09a42dd04b04d5` |
| Previous active image (`8ac7f5f3feee`, matted cover grids) | `rollback-before-release-20261206T082047Z-54cfff7765ad` (pinned on host and in GHCR) | `sha256:44261e38ddea83731f48456f85ced7a42a1ea8d74400cb38d8f5bdd75f3563bc` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed, and
  `python scripts/localization.py check` reported nothing missing. Four `CanonicalDomainMiddlewareTests` cases need
  the Git-ignored `appsettings.Development.json`; it was copied in for the test run and removed before publishing.
- On development (dev data only), GQ March 1998 (360 pages, a four-row sheet) and Dragon 147 (118 pages, two rows)
  were uploaded as File articles and shown from a test article.
  - Every mat showed the right pages, from "Front cover" through "Pages 358-359" to "Back cover", including the
    spread whose pages sit at the end of one sheet row and the start of the next.
  - A File article given the other issue's line was refused with its size in the HTML comment, a missing File
    article was noted the same way, and a broken line gave a save warning naming the page.
  - Captions replaced their mats' labels; a too-long caption ended in an ellipsis with every mat still the same
    height, and each kind of bad caption line gave its save warning or HTML-comment note.
- The deploy confirmed production was still on `44261e3…` before pinning it. The host's `/home/deploy/update.sh`
  matched `deploy/update.sh` (`f741e4619f005e27…`). The host had 25 GB free; the deploy removed one superseded image.
- In production, the container ran as UID 1654 with zero restarts and no error lines at startup.
  - These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, the Magazedia culture
    selector, English Cinepedia, `/stern`, `file:w-logo`, `the-new-yorker` and `wiki:issue-pages`.
    `intelligent-life` redirected to `/1843` as before.
  - `api/downloads` without a token returned 401.
  - `css/components/issue-pages.css` is linked from article pages and served.
  - `wiki:issue-pages` was created from the seed and `wiki:formatting` published; `python scripts/check_wiki_docs.py
    prod` then reported all 24 pages **Current**.
- Not checked in production: no production article uses `{{IssuePages}}` yet, and no page sheet has been uploaded
  there. iPhone and iPad rendering of a long issue (hundreds of windows onto one large AVIF) is untested.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261206T082047Z-54cfff7765ad'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:44261e38ddea83731f48456f85ced7a42a1ea8d74400cb38d8f5bdd75f3563bc
```

A rollback leaves `wiki:issue-pages` describing a directive the old image does not render; `{{IssuePages}}` would
show as text until the release is redeployed.
