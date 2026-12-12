# Static asset caching, December 11, 2026

Production started commit `0ce84b456299` at 9:45 p.m. CST on December 11 (03:45 UTC on December 12). The SDK now fingerprints and precompresses shipped assets. The release uses the existing database schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T034245Z-0ce84b456299` and `latest` | `sha256:8de0d7571c813dad5589849b51a62998cbdd21f2ee89d3b2fd14e0a3b1fb538d` |
| Previous release | `rollback-before-release-20261212T034245Z-0ce84b456299` | `sha256:ab4876871eb3c294197ce49886377f273668eb71dffdad2f135e49f792365211` |

## Verification

- The clean Release build had zero warnings and errors. All 541 tests passed.
- English Magazedia loaded 47 local stylesheets, scripts and fonts totaling 207,030 encoded body bytes. A repeat visit reused all 47 with zero network transfers for them. Show more expanded the grid from 100 to 200 cards. Computing and With downloads together showed 18 cards. The browser reported no page errors.
- Fingerprinted CSS, JavaScript, SVG, WOFF2 and AVIF responses carried a one-year immutable cache policy. CSS, JavaScript and SVG used Brotli. Bare variables.css returned `no-cache` and 304 with its matching ETag. The uploaded site logo retained its 30-day policy.
- The container ran the expected revision as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The anonymous downloads API returned 401. All 26 seeded help pages were current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T034245Z-0ce84b456299'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ab4876871eb3c294197ce49886377f273668eb71dffdad2f135e49f792365211'
```
