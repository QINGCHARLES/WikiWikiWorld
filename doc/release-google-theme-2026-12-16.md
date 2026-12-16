# Google Favorites button theme

Production started commit `6b3ef3d3677a8a78eb1ec48596f906d49e697fe8` at 2026-12-16 07:36:37 UTC. Only the shared footer CSS changed. The button uses the page color scheme for its background, label, border and hover state.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T073335Z-6b3ef3d3677a` and `latest` | `sha256:1cd6271cfbe5c94cb9003a1bed846673c8b93d3e2e745d3c70b37dadc84eb39c` |
| Previous release | `rollback-before-release-20261216T073335Z-6b3ef3d3677a` | `sha256:b68287d7a4aa291ad09c7e1afd1b70f1887088019fc302ec7670754549252afb` |

## Verification

- Clean Release build with zero warnings and errors. All 635 tests passed.
- Live Chromium checks on English Magazedia covered the Light, Dark and System theme cookies with both device appearances. Explicit choices held and System switched without reloading. The button fit at 1440 and 320 px, retained visible keyboard focus and linked to Google Favorites for en.magazedia.com.
- The running digest and revision matched, with UID 1654, zero restarts and no startup failures in the logs. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The unauthenticated downloads API returned 401.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T073335Z-6b3ef3d3677a'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b68287d7a4aa291ad09c7e1afd1b70f1887088019fc302ec7670754549252afb'
```
