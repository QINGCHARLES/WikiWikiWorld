# Magazedia home page contrast, December 13, 2026

Production started commit `967800dda355b035dd71e872b545d0f66d10c114` at 23:29:14 UTC (5:29:14 p.m. CST). This release applies main commit `573b9c1` to the previous production revision and its release record. Only `css/pages/home.css` changed in the application. No schema or host configuration changes were required.

## Verification

- The clean Release build produced zero warnings and errors. All 630 application tests and 14 deployment tests passed.
- Chrome measured the computed text and background colors on the [live home page](https://en.magazedia.com/) at 375 and 1360 CSS pixels. The publication and issue counts appeared after the startup refresh. The subtitle and both labels improved from 4.48:1 to 4.83:1 on white, exceeding the [WCAG AA minimum](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html) of 4.5:1. The numbers retained 11.28:1.
- Carbon retained 13.21:1 for the subtitle and 9.22:1 for both labels. The checks covered System with both device appearances and explicit Light and Dark with the opposite device appearance. These were direct measurements in Chrome. PageSpeed Insights was not rerun.
- The [served stylesheet](https://en.magazedia.com/css/pages/home.4rlrjsku3z.css) matched the release archive byte for byte. English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The anonymous downloads request returned 401.
- The running revision and digest matched the release. The container ran as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception lines in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T232620Z-967800dda355` and `latest` | `sha256:bdbe540afe6c6e3548d9eccf401ce9854c7418a87396d232a30932a1d3ae7406` |
| Previous release | `rollback-before-release-20261213T232620Z-967800dda355` | `sha256:c3b323d9ecc71f5a4a737551d4e2943a55b58b83264d9103b777760525903b7d` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T232620Z-967800dda355'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c3b323d9ecc71f5a4a737551d4e2943a55b58b83264d9103b777760525903b7d'
```
