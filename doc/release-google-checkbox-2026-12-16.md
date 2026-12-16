# Google Favorites checkbox

Production started commit `4f827094d5f5ac0ab6af8d81424aef5e27e778d4` at 2026-12-16 07:18:55 UTC. Only the shared Google Favorites partial and footer CSS changed. The emoji gives a visual cue and does not report account state.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T071552Z-4f827094d5f5` and `latest` | `sha256:b68287d7a4aa291ad09c7e1afd1b70f1887088019fc302ec7670754549252afb` |
| Previous release | `rollback-before-release-20261216T071552Z-4f827094d5f5` | `sha256:83aa0d2a8d30f68969464bf3e331d06cd809438a4cc75af68dd11a4db29feab9` |

## Verification

- The clean Release build had zero warnings and errors. All 635 tests passed.
- Live Chromium checks found the checkbox and correct edition URL on English Magazedia at 1440 and 320 px, Japanese and Arabic Magazedia at 320 px, and English Cinepedia, Makers, CRTR and Fanfare at 375 px. Each home page returned 200. The button fit each viewport and the emoji stayed out of the accessible name.
- The production image and revision matched, with UID 1654, zero restarts and no startup errors in the logs. The Magazedia selector returned 200 and the unauthenticated downloads API returned 401.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T071552Z-4f827094d5f5'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:83aa0d2a8d30f68969464bf3e331d06cd809438a4cc75af68dd11a4db29feab9'
```
