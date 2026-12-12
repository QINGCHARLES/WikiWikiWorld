# Home cover lazy loading, December 12, 2026

Production started commit `30b1dc90db90` at 20:18:11 UTC (2:18 p.m. CST). The clean Release build had zero warnings and errors. All 604 .NET tests passed. No schema or configuration change was required.

The first seven covers of each batch load eagerly, enough for the widest grid row. Remaining images use native lazy loading and asynchronous decoding. Responsive source selection and card dimensions are unchanged.

## Production verification

The container ran the expected revision and image as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries. Japanese and bare-domain Magazedia and English Cinepedia returned HTTP 200. Anonymous downloads API access returned 401.

The English home page and its Show more fragment returned 100 distinct cards each with no overlap. Each had seven eager and 93 lazy covers. With downloads and Computing each returned the same split. Their combination had seven eager and 11 lazy covers.

Fresh Chromium sessions loaded 7 of 100 covers at 390 × 844 and 40 of 100 at 1440 × 900 before scrolling. All visible covers loaded without errors. Browsers decide how far ahead to load lazy images.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T201510Z-30b1dc90db90` and `latest` | `sha256:bde4db03d73cdef0c4ee86af1dcb7c5c10b68720dc10799e1d7614bd675ed5ea` |
| Previous release | `rollback-before-release-20261212T201510Z-30b1dc90db90` | `sha256:b539dd55f5a160379431e4d72431185c6096da3180be7b81585a39840859b8de` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T201510Z-30b1dc90db90'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b539dd55f5a160379431e4d72431185c6096da3180be7b81585a39840859b8de'
```
