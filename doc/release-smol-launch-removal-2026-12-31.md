# Smol Launch removed from the home page directory listings

Production started `527ae0439b8306614746be2f02a94ac3aa5cbb55` at 20:17:47 UTC on 31 December 2026. No schema change was required.

Smol Launch declined to list Magazedia, so its link and badge, [added earlier the same day](release-smol-launch-listing-2026-12-31.md), were removed. The pop-up is back to its original ten links. The commit is based on `origin/main` (`e008726`), which contains the previous production commit `498b1f7`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Smol Launch removed | `release-20261231T201300Z-527ae0439b83` and `latest` | `sha256:cca3d2b48b79dc81b318e64e5ec12fbb46de740c0e3d1d3ae8f28a5f2587befa` |
| Previous production | `rollback-before-release-20261231T201300Z-527ae0439b83` on the host and GHCR | `sha256:ef0caa040a859b2e9c43f4a95baa252d7d4f62c038ab1423826bd1df92bef090` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 777 tests passed. No test covers the listings themselves.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- The live home page has the panel with ten links and no mention of Smol Launch. `/?category=music`, `/?downloads=1`, `/about:`, `/category:music`, Japanese Magazedia, the culture selector and English Cinepedia returned 200 without the panel. The anonymous downloads API returned 401. The licensed fonts are linked.
- The live HTML was checked, not the panel's appearance in a browser.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T201300Z-527ae0439b83'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ef0caa040a859b2e9c43f4a95baa252d7d4f62c038ab1423826bd1df92bef090'
```
