# Matted home grid and loose Eyebrow matching — 4 December 2026

Production moved to commit `eb2752374afe` at 08:59 UTC on 4 December (2:59 a.m. CST), built from a clean checkout of that commit. No database migration was needed, and rollback preserves every edit made after it.

**What changed.**

- **Matted home grid.** Each card on the home grid is a mat of warm grey board, with the whole cover mounted inside its margin. Covers use `object-fit: contain`, so they are no longer cropped to fit. Each cover casts a shadow down and to the left, shaped to the cover. On hover or keyboard focus, the picture lifts slightly and a leaf of mat board slides out from behind the mat. The leaf shows the publication's logo or name, then the issue. It comes from the bottom edge, or from the top when the card is near the bottom of the window. Touch screens have no hover, so they show the title written small on the mat's bottom margin. The work is in `wwwroot/css/pages/home.css`, `wwwroot/js/home-grid.js` and `Pages/_HomeCoverItems.cshtml`.
- **Header-only cards dropped.** The grid used to fall back to an article's `{{HeaderImage}}`, as a two-column card, when it had no cover. It now shows only `{{CoverCarousel}}` articles whose cover resolves (`LatestArticlesWithCoverSpec`, renamed from `LatestArticlesWithCoverOrHeaderSpec`). An issue whose cover file is missing is left out, not shown with its header. Since every card is now one column wide, the last-row trimming counts cards instead of measuring rows.
- **Eyebrow matching** (commit `a996ea3`). `{{Eyebrow}}` values are matched without regard to case, spaces, hyphens or underscores. Saves now warn about:
  - an Eyebrow value that shows no label;
  - a value not written in its canonical form;
  - an `{{Infobox PublicationIssue}}` with no issue Eyebrow.
- The release also carries documentation that is not part of the site: the Quiver Arrow fallback for tracing mastheads, with `scripts/vectorize-logo-with-quiver.ps1`, and a note recording the merge of the two Bloomberg Businessweek 8–14 December 2014 articles.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261204T085826Z-eb2752374afe` (also `latest`) | `sha256:791a6643481cc7d398096f55d5075dd6ad8f07d015f06ace3d4f2854ed75d47d` |
| Previous active image (`170b6fbaeeeb`, contents page-wrap) | `rollback-before-release-20261204T085826Z-eb2752374afe` (pinned on host and in GHCR) | `sha256:922386f79fc1a5e882753d2fb6603e1979bd647085cdc3b24cfefc93a2efceb9` |

## Verification

**Before deploying**

- The Release build had no warnings, and all 500 tests passed. The header-extraction theory went with the code it tested. The home page test now checks that an article with only a header, or with a cover that does not resolve, is left out.
- On development, at 1024 and 1920 px:
  - the grid had 100 matted cards, no header cards and no short rows;
  - "Show more" restored the hidden cards and left full rows;
  - the label slid out on hover;
  - the console showed no errors.
- The owner reviewed the mat size, shadow and label design on development during the session.

**After deploying**

- The deploy confirmed production was still on `922386f…` before pinning it. The host's `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`).
- The live container ran the release digest as UID 1654, with zero restarts and no `fail:`, `crit:` or unhandled-exception log lines.
- English, Arabic and Japanese Magazedia, the culture selector at magazedia.com, Cinepedia, and `/?category=computing` returned HTTP 200.
- The live home page served 100 matted cards, no header cards and 100 inscriptions. The versioned `home.css` carries the mat rules.
- Live grid checks:

  | Viewport | Result |
  | --- | --- |
  | 1024 px (4 columns) | All 100 and then 200 cards showed, in full rows. |
  | 1920 px (7 columns) | 98 of 100 cards showed, then 196 of 200, then 294 of 300, with no short row. |
  | Mobile (375 px) | One column, the inscription showed, and the page did not overflow. |

- Hovering a DUMMY cover slid out its label ("№ 44 · Autumn 2014").

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261204T085826Z-eb2752374afe'
```

If the rollback will stay in place, point `latest` back at the previous digest on the host:

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:922386f79fc1a5e882753d2fb6603e1979bd647085cdc3b24cfefc93a2efceb9
```

A rollback brings back the cropped, unmatted grid and the two-column header-only cards. `MAGAZINE ISSUE`-style Eyebrows would show no label again, and the new save warnings would stop. No content depends on this release: the 10 spaced Eyebrows were already rewritten to `MAGAZINEISSUE`.
