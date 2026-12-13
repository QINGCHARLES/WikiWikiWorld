# What uses this file, December 13, 2026

Production started commit `4140715657687c085094fcb40e759ec734e061c2` at 16:59:58 UTC (10:59:58 a.m. CST). The release applies the file usage change from `1a06b86` to the Carbon production revision. It adds the **What uses this file** page at `/file:{slug}/uses` and its menu item on File articles. The development prototypes on `main` stayed out of this release. No database or host configuration change was required.

## Verification

- The clean Release build had zero warnings and errors. All 626 application tests passed.
- [032c Logo](https://en.magazedia.com/file:032c-logo/uses) listed 49 articles, all as title logos, and [the GQ Style header](https://en.magazedia.com/file:header-for-gq-style-usa-summer-2017/uses) listed Fruits as an image and GQ Style (USA) - Summer 2017 as a header image. Both match the development check against a direct database scan.
- The page carries `noindex`. The unprefixed `/032c-logo/uses` redirected 301 to the `file:` address, and a non-File article (`/032c/uses`) returned 404. The File article's menu links to its uses page with `rel="nofollow"`; a non-File article has no such link.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The downloads API returned 401 to anonymous requests.
- The container ran the expected revision and image digest as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception log entries.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T165703Z-414071565768` and `latest` | `sha256:c58ea9826844b4d55df0af9bdffaf938828b34b4e4ea26c6c130fe9e33f5bf1f` |
| Previous release | `rollback-before-release-20261213T165703Z-414071565768` | `sha256:76c3889c79ba782c2d7e4a7fb2ddd47a480689b0d1a97f78e935196d9be5a3ad` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T165703Z-414071565768'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:76c3889c79ba782c2d7e4a7fb2ddd47a480689b0d1a97f78e935196d9be5a3ad'
```
