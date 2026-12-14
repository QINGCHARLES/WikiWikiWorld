# Canonical contributor profiles, December 14, 2026

Production started commit `835af8cae2075155b3c934f34c8086a3d74537cc` at 16:17:42 UTC (10:17:42 a.m. CST). The bare username now shows the contributor’s profile, including their authored user article. Old profile links redirect permanently. Saving an edit returns to the profile, and History opens the existing wiki revisions. This release required no database or host configuration changes.

## Verification

- The clean Release build had zero warnings and errors. All 628 .NET tests passed after the test build copied the development settings into the test output. All 14 deployment tests, 13 admin article-picker tests and 15 recipient autocomplete tests passed. Localization checks found no missing or empty values.
- Four additional heading-anchor tests failed in the existing browser mock. The script and tests were unchanged from the previous production revision. All four passed in memory with a URL for the location and stubs for window events, element lookup and selector lists. The checked-in mock is unchanged.
- Chrome on a disposable development database saved an edit, displayed the updated profile at the bare username, opened History and followed an older revision. No production profile was edited.
- On production, [the old URL](https://en.magazedia.com/@QINGCHARLES/profile), lowercase spelling and direct user-article URL returned 301 to [the profile](https://en.magazedia.com/@QINGCHARLES). Chrome followed History and Contributions and returned to the profile at 375 and 1360 CSS pixels. An older revision opened on desktop.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401. Edit, Settings and Admin redirected anonymous visitors to login.
- The running digest and revision matched the release. The container ran as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception entries in startup logs. `python scripts/check_wiki_docs.py prod` reported all 26 help pages Current.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261214T161419Z-835af8cae207` and `latest` | `sha256:9446c3b3955776d080f8624263867d025e0d21f8f4684d962279bda28099e2c4` |
| Previous release | `rollback-before-release-20261214T161419Z-835af8cae207` | `sha256:35f4ae84dad4809489cefd238592ae23af0b2c9c4af3753c47d4c31560074610` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261214T161419Z-835af8cae207'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:35f4ae84dad4809489cefd238592ae23af0b2c9c4af3753c47d4c31560074610'
```
