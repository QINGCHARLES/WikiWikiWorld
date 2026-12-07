# Video embed header release, December 7, 2026

Production started commit `381056543e3f` at 4:44 p.m. CST (22:44 UTC). Embedded videos show the File article title and a **File info** link in the player header. The header slides out during playback and returns on pause, at the end, or on keyboard focus. Without JavaScript it sits above the poster, and the poster links directly to the MP4. This release uses the existing database schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T223706Z-381056543e3f` and `latest` | `sha256:cee6ea64f66b505fa5874dcfe68f8185d7412cf1cf594b4dc2800d2e86dd33f3` |
| Previous release | `rollback-before-release-20261207T223706Z-381056543e3f` | `sha256:e20f07c453edcb88b718a2e7e421beddc101a3d35651db38083c111393b6672f` |

## Verification

- All 518 .NET tests passed, and the localization check reported zero missing or empty strings. The exact release image served the header in English, Arabic and Japanese and passed the caption placement, stylesheet, script and File page checks with disposable data.
- Chromium verified the live embed at desktop and mobile widths. Playback hid the header without shifting the frame. Tab focus and pausing restored it. With JavaScript disabled, the header sat above the poster and the direct MP4 URL remained in the play link. **File info** opened the correct File page in each case. [Cinefex issue](https://en.magazedia.com/cinefex-no-127-october-2011)
- The Magazedia English, Japanese and Arabic homepages, the culture selector and English Cinepedia returned HTTP 200. The production container ran as UID 1654 with zero restarts and no startup errors in the log check.
- The Video guide was updated to revision `22096` and verified in the browser. All 25 English wiki help pages matched their committed sources. [Video guide](https://en.magazedia.com/wiki:video)

## Rollback

Restore the pinned previous image and verify HTTPS.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T223706Z-381056543e3f'
```

Then restore the default registry tag from the previous image.

```sh
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e20f07c453edcb88b718a2e7e421beddc101a3d35651db38083c111393b6672f'
```

Restore the Video guide from revision `21954` if the previous app remains in service.
