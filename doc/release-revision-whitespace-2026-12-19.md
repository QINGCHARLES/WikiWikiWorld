# Trailing whitespace in revision comparisons

Production started `73bd0092019dc4495edb3820a5d85d74632a6ab9` at 18:11:30 UTC on December 19, 2026. Branch `codex/revision-whitespace-release` applies `b36ff03` and `c1035d9` to production revision `da76f51`. The change affects comparison output only. Stored revisions and the database schema are unchanged.

## Verification

- The clean Release build finished with zero warnings and errors. All 677 tests passed.
- On [Runway](https://en.magazedia.com/runway-fictional-magazine/history?fromrevision=13232&torevision=74366), Chrome reached the final passage at 3 / 3. Full reading view showed three changes. Source view retained four, with a single deleted newline in the last passage.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401. The running digest and revision matched, with UID 1654, zero restarts and no logged failures during verification.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T180833Z-73bd0092019d` and `latest` | `sha256:44e96fa6f02df2ee8400724c79ab013816becf22799942ce2ad14211039580b2` |
| Previous release | `rollback-before-release-20261219T180833Z-73bd0092019d` | `sha256:1fd21ccb9a4a58c6dee231786471fdaa43c4af9c31eb491c17357cb06d1ca409` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T180833Z-73bd0092019d'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1fd21ccb9a4a58c6dee231786471fdaa43c4af9c31eb491c17357cb06d1ca409'
```
