# Measuring issue navigation and preview opens

Production started `c823015a584be6dedcb96dde4fe81db33d171f87` at `2026-12-29T15:50:52.585025379Z`. No schema change was required.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261229T154557Z-c823015a584b` and `latest` | `sha256:1f7e7705db19cc35d9331f57d3f6466760321529171394b116343b6528b008d4` |
| Previous | `rollback-before-release-20261229T154557Z-c823015a584b` | `sha256:1d03494b1e740e8d226615ee12121d976d5fb7e39ee8a1905402eb09d93d3b97` |

## Interpretation

The existing English analytics script sends `Issue navigation` with placement `grid`, `previous` or `next` on link activation. It sends `Issue preview` when the page preview opens. Neither event adds a destination or article text. A click cannot establish arrival, and a preview open cannot establish reading or download.

Start with 30 December UTC as the first full day. Compare each action per 100 views of pages offering that control. Repeat actions count. For the weekly growth measure, restrict to unpaid search entrances on English issue and publication pages and deduplicate qualifying actions by session. Report separate action counts if the analytics data cannot support that join. Keep preview opens separate. Missing history for these events is unknown.

## Verification

The clean Release build had zero warnings and errors. All 724 tests passed. The host build used a 1300m memory limit and a CPU quota of 130000. Registry digests agreed and the container started as UID 1654 with zero restarts.

English and Japanese Magazedia, the bare domain and English Cinepedia returned 200. The anonymous downloads API returned 401. The startup log check found no failure, critical or unhandled exception entries.

Chrome intercepted analytics requests on production. Desktop and mobile each generated three navigation actions and one preview open. Closing the preview and clicking a heading added no actions. The test search phrase stayed out of the payloads. Opt-out and blocked profiles produced no events. This checks the browser side only.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T154557Z-c823015a584b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1d03494b1e740e8d226615ee12121d976d5fb7e39ee8a1905402eb09d93d3b97'
```
