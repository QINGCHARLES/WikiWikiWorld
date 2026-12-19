# 25 MiB image uploads

Production started `d96f791c3af15d815a17fba96e59ca018c0819e4` at 06:47:49 UTC on December 19, 2026 (12:47 a.m. CST). The release branch `release/image-upload-limit` applies the main commit "Raise the image upload limit from 10 MiB to 25 MiB" to the previous production revision `5546195`, keeping the unconfigured Email/Turnstile commit `f31b84c` out of production. No schema change was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T064433Z-d96f791c3af1` and `latest` | `sha256:65396fea4cb0d8657d9c3cac4d45b81f3396748472962e1f971ac8296d6799f3` |
| Previous release | `rollback-before-release-20261219T064433Z-d96f791c3af1` | `sha256:92d438df157236f1f81cac31d1ceae44430e8b9f4d6e17ceb8c3415acda0be4b` |

## Change

`ImageValidationHelper.MaxFileSizeBytes` was 10 MiB from the first commit, with no recorded reason. Four full-size *Purple* № 31 covers of 10.7 to 14 MB were refused. Images now share the 25 MiB default video limit, which fits inside Kestrel's request body limit. The display-size and share-image caches use the same constant and keep their separate pixel limits. The editor, the header tool and the Arabic and Japanese texts state the new size.

## Verification

- The clean Release build of the release commit had zero warnings and errors. All 662 tests passed.
- In development, a 14 MB JPEG uploaded and its 640 and 1920 pixel AVIF copies were served. A 26 MiB file was refused with 400.
- Production matched the release digest and revision, with UID 1654, zero restarts and no logged failures. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The downloads API returned 401.
- The four covers were then uploaded to production at full size.

## Rollback

Files already uploaded above 10 MiB stay available after a rollback, but the older build makes no new smaller copies of them.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T064433Z-d96f791c3af1'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:92d438df157236f1f81cac31d1ceae44430e8b9f4d6e17ceb8c3415acda0be4b'
```
