# Single quotes in issue searches

Production started `8643eba6dbaef320052b9deeb8b567f553837a0c` at 20:47:05 UTC on 28 December 2026. No schema change was required.

The issue subject scorer and snippet lookup now treat straight and curly single quotes alike while returning text with its original punctuation. This change operates on visible prose in memory. It adds no SQL queries. The generic SQL search remains literal.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Search | `release-20261228T204230Z-8643eba6dbae` and `latest` | `sha256:611d2d58b957fdb35888e5255b03775cdf2b2ef0f637c5d00a46c10b4ffe8b8e` |
| Previous production | `rollback-before-release-20261228T204230Z-8643eba6dbae` on the host and GHCR | `sha256:b086ad9cc3f9cc2b041d6917a830707792d39f82b33f701796075947b8c55f53` |

## Verification

- Clean Release build with zero warnings and errors. All 708 tests passed, including three new quote cases on SQLite and in download search.
- The running revision and digest matched. UID 1654, zero restarts. The first HTTP request during startup was refused. After startup, English and Japanese Magazedia, the selector and English Cinepedia returned 200. The anonymous downloads API returned 401.
- The 11 existing public queries kept all 14 targets in the first three positions on both surfaces. For ten additional Cinefex issues, the film and headline searches improved from 16/20 to 20/20 at rank one on both surfaces. A synthetic nonsense query returned no results.
- The change recovered “Cinefex Pan’s Labyrinth” and “Cinefex Behind the Lines of ‘Enemy Mine’”. Two separate editorial revisions, 171032 and 171037, added the published headlines to the summaries for issues 37 and 145. These recovered “Cinefex On the Fly — The Making of a Sequel” and “Cinefex Q&A: Andrew Whitehurst” before deployment. Container rollback leaves those edits intact.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T204230Z-8643eba6dbae'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b086ad9cc3f9cc2b041d6917a830707792d39f82b33f701796075947b8c55f53'
```
