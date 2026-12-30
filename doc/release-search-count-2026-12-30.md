# First-page search counts

Commit `a1c559a4f3efa883af7b2a96ff1ef7093e772fbf` started at 02:50:34 UTC on 30 December 2026. No schema change. For a first page with fewer than 50 results the page handler takes the total from the rows already returned. A full page still requires a count. Later pages still clamp the requested page to the last available page. Download-only searches and suggestions are unchanged.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261230T024712Z-a1c559a4f3ef` and `latest` | `sha256:147b13a21ccaa918e336f9b15f80ff6a4bcd24fadf4a3f430f0f9f75a0830efb` |
| Previous | `rollback-before-release-20261230T024712Z-a1c559a4f3ef` | `sha256:96732dc61ee301727af88ba63933727ffd2751e3e72d831ddb7bc1291eba8301` |

## Measurement and verification

The earlier live slowdown was inconclusive. In two passes on the same 48,467 English article revisions, the paired median change in the original eleven queries between `fd7f7ad` and `ded6a53` was −1.1 ms. The three previously empty queries that gained shorthand matches took a median 386 ms longer. This local SQLite sample excludes file and redirect records.

A separate Release comparison alternated the order of the original count and search calls and the new handler over 18 queries in two passes. The download list was empty. All 36 totals and ordered first pages including snippets matched. In 30 pairs below 50 results, the median paired reduction was 35.5%. All 30 ran faster. Three of six larger cases ran faster. No improvement is claimed for those cases.

The three tests for avoiding unnecessary counts failed before the change. All 738 tests passed after it. The clean Release build had no errors or warnings. SQLite checks included 0, 1, 49, 50 and 51 matches and out-of-range requests.

The production container reported UID 1654, zero restarts and the intended revision. All four host checks returned 200 and the unauthenticated downloads API returned 401. Nine live comparisons preserved result links, counts where displayed and paging, including the first, second and clamped last pages of Cinefex and the downloads tab. All 31 full searches retained their first three URLs or the complete list when shorter.

| Public queries | Cases | Previous median ms | Previous p95 ms | Release median ms | Release p95 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Original | 11 | 1953 | 2360 | 1109 | 1593 |
| Wider | 20 | 1852 | 2500 | 1078 | 1406 |
| Under 50 results | 30 | 1906 | 2500 | 1102 | 1406 |
| At least 50 results | 1 | 1437 | 1437 | 1593 | 1593 |

These are single client passes including network time. The p95 is nearest rank. The smaller group is too small for a reliable tail estimate. No reader traffic or conversion effect was measured.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T024712Z-a1c559a4f3ef'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:96732dc61ee301727af88ba63933727ffd2751e3e72d831ddb7bc1291eba8301'
```
