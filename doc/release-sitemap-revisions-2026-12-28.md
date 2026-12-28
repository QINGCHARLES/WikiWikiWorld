# Current revisions in section sitemaps

Production started `2694f31125a0daaa4e196cb0b7322b3df63637b3` at 15:20:22 UTC on December 28, 2026. Previous production ran `c3dd435306023c4fcf8ca77c4ea21ddde4a31ace`. No schema change was required.

An edit could move an article beyond the last cached revision ID and leave it out of the section sitemap. Each section request now reads the requested page of current revisions. The root sitemap retains its one-hour document cache.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Current revisions | `release-20261228T065059Z-2694f31125a0` and `latest` | `sha256:d23743e497d57242f27b2dcc0f1f41de9aa5be2a7664636cacc4cccb3e30ccc4` |
| Previous production | `rollback-before-release-20261228T065059Z-2694f31125a0` on the host and GHCR | `sha256:2da3813ad4e77b88922e672faa7aedf9e5d20f21f6fb006bcf6c80ee4f15e9dc` |

## Verification

- The regression test failed before the fix. The clean Release build had zero warnings and errors. All 705 tests passed.
- Production matched the digest and revision with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- English and Japanese Magazedia, the culture selector and English Cinepedia returned 200. The anonymous downloads API returned 401. Section page 2147483647 returned 404.
- English Magazedia's first article sitemap contained 46,532 unique URLs before and after adding the cover credit to Purple Prose issue 8. Its lastmod advanced from December 19 to December 28 at 15:20:53 UTC on the next request.
- Both section responses and the root sitemap (46,616 unique URLs) included all 253 restored issues with their expected original image URLs.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T065059Z-2694f31125a0'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:2da3813ad4e77b88922e672faa7aedf9e5d20f21f6fb006bcf6c80ee4f15e9dc'
```
