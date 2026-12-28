# Citation downloads for issues and publication pages

Production started `ff424b9e8430143994911145562659bdb2f85a5c` at 23:57:07 UTC on 28 December 2026. No schema change was required.

The Cite disclosure on a current Magazedia publication page offers a web record for the displayed revision. An issue also offers an original magazine record. Both links use the existing citation handler with a revision path. A missing or imprecise version cannot silently fall back to the latest record. Requests without a version still use the current record. Ordinary historical HTML remains non-indexable.

The English production tracker counts a Citation click with kind issue or page. A click indicates a request. It cannot measure successful imports or subsequent references.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Citation exports | `release-20261228T211026Z-ff424b9e8430` and `latest` | `sha256:9c38727b8cef02063a822fac20a7e94589cdd01f1531127b86cf5bdfc8d32f29` |
| Previous production | `rollback-before-release-20261228T211026Z-ff424b9e8430` on the host and GHCR | `sha256:ab80997252f7e37d802e14139a15811c90cf73f1f7b3b3720a9493cc446781a1` |

## Verification

- Clean Release build with zero warnings and errors. All 710 tests passed. Two new SQLite tests cover an intervening edit, unknown timestamp, historical indexing, the current URL, publication-only records and ordinary pages. Arabic and Japanese localization checks reported no missing keys.
- The running revision and digest matched, with UID 1654 and zero restarts. The first connection during startup was refused. After startup, English and Japanese Magazedia, the culture selector and English Cinepedia returned 200. The anonymous downloads API returned 401. Startup logs showed no failure, critical or unhandled exception matches.
- Chrome downloaded both kinds from Cinefex № 127 and Vogue UK (25 December 1929). Cinefex offered only the web record and the formatting guide had no menu. With JavaScript disabled, The Face № 49 (February 2001) offered both working downloads. The captured analytics calls for the five script-enabled downloads each had the expected citation kind. No dashboard events were sent by these tests.
- In production the older Cinefex № 37 revision 202612140624431581483 returned its own permalink. An absent Cinefex timestamp returned 404. The RIS content, filenames and URLs were checked directly. A Zotero desktop import was not tested.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T211026Z-ff424b9e8430'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ab80997252f7e37d802e14139a15811c90cf73f1f7b3b3720a9493cc446781a1'
```
