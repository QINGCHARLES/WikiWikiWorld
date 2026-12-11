# Home grid caching, December 11, 2026

Production started commit `9326bbae8ca1` at 4:54 p.m. CST (22:54 UTC). The release uses the existing schema. Each site and language edition caches the first batch of public cards and its cursor for 60 seconds, keyed by the selected category button and downloads toggle. Arbitrary categories and subsequent batches query SQLite directly. A committed article deletion invalidates all grid variants in its edition.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261211T225213Z-9326bbae8ca1` and `latest` | `sha256:ab4876871eb3c294197ce49886377f273668eb71dffdad2f135e49f792365211` |
| Previous release | `rollback-before-release-20261211T225213Z-9326bbae8ca1` | `sha256:2fa2e6b9f548237a89cef8c6de8277372a82badab5d9478e4f316cded786e84b` |

## Verification

- The clean Release build had zero warnings and errors. All 541 tests passed, including SQLite checks for cache reuse, filter and paging bypasses, edition isolation, and invalidation after deletion.
- In a browser on English Magazedia, Computing showed 61 cards, With downloads showed 100 on its first page, and their combination showed 18. Each clicked filter matched a direct request to the same URL in membership and order. All 18 combined results belonged to the Computing grid and had a download link on the live article.
- Clicking Show more grew the unfiltered grid from 100 to 200 distinct cards, preserving the first batch in order. The same check passed with With downloads selected, including the download flag on the continuation request.
- The production container ran the expected revision as UID 1654 with zero restarts. Its logs contained no failure, critical, or unhandled exception entries at the health check. The English, Japanese and bare-domain Magazedia home pages and English Cinepedia returned 200. The anonymous downloads API returned 401. All 26 seeded help pages were current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261211T225213Z-9326bbae8ca1'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:2fa2e6b9f548237a89cef8c6de8277372a82badab5d9478e4f316cded786e84b'
```
