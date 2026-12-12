# Magazine and issue counts on the home page, December 12, 2026

Production started commit `962e2ea55406` at 12:45 a.m. CST (06:45 UTC). The clean Release build had zero warnings and errors. All 545 tests passed. No schema change.

## Change

Magazedia's home page shows a line under the wordmark and subtitle, such as "3,387 magazines · 4,707 issues". `IndexModel.LoadCatalogueCountsAsync` counts the edition's current articles that are marked as a publication (Eyebrow `MAGAZINE`, `ZINE`, `JOURNAL` or `NEWSLETTER`, or a `Publication` infobox) or as an issue (an issue Eyebrow or the legacy issue infobox). It uses the same classification as the home grid, now shared as `ClassifyMarkedKind`. The grid's fallback, which treats any article with a cover as an issue, does not apply to the counts.

- The counts are cached per site and language for 30 minutes, so they can lag recent edits by that much. A miss parses every candidate article's Markdown: about 70 ms of query and 0.5 s of parsing for 3,130 articles on the development PC.
- "Show more" fragments skip the counts. Other sites never compute them, and an edition with no counted articles hides the line (Japanese and Arabic today).
- Text: `Home.MagazineCount` and `Home.IssueCount` plural forms in English, Arabic (all six categories) and Japanese. The number is bold and the separating dot is drawn by CSS (`.catalogue-counts` in `css/pages/home.css`).

## Production verification

English, Japanese and bare-domain Magazedia, and English Cinepedia returned HTTP 200. The anonymous downloads API returned 401. The expected revision ran as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries. The English home page showed "3,387 magazines · 4,707 issues" in the browser. The Japanese home page and Cinepedia showed no counts line.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T064328Z-962e2ea55406` and `latest` | `sha256:f067c40c2e382e1e9aaffaa70309f43a9901d5c5812dd039c92f52e6ff8e9632` |
| Previous release | `rollback-before-release-20261212T064328Z-962e2ea55406` | `sha256:e41d0f64ec0ec50fb3dabf2d3e45e68c23cc27d212547428aa5c628a72d61026` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T064328Z-962e2ea55406'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e41d0f64ec0ec50fb3dabf2d3e45e68c23cc27d212547428aa5c628a72d61026'
```
