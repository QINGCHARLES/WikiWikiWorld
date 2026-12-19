# Profile pictures and theme selection

Production started `6fd3e08178e8cceccadb8bd7bcf676097825f485` at 18:28:51 UTC on December 19, 2026. Branch `codex/profile-picture-release` applies `7920c13` to production revision `b7aaee2`. No schema change was needed.

## Verification

- The clean Release build finished with zero warnings and errors. All 678 tests passed.
- Development checks covered dragging, zooming, resetting, cancelling and saving a crop, reloading the 512×512 PNG and checking all four site copies. All three themes persisted with JavaScript enabled and disabled.
- The signed-in owner saw Change picture and three theme choices without a Save theme button on the [live Settings page](https://en.magazedia.com/@QINGCHARLES/settings). The live account was left unchanged. Anonymous access redirected to login. The profile, editor script and stylesheet returned 200.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401. The running digest and revision matched, with UID 1654, zero restarts and no logged failures during verification.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T182508Z-6fd3e08178e8` and `latest` | `sha256:82cfc83fe60e4a52e8695c75245f73acf340adfa7ce871d0b7957f4672b265d5` |
| Previous release | `rollback-before-release-20261219T182508Z-6fd3e08178e8` | `sha256:372913889cefad27661baead58b9fd3e7dc5ac9a20aea573a21cf3af95f948e3` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T182508Z-6fd3e08178e8'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:372913889cefad27661baead58b9fd3e7dc5ac9a20aea573a21cf3af95f948e3'
```

