# Token-based HTML formatting, December 12, 2026

Production started commit `ffabb5b84afc` at 14:58:10 UTC (8:58 a.m. CST). The clean Release build had zero warnings and errors. All 575 .NET tests passed and all nine formatter fixtures matched the reference output. No schema or configuration change was required.

The middleware writes supported UTF-8 documents directly from AngleSharp tokens and falls back to DOM serialization for unsupported markup. Datastar fragments still bypass formatting. The article renderer promotes standalone pullquotes to blocks, and the article template separates the category and icon attributes. See the [development benchmarks and verification limits](../benchmarks/HtmlPrettify/README.md).

## Production verification

The image digest and revision matched the build. The process ran as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries during verification.

English, Japanese and bare-domain Magazedia and English Cinepedia returned HTTP 200. Anonymous downloads API access returned 401. Computing, With downloads and their combination returned populated grids. The home page returned 100 cards and Show more returned a Datastar fragment containing 100 additional cards with no overlap.

Playboy, Vanity Fair November 1989, GQ Style USA Summer 2017 and American Outdoor Guide returned HTTP 200 with both article attributes. Playboy contained two blockquotes. All 412 citation backlinks and eight heading links resolved to document IDs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T145424Z-ffabb5b84afc` and `latest` | `sha256:974ba5ab3f2ff02266b2d4dc0a0221b4409d1a22929bd9752f79ac48882c781e` |
| Previous release | `rollback-before-release-20261212T145424Z-ffabb5b84afc` | `sha256:1b3f73d1857db5fa4515bd52973297a73695f0a5b5253baa1cc2e8fa348f122a` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T145424Z-ffabb5b84afc'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1b3f73d1857db5fa4515bd52973297a73695f0a5b5253baa1cc2e8fa348f122a'
```
