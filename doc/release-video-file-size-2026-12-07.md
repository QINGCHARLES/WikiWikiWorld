# Video File page size release, December 7, 2026

Production started commit `1a9d81ed0761` at 3:44 p.m. CST (21:44 UTC). The video File page shows the file size in the **File details** card. The player has no size label beneath it. There is no database schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T213636Z-1a9d81ed0761` and `latest` | `sha256:e20f07c453edcb88b718a2e7e421beddc101a3d35651db38083c111393b6672f` |
| Previous release | `rollback-before-release-20261207T213636Z-1a9d81ed0761` | `sha256:bf58767b50ca75555c38136fa73b026ca5ccf6876840d2e5c67ea618c5eecff3` |

## Verification

- All 516 .NET tests passed. The exact release image passed both File page checks with disposable data on the production host.
- Chromium verified the native video player and the single size in File details at desktop and mobile widths and with JavaScript disabled on desktop. The image preview retained its dimensions, size and backdrop controls. [Video File page](https://en.magazedia.com/file:skinny-steve-vfx-breakdown-cinefex-no-127) · [Image File page](https://en.magazedia.com/file:cover-of-vman-no-49-fall-winter-2022-2023)
- The English, Japanese and Arabic Magazedia homepages, the culture selector and English Cinepedia returned HTTP 200. The production container ran as UID 1654 with zero restarts and no startup errors in the log check. All 25 English wiki help pages matched their committed sources.

## Rollback

Restore the pinned previous image and verify HTTPS.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T213636Z-1a9d81ed0761'
```

Then restore the default registry tag from the previous image.

```sh
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:bf58767b50ca75555c38136fa73b026ca5ccf6876840d2e5c67ea618c5eecff3'
```
