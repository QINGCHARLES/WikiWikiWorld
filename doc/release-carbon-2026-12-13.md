# Magazedia Carbon dark mode, December 13, 2026

Production started commit `39c0d6a6c0d98a854fb80ed0f3e6f514ca7b2a81` at 16:48:46 UTC (10:48:46 a.m. CST). The release applies the Carbon change from `e64dc060f11d` to the previous production revision and its deployment record. Only the shared layout and the Magazedia stylesheet changed in the application. The separate file usage feature and development prototypes stayed out of this release. No database or host configuration change was required.

## Verification

- The clean Release build had zero warnings and errors. All 626 application tests and 14 deployment tests passed.
- Chrome on production followed a device appearance change in System mode. Explicit Light and Dark each overrode the opposite device setting. Development checks also covered saving the browser preference when signed in and signed out, reloading, and switching themes without JavaScript.
- At 1360 and 390 CSS pixels wide, [home](https://en.magazedia.com/), [Cinefex](https://en.magazedia.com/cinefex), [GQ Style](https://en.magazedia.com/gq-style-usa-summer-2017), [search](https://en.magazedia.com/Search?q=Cinefex) and [theme settings](https://en.magazedia.com/settings/theme:) used the Carbon background and lime footer text, links and icons with no horizontal page overflow. The [fingerprinted stylesheet](https://en.magazedia.com/css/sites/1/carbon.40j5irg011.css) matched the Git release archive byte for byte.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The downloads API returned 401 to anonymous requests. All 26 English help pages were current.
- The container ran the expected revision and image digest as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception log entries.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T064733Z-39c0d6a6c0d9` and `latest` | `sha256:76c3889c79ba782c2d7e4a7fb2ddd47a480689b0d1a97f78e935196d9be5a3ad` |
| Previous release | `rollback-before-release-20261213T064733Z-39c0d6a6c0d9` | `sha256:4286b2fd6c51732f76f0936a4352e1689c600410322876a201f6e9bc59630dfc` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T064733Z-39c0d6a6c0d9'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4286b2fd6c51732f76f0936a4352e1689c600410322876a201f6e9bc59630dfc'
```
