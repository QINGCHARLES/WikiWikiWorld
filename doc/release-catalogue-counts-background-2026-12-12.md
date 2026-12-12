# Home page counts refreshed in the background, December 12, 2026

Production started commit `87191c45cd5f` at 8:14 a.m. CST (14:14 UTC). The clean Release build had zero warnings and errors. All 545 tests passed. No schema change.

## Change

This follows the [first counts release](release-catalogue-counts-2026-12-12.md) earlier the same day.

- **Off the request path.** `CatalogueCountsRefresher`, a hosted service, counts every Magazedia edition that has articles at startup and every 30 minutes. The home page reads its last result through `GetCounts(Culture)` and never waits for a count. Before the first round finishes, an edition shows no line. A failed round is logged and keeps the previous numbers. `IndexModel.LoadCatalogueCountsAsync` and its memory-cache entry are gone. The classification is unchanged: `IndexModel.ClassifyMarkedKind` and `PublicationPipeline` are now `internal` so the service can share them.
- **Wording.** The line says "publications" rather than "magazines", because the count includes zines, journals and newsletters. The key `Home.MagazineCount` is now `Home.PublicationCount`. Arabic uses دورية ("periodical") in all six plural forms, and Japanese uses `{0}誌`.
- `HomePageTests` builds the page model with a refresher that is never started.

## Production verification

English, Japanese and bare-domain Magazedia, and English Cinepedia returned HTTP 200. The anonymous downloads API returned 401. The expected revision ran as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries. The English home page showed "3,390 publications · 9,899 issues". Issues are up from 4,707 at the first release because about 5,700 articles were created between 07:00 and 11:00 UTC; the per-hour counts in the database confirm it.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T141117Z-87191c45cd5f` and `latest` | `sha256:1b3f73d1857db5fa4515bd52973297a73695f0a5b5253baa1cc2e8fa348f122a` |
| Previous release | `rollback-before-release-20261212T141117Z-87191c45cd5f` | `sha256:f067c40c2e382e1e9aaffaa70309f43a9901d5c5812dd039c92f52e6ff8e9632` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T141117Z-87191c45cd5f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:f067c40c2e382e1e9aaffaa70309f43a9901d5c5812dd039c92f52e6ff8e9632'
```
