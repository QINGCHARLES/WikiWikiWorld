# Issue navigation after lists, December 11, 2026

Production started commit `197510eb6280` at 10:54:10 p.m. CST on December 11 (04:54:10 UTC on December 12). Issue navigation now renders on its own line after a bulleted External links list, with or without a blank line. The release uses the existing database schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T045057Z-197510eb6280` and `latest` | `sha256:7051e22ec4d50ba2f08b6c145f1921e1448ba583f6c141f62479f234eb1edf45` |
| Previous release | `rollback-before-release-20261212T045057Z-197510eb6280` | `sha256:8de0d7571c813dad5589849b51a62998cbdd21f2ee89d3b2fd14e0a3b1fb538d` |

## Verification

- A clean Release build reported zero warnings and errors. All 545 tests passed, including both spacing variants and cases where the directive stays literal inside a list or quote.
- Three archived production revisions displayed literal directive text before deployment. After deployment, each displayed its navigation cards immediately after the list and before Citations. The cards linked to the current issue pages. [032c № 14](https://en.magazedia.com/032c-no-14-winter-2007-2008/revision/202612120428445089918), [032c № 31](https://en.magazedia.com/032c-no-31-winter-2016-2017/revision/202612120429044091194), [Playboy (US), Summer 2026](https://en.magazedia.com/playboy-usa-summer-2026/revision/202612112121119391472).
- Production ran the expected revision as UID 1654 with zero restarts and no failure, critical, or unhandled exception entries in the startup logs. English, Japanese, and bare-domain Magazedia and English Cinepedia returned 200. The anonymous downloads API returned 401.
- Published the Issue Navigation help update as revision 28436. A separate read-only help check reported all 26 pages Current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T045057Z-197510eb6280'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:8de0d7571c813dad5589849b51a62998cbdd21f2ee89d3b2fd14e0a3b1fb538d'
```
