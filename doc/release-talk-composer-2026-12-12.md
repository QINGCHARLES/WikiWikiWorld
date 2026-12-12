# Article Talk composer, December 12, 2026

Production started commit `75ae2080d460d394338f6ff30f5e8583a6853a39` at 21:13:08 UTC (3:13 p.m. CST). New topics open in a centered sheet on desktop and fill the phone screen. Replies open inline below the selected post. Both editors offer Markdown controls and a preview rendered by the same pipeline as published posts. Switching reply targets keeps separate drafts in memory until navigation or reload.

No database or host configuration changes were required.

## Verification

The clean Release build produced zero warnings and errors. All 604 tests passed. The JavaScript syntax check passed and the localization check found no missing or empty entries in English, Arabic or Japanese.

On a disposable development database, Chrome exercised sign-in, Markdown preview, topic creation, replies, nested replies and persistence after reload using the release commit. Topic creation and replies also worked with JavaScript disabled. Mobile checks used simulated viewport dimensions, including a 375-pixel width and a reduced height for the keyboard.

Production verification was read-only. The [Cinefex Talk index](https://en.magazedia.com/cinefex-no-19-november-1984/talk) and [existing thread](https://en.magazedia.com/cinefex-no-19-november-1984/talk/missing-page) returned 200, showed sign-in links and kept the editors hidden from anonymous visitors. The thread displayed its opening post and reply. The published composer stylesheet, Talk script and icon sprite matched the commit.

English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. Anonymous downloads API access returned 401 and the development prototype returned 404. All 26 seeded help pages were current. The running digest and revision matched the release, with UID 1654, zero restarts and no failure, critical or unhandled exception entries in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T210957Z-75ae2080d460` and `latest` | `sha256:3bc392f7f1dc79dfcc4ce84366696d40b8375371b33d610431ccf2896d4a4eb3` |
| Previous release | `rollback-before-release-20261212T210957Z-75ae2080d460` | `sha256:9f8b88977696c1d78e5a497c60da36c16d5b1513ce5eb852e2faca76c54f7b83` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T210957Z-75ae2080d460'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:9f8b88977696c1d78e5a497c60da36c16d5b1513ce5eb852e2faca76c54f7b83'
```
