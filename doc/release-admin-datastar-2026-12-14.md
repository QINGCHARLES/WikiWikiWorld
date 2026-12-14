# Datastar admin workspace, December 14, 2026

Production started commit `bf7540638b62dd3f44cb72c2a48dff5a022a4924` at 16:51:37 UTC on December 14, 2026 (10:51:37 a.m. CST). The admin tools now use shared form controls and update the workspace through Datastar. The user directory labels account access and keeps the selected account open after an access change, including when the filter excludes it. Native forms and redirect target search work without JavaScript.

This release required no database migration or host configuration changes. The separate work on email verification and backups stayed out of the image.

## Verification

- The clean Release build finished with zero warnings and errors. All 629 .NET tests, 13 article picker tests, 15 recipient tests and 14 deployment tests passed. Localization checks found no missing or empty entries.
- Four existing heading anchor tests failed in the checked-in browser simulation. The test and article script were unchanged from the previous production release. All four passed with the missing browser APIs supplied in memory.
- Local browser checks on disposable data covered enabling and disabling accounts, filtered selection, mobile sheets, navigation history, form validation, interrupted saves, download edits, upload review, trusted domain decisions and redirect management. Native account changes and redirect search, creation and deletion also worked with JavaScript disabled.
- In production all eight admin routes redirected anonymous visitors to login with the correct return URL. The admin script, admin and form stylesheets, icon sprite and pinned Datastar module matched the Git archive byte for byte. No production account or admin record was changed for verification.
- English and Japanese Magazedia, the language selector, English Cinepedia and login returned 200. Anonymous downloads returned 401 and `/admin` returned 404. All 26 help pages were current.
- The running container matched the release revision and digest, ran as UID 1654 and had zero restarts. The logs contained no failure, critical or unhandled exception entries after startup and checks.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261214T164747Z-bf7540638b62` and `latest` | `sha256:6c9e8f080cc34f26972a3c460fdc189017865fc58d0f0d151da413167666c01c` |
| Previous release | `rollback-before-release-20261214T164747Z-bf7540638b62` | `sha256:9446c3b3955776d080f8624263867d025e0d21f8f4684d962279bda28099e2c4` |

## Rollback

The previous image retains the `/wiki:admin` routes and canonical profile URLs.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261214T164747Z-bf7540638b62'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:9446c3b3955776d080f8624263867d025e0d21f8f4684d962279bda28099e2c4'
```
