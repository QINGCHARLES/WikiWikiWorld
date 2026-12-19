# Revision byline alignment

Production started `b7aaee24fb9a672ad9cd79e7e39ddca595d1e6e3` at 18:22:54 UTC on December 19, 2026. Branch `codex/revision-alignment-release` applies `c912d42` to production revision `73bd009`. Only the revision history stylesheet changed.

## Verification

- The clean Release build finished with zero warnings and errors. All 677 tests passed.
- In Chrome, the first byline of all ten [Runway revisions](https://en.magazedia.com/runway-fictional-magazine/history) aligned within 0.01 CSS pixels of the avatar midpoint at widths of 320, 390 and 1440 pixels. All ten bylines wrapped at 320 pixels. The current revision opened its comparison.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401. The running digest and revision matched, with UID 1654, zero restarts and no logged failures during verification.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T181915Z-b7aaee24fb9a` and `latest` | `sha256:372913889cefad27661baead58b9fd3e7dc5ac9a20aea573a21cf3af95f948e3` |
| Previous release | `rollback-before-release-20261219T181915Z-b7aaee24fb9a` | `sha256:44e96fa6f02df2ee8400724c79ab013816becf22799942ce2ad14211039580b2` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T181915Z-b7aaee24fb9a'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:44e96fa6f02df2ee8400724c79ab013816becf22799942ce2ad14211039580b2'
```
