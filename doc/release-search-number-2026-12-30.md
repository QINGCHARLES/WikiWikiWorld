# Numbered issues in download search

Commit `c33a05c8cffe601112cedfd47912a1c419e23453` started at 08:19:52 UTC on 30 December 2026. No schema changes.

An exact publication and issue number now leads the download suggestions and the downloads view. Other title matches retain their date order. The three title forms used for database lookups also serve the download catalogue. A date or subtitle can follow the number. A longer number does not qualify for priority.

| Image | Tag in ghcr.io/qingcharles/wikiwikiworld | Digest |
| --- | --- | --- |
| Release | `release-20261230T081558Z-c33a05c8cffe` and `latest` | `sha256:a7438bb213605ea595caa901d74917a88b1d9e7f7821ae87c7bd4ab88a5acbcf` |
| Previous | `rollback-before-release-20261230T081558Z-c33a05c8cffe` | `sha256:281f69a88fa92b295b65534b3884d8452c3adecb1e51f1e3102f78fabb15af6a` |

## Verification

- All three new cases failed before the change. The clean Release build had zero warnings and errors. All 741 tests passed after rebuilding with the development configuration copied into the test worktree.
- The previous image lacked the licensed Lyon files. The new image includes the ten unchanged web fonts from the earlier footer release `d4531b94e5cb`. All ten URLs returned 200. The English Magazedia home page references the licensed files and English Cinepedia does not. Rolling back will also restore the previous fallback typography.
- The container ran as UID 1654 with zero restarts and no failure, critical or unhandled exception markers. The English and Japanese Magazedia home pages, language selector and English Cinepedia returned 200. Anonymous access to the downloads API returned 401.
- On production, `1984 #10`, `1994 #11`, `1994 #29`, `1994 No. 29`, `1994 29` and `1994 № 29` each returned the requested issue first in suggestions, the downloads view and full search. The previous 11 original and 20 additional full searches retained their top three URLs. Bare years and publisher names are outside this ranking change.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T081558Z-c33a05c8cffe'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:281f69a88fa92b295b65534b3884d8452c3adecb1e51f1e3102f78fabb15af6a'
```
