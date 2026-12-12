# Article discussions and relative timestamps, December 12, 2026

Production started commit `d3bde3982a3c52f281429ff8a6afae275fd3af40` at 20:04:42 UTC (2:04 p.m. CST). The clean Release build reported zero warnings and errors. All 604 tests passed. The localization check found no missing or empty entries in English, Arabic or Japanese.

The article Talk index and threads now support pinned topics, unanswered filtering and compact timestamps. Moderators and administrators can pin and unpin topics. Articles, revision history and profiles use shared localization patterns for conversational timestamps.

## Database

At 20:01 UTC the production maintenance runner backed up `/opt/wiki/data/app.db` to `/opt/wiki/data/.db-backups/app.db-20261212T200150Z-3x5bt8xk.db`. It ran `CheckTalkPinsBefore.sql`, `AddTalkPins.sql` and `VerifyTalkPins.sql` from `src/WikiWikiWorld.Data/SqliteScripts`. The backup, schema, integrity and foreign-key checks passed. The existing topic and both posts were present before and after the migration.

## Verification

The running image matched the published digest and revision, with UID 1654, zero restarts and no failure, critical or unhandled exception log entries during verification.

English, Japanese and bare-domain Magazedia and English Cinepedia returned HTTP 200. Anonymous downloads API access returned 401. The development prototype returned 404.

The [Cinefex discussion](https://en.magazedia.com/cinefex-no-19-november-1984/talk) listed the existing topic with one reply. The thread rendered the opening post and reply, offered sign-in and hid moderation controls from anonymous visitors. The unanswered filter showed that every topic had a reply. The New Yorker article, history and empty discussion rendered successfully. The discussion illustration, stylesheet, pin symbol and composer script were available.

Topic creation, nested replies and pin changes were tested on disposable development data with JavaScript enabled and disabled. Production verification was read-only.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T200056Z-d3bde3982a3c` and `latest` | `sha256:b539dd55f5a160379431e4d72431185c6096da3180be7b81585a39840859b8de` |
| Previous release | `rollback-before-release-20261212T200056Z-d3bde3982a3c` | `sha256:974ba5ab3f2ff02266b2d4dc0a0221b4409d1a22929bd9752f79ac48882c781e` |

## Rollback

The previous application can run with the nullable columns in place. Leave them intact to retain any new pins and subsequent discussion activity.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T200056Z-d3bde3982a3c'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:974ba5ab3f2ff02266b2d4dc0a0221b4409d1a22929bd9752f79ac48882c781e'
```
