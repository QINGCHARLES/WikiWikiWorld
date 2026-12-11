# Glass search tint and .NET servicing, December 10, 2026

Production started commit `e9f5f8a6630d` at 6:23 p.m. CST on December 10 (00:23:52 UTC on December 11). The release uses the existing database schema.

- The article search header uses CSS `alpha()` to apply the glass tint. The site's browser policy accepts both Baseline Newly available and Widely available features.
- ASP.NET Core Identity, EF Core and SQLite packages in the affected dependency chain moved to 11.0.1. The image runs ASP.NET Core and .NET 11.0.1. [Identity advisory](https://github.com/advisories/GHSA-47j5-f64q-w7xc)
- The Web project pins `Microsoft.Bcl.Cryptography` to 11.0.1 because the JwtBearer dependency chain resolves 10.0.2. Remove the pin once a restore without it resolves a patched version and a transitive audit confirms the advisory is clear. [Cryptography advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261211T002040Z-e9f5f8a6630d` and `latest` | `sha256:86a56d26bc110a364adae49d8aba756361e71d3220fc1ea8d433c8d737a0ac81` |
| Previous release | `rollback-before-release-20261211T002040Z-e9f5f8a6630d` | `sha256:3cc9e138244ee77250eb2833f4b91c89a7d61e119ec481b9c9e1a15a5bc02659` |

## Verification

- The clean Release build had zero warnings and errors. All 518 tests passed, and a transitive NuGet audit reported zero vulnerable packages in the three projects.
- Production ran as UID 1654 with zero restarts and no failure, critical, or unhandled exception entries in the startup logs. The English, Japanese, and bare-domain Magazedia home pages and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- Production served `alpha()` in the article's versioned header stylesheet. Chromium showed the active glass tint over the loaded hero image. With JavaScript disabled, the native search field was visible and its form pointed to `/Search`. [Article used for verification](https://en.magazedia.com/gq-style-usa-summer-2017)
- `python scripts/check_wiki_docs.py prod` found all 25 help pages current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261211T002040Z-e9f5f8a6630d'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:3cc9e138244ee77250eb2833f4b91c89a7d61e119ec481b9c9e1a15a5bc02659'
```
