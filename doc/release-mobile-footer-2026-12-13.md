# Magazedia mobile footer, December 13, 2026

Production started commit `551361f02d0973a5881743ba085c5c0d084b08ad` at 17:24:41 UTC (11:24:41 a.m. CST). The release applies the same Magazedia stylesheet as `d7b7054` on main. It builds on the Talk header release and its deployment record. No schema or host configuration changes were required.

On touch screens that support scroll timelines, the document background matches the footer over the final gutter of the page. This gives Safari a charcoal background to show below the light mode footer. Scrolling back up restores the page color. The footer keeps its green text and original spacing.

## Verification

- The clean Release build had zero warnings and errors. All 626 application tests and 14 deployment tests passed.
- WebKit and Chrome checked the live [theme settings](https://en.magazedia.com/settings/theme:), [home page](https://en.magazedia.com/), [GQ Style issue](https://en.magazedia.com/gq-style-usa-summer-2017) and [search results](https://en.magazedia.com/Search?q=Cinefex) at 375 CSS pixels wide and the login page in landscape at 812 pixels wide. The canvas matched the footer at the bottom and the page above it. The checks covered light, dark and system preferences, unchanged layout and text color, and horizontal overflow.
- Desktop styling stayed unchanged and Cinepedia did not load the override. The [production stylesheet](https://en.magazedia.com/css/sites/1/layout/footer.vhynr7bs33.css) matched the release archive byte for byte. Browser emulation cannot confirm how the native toolbar appears on a physical iPhone 13 mini.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The anonymous downloads request returned 401. All 26 seeded help pages were current.
- The production revision and image digest matched the release. The container ran as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception lines in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T172133Z-551361f02d09` and `latest` | `sha256:99d94bbda06b7143eaa70a3c1c5b88660f04da807da519a5181a138f556cd3b9` |
| Previous release | `rollback-before-release-20261213T172133Z-551361f02d09` | `sha256:6ca93e94759be8924c315dd159a8315ddc1e5085c84657ca5a74a96d37e315c6` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T172133Z-551361f02d09'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:6ca93e94759be8924c315dd159a8315ddc1e5085c84657ca5a74a96d37e315c6'
```
