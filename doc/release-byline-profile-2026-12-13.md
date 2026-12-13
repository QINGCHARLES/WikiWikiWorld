# Profiles, account navigation and theme settings, December 13, 2026

Production started commit `f9a77ee6a4f140c3870ff669ba6e8054924e3de8` at 23:49:52 UTC (5:49:52 p.m. CST). This release applies main commit `e412cb1` to the previous production revision and its release record. It required no database or host configuration changes.

The Byline profile shows the contributor’s identity, published content and recent edits. The contributions link uses “All my contributions” for the owner and “All contributions” for visitors. The single-column account menu includes Bookmarks and Settings. Admin is visible to authorized users. Only the signed-in owner can change the device theme in Settings. The standalone theme page and both footer links are gone. Existing browser preferences still apply.

## Verification

- The clean Release build produced zero warnings and errors. All 610 .NET tests, 15 autocomplete tests and 14 deployment tests passed. Localization checks found no missing or empty values.
- Chrome on development covered guest, owner and visitor profiles, the account menu, Admin, narrow screens, contributions paging and saving a theme across a reload. Another account’s settings rejected reads and writes. POST requests to the removed URLs returned the generic article lookup page without saving a theme.
- Chrome on production followed [All contributions](https://en.magazedia.com/@MaggieTheBot/contributions) from the [public profile](https://en.magazedia.com/@MaggieTheBot/profile) and back at 375 and 1360 CSS pixels. Both pages fit the viewport.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401. Neither site’s footer linked to theme settings. The old Magazedia theme URLs returned 404 and signed-out visitors to profile settings were redirected to login.
- The running digest and revision matched the release. The container ran as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception entries in startup logs.
- `python scripts/check_wiki_docs.py prod` reported all 26 help pages Current.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T234703Z-f9a77ee6a4f1` and `latest` | `sha256:4f30725b08adaf24a1669fd1e5caa6c867cb7fe202d034d1cd8db18a1d4327f9` |
| Previous release | `rollback-before-release-20261213T234703Z-f9a77ee6a4f1` | `sha256:bdbe540afe6c6e3548d9eccf401ce9854c7418a87396d232a30932a1d3ae7406` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T234703Z-f9a77ee6a4f1'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:bdbe540afe6c6e3548d9eccf401ce9854c7418a87396d232a30932a1d3ae7406'
```
