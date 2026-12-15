# Article editor, upload prompt, culture globe and home grid

Production started commit `6fffe90b8737f184b7c181fd495061971833a604` at 2026-12-15 22:40:14 UTC. The host built the archived UI commits on top of GitHub main. No database or host configuration changes were required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261215T223620Z-6fffe90b8737` and `latest` | `sha256:153547da1a0809d005c8d47806d6e1251ec45e7099d82edbf6ab2ea853fc9f1c` |
| Previous release | `rollback-before-release-20261215T223620Z-6fffe90b8737` | `sha256:8c0ccfad104640e4424583b7a0d5ae89d83e126455c7e8d46fb3266c226dabfc` |

## Verification

- The clean Release build produced zero warnings and errors. All 635 tests passed with the development configuration copied into the test output.
- The container ran as UID 1654 with the expected digest and revision, zero restarts and no failure, critical or unhandled exception entries in the startup logs.
- English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- Chrome confirmed the [032c upload prompt](https://en.magazedia.com/032c-no-1-winter-2000) matched the issue infobox background and shadows in dark mode and retained its issue-specific upload link. The [culture selector](https://en.magazedia.com/CultureSelect) loaded the globe canvas and enabled rotation. Production served the editor stylesheet, 150 ms grid transition and 32% carousel arrow background.
- The live header image help page used an updated GQ Style example. After syncing the repository seed to that edit, `python scripts/check_wiki_docs.py prod` reported all 26 pages current. No live help page was overwritten.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261215T223620Z-6fffe90b8737'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:8c0ccfad104640e4424583b7a0d5ae89d83e126455c7e8d46fb3266c226dabfc'
```
