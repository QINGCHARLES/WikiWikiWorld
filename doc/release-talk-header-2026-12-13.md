# Article Talk header, December 13, 2026

Production started commit `0abdc95635a3454443b57ac4bb3bb285062fb220` at 17:11:30 UTC (11:11 a.m. CST). The release applies the same stylesheet change as local commit `8431e8f` on top of the What uses this file release and its deployment record. Development prototypes stayed out of the image. No schema or configuration changes were required.

The Talk index keeps the full article title. The link uses regular weight and a muted color at all widths, with smaller text on narrow layouts. The back chevron aligns with the first line of a wrapped title.

## Verification

- The clean Release build produced zero warnings and errors. All 626 tests passed.
- Chrome verified the live [Cinefex Talk index](https://en.magazedia.com/cinefex-no-19-november-1984/talk) in light and dark modes at widths of 375 and 1280 CSS pixels. The link remained 44 pixels tall. On mobile the chevron moved from 9.66 pixels below the first line’s center to the center. The published stylesheet matched the release commit.
- The existing Cinefex thread, English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads API access returned 401 and the development prototype returned 404. All 26 seeded help pages were current.
- The running revision and digest matched the release, with UID 1654, zero restarts and no failure, critical or unhandled exception lines in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T170818Z-0abdc95635a3` and `latest` | `sha256:6ca93e94759be8924c315dd159a8315ddc1e5085c84657ca5a74a96d37e315c6` |
| Previous release | `rollback-before-release-20261213T170818Z-0abdc95635a3` | `sha256:c58ea9826844b4d55df0af9bdffaf938828b34b4e4ea26c6c130fe9e33f5bf1f` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T170818Z-0abdc95635a3'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c58ea9826844b4d55df0af9bdffaf938828b34b4e4ea26c6c130fe9e33f5bf1f'
```
