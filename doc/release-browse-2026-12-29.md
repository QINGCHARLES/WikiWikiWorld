# Direct access to magazine issue grids

Production started `01f6485b68010336f2edb624225a5dce1ecd7ee4` at 00:11:56 UTC on 29 December 2026. No schema change was required.

On a current Magazedia publication with one eligible top-level grid, Browse issues jumps to the covers and counts distinct resolved issue destinations. File-only tiles and repeated links do not inflate the count. Named groups have fragment links using their existing labels. Articles with multiple grids keep their previous layout.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Browse issues | `release-20261229T000812Z-01f6485b6801` and `latest` | `sha256:ffa732c3dd60436b8b382b30dd5903a8f979749d3bc40ed3e3d8b0e9147f3a3b` |
| Previous production | `rollback-before-release-20261229T000812Z-01f6485b6801` on the host and GHCR | `sha256:9c38727b8cef02063a822fac20a7e94589cdd01f1531127b86cf5bdfc8d32f29` |

## Verification

- A clean Release build had zero warnings or errors. All 712 tests passed.
- The production revision and digest matched, UID 1654, zero restarts. English and Japanese Magazedia, the selector and English Cinepedia returned 200. The anonymous downloads API returned 401. No startup failure, critical or unhandled exception matches.
- Chrome at 390 px with scripts disabled and at desktop width with keyboard activation verified the link counts for Cinefex (172), Vogue UK (1,219), FRUiTS (50) and The Face (36). No jump appeared on Cinefex № 127. All 17 group labels matched their targets. We opened the 1920s and 2000s groups, followed the Christmas 1929 and April 2001 issue links and returned to the correct fragments.
- An initial script expected a slash before the fragment. After correcting that, a network-idle wait timed out on FRUiTS. The full interaction run used DOM readiness with images blocked. Separate image-enabled mobile loads of all four pages confirmed unchanged destination counts. With images enabled and scripts disabled, Vogue UK’s shortcut was within the first 460 px on mobile. The grid previously started about 14,793 px down. These are layout checks, not reader completion measurements.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T000812Z-01f6485b6801'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:9c38727b8cef02063a822fac20a7e94589cdd01f1531127b86cf5bdfc8d32f29'
```
