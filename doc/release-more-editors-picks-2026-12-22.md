# 17 more editor's picks

Production started `1f179b40e2641b61beccc544da1442b3af923d49` at 03:21:04 UTC on December 23, 2026 (December 22 CST). The home page's editor's pick now has 20 weekly entries, and the pick's name scales with its column so long words stay on one line on tablets and small laptops. No schema change.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T031735Z-1f179b40e264` and `latest` | `sha256:3fcb10d1b9b17b1635d7972bf0cdbd68643853812db19319e43381f64bbc1cc7` |
| Previous image (first editor's picks) | `rollback-before-release-20261223T031735Z-1f179b40e264` on the host and GHCR | `sha256:7b7749f581f70d24442ca6221c6c43f4829ee41e5779c53a90817d86e89f16a6` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 tests passed.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese and Arabic home pages, the culture selector and Cinepedia returned 200; `api/downloads` returned 401.
- All 39 issue and magazine pages used by the picks returned 200 on live.
- All 20 names fit on one line on live at ten widths from 320 to 1920 pixels. *George* is the current pick.
- In development, 15 of the 17 new picks resolved with covers; *The "E" Ticket* № 24 and *Scrye* № 1 are not in the development copy.

## Keeping it going

*Byte* starts on January 11, 2027 and the last pick, *Adbusters*, on May 3. *George* returns on May 10 unless more are added to the end of `EditorsPicks` first. *Private Eye* (March 22) and *Mad* (March 29, for April Fools' Day) are timed, so adding or removing picks before them moves them.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T031735Z-1f179b40e264'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7b7749f581f70d24442ca6221c6c43f4829ee41e5779c53a90817d86e89f16a6'
```
