# XML sitemap size and cache checks

Production started `a7e8c56f667b7cb090f277db588904d79f853a05` at 00:32:38 UTC on 29 December 2026. No schema change was required.

The root counts the three utility links actually published. The service checks current edition revision count and latest revision ID before reusing the cached document. Downstream HTTP caches still have the existing one-hour lifetime. Section requests use live revisions.

The single-document root and section pages measure escaped UTF-8 bytes, including image elements and the closing tag, against 52,428,800 bytes. When a complete URL would exceed the budget the section writer starts the next page with it. The index enumerates these same splits. Requesting a later section page entails serializing earlier pages. Revisit that cost as the number of pages grows.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Sitemap limits | `release-20261229T002900Z-a7e8c56f667b` and `latest` | `sha256:db586ea19f7807eaf514493db8a8adca3f71d0dfc8b5e1406237cea38b75ab67` |
| Previous production | `rollback-before-release-20261229T002900Z-a7e8c56f667b` on the host and GHCR | `sha256:ffa732c3dd60436b8b382b30dd5903a8f979749d3bc40ed3e3d8b0e9147f3a3b` |

## Verification

- The original service switched to an index at the 49,999 URL test. The new warm-cache SQLite fixture verifies 49,999 and 50,000 single-document URLs and a complete index at 50,001. A second fixture uses 40 images per article and a reduced byte limit. It verifies exact-fit documents, one byte less, page membership and retained images.
- Clean Release build with zero warnings and errors. All 714 tests passed. Four loopback tests initially failed with the no-build option because development settings had not been copied into the output. The documented test command passed after rebuilding.
- The previous cached English root had 49,480 URLs. Its live sections included eleven additional pages and five newer revisions during ongoing editing. After deployment the root and the union of section sitemaps matched, with 49,502 unique URLs and 48,818 image elements in 12,731,305 bytes. All 49,391 article inventory URLs remained. Against the previous root, 22 locations were new and 11 changed entries had later modification dates. No location disappeared.
- A second root read matched. The excluded file and redirect sections and an out-of-range article page returned 404. The initial startup connection was refused. After retry, English and Japanese Magazedia, the selector and English Cinepedia returned 200. The anonymous downloads API returned 401. The running digest and commit matched with UID 1654 and zero restarts. The startup logs contained no failure, critical or unhandled exception matches.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T002900Z-a7e8c56f667b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ffa732c3dd60436b8b382b30dd5903a8f979749d3bc40ed3e3d8b0e9147f3a3b'
```
