# IndexNow announces only real changes

Production started `ec9d9e2c5d97040dd02c21bd3e2fd4bba395c502` at 23:11:33 UTC on December 25, 2026. New, renamed, deleted and restored pages are announced, as are edits that add a download, complete a stub, or add or remove at least 40 words. A page is announced at most once in 24 hours, and a host at most 1,000 times, of which stubs may use 500. The rest wait their turn. State is kept in `/opt/wiki/data/indexnow-state.json`. No schema or configuration changes were required.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Real changes only | `release-20261225T230823Z-ec9d9e2c5d97` and `latest` | `sha256:1dad7bf0bebbf5e0681f8225bf72b20a14b9c49b7e9350163ab5334dd865faad` |
| Previous | `rollback-before-release-20261225T230823Z-ec9d9e2c5d97` on the host and GHCR | `sha256:ac21c9f7e917f9f5cd11a86701b0f623f497dfd6f093456254ee56d6c282e658` |

## Verification

- The clean Release build had zero warnings and errors. All 693 tests passed.
- The running image and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- English and Japanese Magazedia, the culture selector, English Cinepedia and the English sitemap returned 200. The downloads API returned 401, as expected.
- The first round, at 23:16:39 UTC, followed 94 saves to 71 pages. IndexNow accepted 38 URLs (200): 2 full pages and 36 stubs. The 28 cover file pages and 5 periodical pages with small edits were not announced. The state file was written.
- The daily limits, waiting pages, renames and restart were exercised in development against a stand-in endpoint. The limits had not yet been reached in production.

## Rollback

The previous image ignores `indexnow-state.json`, so the file can stay.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261225T230823Z-ec9d9e2c5d97'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ac21c9f7e917f9f5cd11a86701b0f623f497dfd6f093456254ee56d6c282e658'
```
