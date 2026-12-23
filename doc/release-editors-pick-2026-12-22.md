# Editor's pick on the home page

Production started `93a334bb676d64042fefe58a2ff72bd0874f6621` at 02:55:52 UTC on December 23, 2026 (December 22 CST). Magazedia's home page gained a weekly editor's pick, a descriptive title and a tidier heading outline, and the top chart entry no longer squeezes its name and date on tablets. No schema change.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T025255Z-93a334bb676d` and `latest` | `sha256:7b7749f581f70d24442ca6221c6c43f4829ee41e5779c53a90817d86e89f16a6` |
| Previous image (cover letters) | `rollback-before-release-20261223T025255Z-93a334bb676d` on the host and GHCR | `sha256:1573bf8e2831f032dfcfb6e95914795c63944575663d4447563906e6a064dc24` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 tests passed.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese and Arabic home pages, the culture selector and Cinepedia returned 200; `api/downloads` returned 401.
- On live at 1280, 900 and 375 pixels: the new title, *George* as the first pick, ten chart entries, the five conversations, no sideways scrolling and no script errors.
- All 28 help pages are Current.
- The change to the second pick was tested in development with an earlier `EditorsPicksStart`.

## Keeping it going

Only three picks are listed, so *George* returns on January 11, 2027 unless more are added to the end of `EditorsPicks` first. Editions without picks do not show the band.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T025255Z-93a334bb676d'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1573bf8e2831f032dfcfb6e95914795c63944575663d4447563906e6a064dc24'
```
