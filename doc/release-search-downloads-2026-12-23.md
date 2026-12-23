# Downloads first in search

Production started `d58393fe49aecc4a96442913724fb787e8f9eec3` at 15:37:19 UTC on December 23, 2026. No schema change.

- The header suggestions open with "Ready to download": up to three matching issues with a file (two on phones), newest cover date first, then a link to all of them and five other results. Issues that only mention the query lead only when no title matches.
- `/Search?q=…&downloads=1` shows only downloadable issues as covers with format and size, 24 a page. The ordinary list has 50 a page and labels results that have a download. The switch is shared with the home grid.
- A query of several words also matches titles with every word in any order ("playboy 2026").
- Two earlier builds were live for minutes the same afternoon. `9267b25` read every downloadable issue's text from the database for each suggestion, about 0.65 s. `819d94b` searched in memory, but the first search after a start took 10 s. `CatalogueCountsRefresher` now prepares the list at startup and every half hour.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T153358Z-d58393fe49ae` and `latest` | `sha256:db1cfdf482ffe07c12363ff57743b1d058a870cf938ae9014616878e824beb86` |
| Previous search (sign-up note) | `rollback-before-release-20261223T151940Z-9267b25a1bbe` on the host and GHCR | `sha256:e869a82a73031607d22e02f1a2bfe4f94c1a04696c13dd729e9983732ff3f9f9` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 existing tests passed. No tests were added for the new behaviour.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English home page, the culture selector and searches on the Japanese, Arabic and Cinepedia sites returned 200; `api/downloads` returned 401.
- Live downloads: "playboy" 641, "playboy 2026" 17, "super street" 185, "wired" 41, "cinefex 127" 1.
- Measured on the host soon after the start: suggestions 0.16–0.37 s including the first, the downloads page under 0.1 s, all results for "playboy" (20,487) 0.5–0.7 s.
- The layout was viewed at desktop and phone widths in light and dark on the development site, and at phone width in production on the previous build, whose pages are the same.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T151940Z-9267b25a1bbe'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e869a82a73031607d22e02f1a2bfe4f94c1a04696c13dd729e9983732ff3f9f9'
```
