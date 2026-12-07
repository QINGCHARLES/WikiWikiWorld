# Issue-number search release, December 7, 2026

Production started commit `5a60ff3b28fc` at 1:15 p.m. CST (19:15 UTC). The search dropdown and full search now match publication and issue-number queries such as `cinefex 127` against numbered issue titles. The release uses the existing SQLite schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T185847Z-5a60ff3b28fc` and `latest` | `sha256:bf58767b50ca75555c38136fa73b026ca5ccf6876840d2e5c67ea618c5eecff3` |
| Previous release | `rollback-before-release-20261207T185847Z-5a60ff3b28fc` | `sha256:4da62e1197b52aa3b332aa8b10b17095d9864cf9fff33753a592bc07b151c440` |

## Verification

- All 516 .NET tests passed. The localization check reported zero missing or empty strings.
- SSH and HTTPS timed out during the first build. The previous image was still running when connectivity returned. A retry used the same Dockerfile and commit with one BuildKit worker and CPU and memory limits.
- The exact release image passed dropdown and full-search checks on the production host with disposable SQLite data. Each surface returned one Cinefex issue and excluded the fixture with issue number 1270.
- On production, `cinefex 127`, `Cinefex #127`, `Cinefex No. 127`, and `Cinefex № 127` each returned the October 2011 issue exactly once in both surfaces. Chromium opened the article from the dropdown and returned it once after submitting the search with Enter. The [full search](https://en.magazedia.com/Search?q=cinefex%20127) and [issue](https://en.magazedia.com/cinefex-no-127-october-2011) returned HTTP 200, as did the English, Japanese, and Arabic Magazedia homepages, the culture selector, and English Cinepedia.
- The live container ran as UID 1654 with zero restarts and no startup errors in the log check. All 25 English wiki help pages matched the committed sources.

## Rollback

The previous image is pinned in GHCR and on the host. Restore it with the production update script.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T185847Z-5a60ff3b28fc'
```

After verifying the rollback, restore the default registry tag from the previous image.

```sh
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4da62e1197b52aa3b332aa8b10b17095d9864cf9fff33753a592bc07b151c440'
```
