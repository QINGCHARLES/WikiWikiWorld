# Article rendering cache, December 12, 2026

Production started commit `b14cd6043792029d2736b549e1e855349ddb2aac` at 21:30:36 UTC (3:30 p.m. CST). The application reuses current article HTML and metadata for up to five minutes within an estimated 64 MiB per-instance budget. Bookmark controls and other visitor-specific content still render on every request. Articles containing download boxes bypass the cache.

No schema or host configuration changes were required. See [cache settings and invalidation](../PROJECT.md#article-rendering-cache).

## Verification

The clean Release build had zero warnings and errors. All 611 tests in the release commit passed. Development checks against a database copy confirmed hits, misses, eviction, absolute expiry, the size limit and separate signed-in and anonymous controls.

The first HTTPS probe during the container switch failed before the listener was ready. Subsequent checks returned 200 for English, Japanese and bare-domain Magazedia and English Cinepedia. Anonymous access to the downloads API returned 401. The container ran as UID 1654 with the expected image digest and revision, zero restarts and no failure, critical or unhandled exception entries in the startup logs. The deployed settings contained 300 seconds and 64 MiB with no environment overrides.

The HTML hashes for [Playboy](https://en.magazedia.com/playboy), [Vogue](https://en.magazedia.com/vogue), [Vanity Fair](https://en.magazedia.com/vanity-fair) and [GQ Style USA Summer 2017](https://en.magazedia.com/gq-style-usa-summer-2017) matched their pre-deployment hashes after excluding antiforgery token values. Repeated requests produced fresh tokens. GQ Style retained its download box. These public checks verified output. Cache counters were observed on development only.

The default home grid, With downloads and Fashion & Beauty each returned 100 covers and a distinct second page of 100 through Show more. Combining the two filters returned 19 covers and no further page.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T212738Z-b14cd6043792` and `latest` | `sha256:b39f21862d7098b0125552205097e98603ff4ccee4af5f01163db3eb006da5fd` |
| Previous release | `rollback-before-release-20261212T212738Z-b14cd6043792` | `sha256:3bc392f7f1dc79dfcc4ce84366696d40b8375371b33d610431ccf2896d4a4eb3` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T212738Z-b14cd6043792'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:3bc392f7f1dc79dfcc4ce84366696d40b8375371b33d610431ccf2896d4a4eb3'
```
