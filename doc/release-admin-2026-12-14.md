# Admin workspace, December 14, 2026

Production started commit `5dc506e360f125c7f891d1b4b54edd030f5afdd9` at 16:02:44 UTC on December 14, 2026 (10:02:44 a.m. CST). The admin overview and six tools now live under `/wiki:admin`. Sections show records next to their details on wider screens and open a detail sheet on phones. The old `/admin` path is available for an article. Old admin bookmarks do not redirect.

The release required no database migration or host configuration changes. It keeps the deployed profile route (`/@user/profile`). Unreleased profile, email verification and backup changes stayed out of the image.

## Verification

- The clean Release build had zero warnings and errors. All 619 .NET tests and 13 article-picker tests passed. The localization check found no missing or empty entries in English, Arabic or Japanese.
- Before release, browser checks with disposable data covered account access, upload review, download creation, editing, notes, deletion and restoration, trusted-domain decisions, domain redirects and operator-only file migration. A sample magazine rendered at `/admin` with history at `/admin/history`.
- Live, all eight admin routes redirected anonymous requests to sign-in with the requested return URL. The published admin stylesheet and script matched the commit. The old `/admin`, `/Admin`, `/Admin/Users` and `/Admin/Downloads` returned 404. No production admin records were changed during verification.
- English and Japanese Magazedia, the language selector, English Cinepedia and the login page returned 200. The downloads API returned 401 without credentials. All 26 help pages were current according to `python scripts/check_wiki_docs.py prod`.
- The running container matched the release revision and digest, ran as UID 1654 and had zero restarts. Startup and smoke checks produced no `fail:`, `crit:` or `Unhandled` log lines.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261214T155709Z-5dc506e360f1` and `latest` | `sha256:35f4ae84dad4809489cefd238592ae23af0b2c9c4af3753c47d4c31560074610` |
| Previous release | `rollback-before-release-20261214T155709Z-5dc506e360f1` | `sha256:35075bfd9e8f8205835355ce48bd9896c166337662328a50c5082504033a79be` |

## Rollback

The previous release reserves `/Admin` again. An article created at that path would become unreachable while the old version is running.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261214T155709Z-5dc506e360f1'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:35075bfd9e8f8205835355ce48bd9896c166337662328a50c5082504033a79be'
```
