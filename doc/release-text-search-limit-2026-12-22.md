# Limit on full-text search pages

Production started `b3a07b87d59b3b6729d8a879be0539447cfbf0ab` at 21:07:42 UTC on December 22, 2026. No schema change.

## Cause

The site was very slow or unreachable from about 20:28 UTC, and probably slowed earlier, until this release. A crawler was requesting the side pages of every article: old revisions, history, Talk, edit, links and uses, about nine requests a second. "What links here" and "What uses this file" search the text of every current article. Requested faster than they finished, they took both processors, and queries took up to 12 seconds.

The day's earlier releases were not the cause: the image from before them (`5d3ef2b`) was put back for a few minutes and was just as slow. Two image builds and a comparison of the old and new uploads ran on the server during the same period and will have added load.

## Change

`/links` and `/uses` share one search at a time for visitors and another for members, each with two waiting. Other requests get 429 with `Retry-After`. `robots.txt` asks crawlers to skip both pages, which were already kept out of search results.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261222T210225Z-b3a07b87d59b` and `latest` | `sha256:e05a0c36f7f341f316999ae8f1526971e0833c9687c40e41b99fbb2013ea7238` |
| Previous image (carousel and API conflicts) | `rollback-before-release-20261222T210225Z-b3a07b87d59b` on the host and GHCR | `sha256:9b299fca8591d9f08d9670ccb24038e14bca10611bf8898d24fd8c3968dcc929` |

## Verification

- The Release build had no warnings or errors, and all 693 tests passed.
- A simulated crawl of nine requests a second, on two processors: articles took a median of 6.7 seconds before and 0.05 seconds after.
- On live, within a minute of the start, the home page answered in 0.07 to 0.25 seconds on the server. All main sites, the login and registration forms, images and the Talk carousel worked from outside. Zero restarts and no failures in the log.

## Still open

- The crawler was not identified. Request logging is off, and connections came from many addresses.
- The two searches are still slow (over half a second each). A full-text index or a stored table of links would remove the scan.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T210225Z-b3a07b87d59b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:9b299fca8591d9f08d9670ccb24038e14bca10611bf8898d24fd8c3968dcc929'
```
