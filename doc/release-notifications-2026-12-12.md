# Talk reply notifications, December 12, 2026

Production started commit `c6f793b0890ac9d93515927a40290bc9458e76a2` at 7:22 p.m. CST on December 12 (01:22:06 UTC on December 13). The release adds a private inbox for replies to topics and posts. The account avatar includes unread notifications. The [notification plan](notifications-plan.md#phase-1-implementation) describes delivery, controls and recipient rules.

The release applies the notification change on top of production revision `44e54bc86eeb13b517a9d96f39f7fe0dbaafca08`. Development samples and unrelated local changes were excluded.

## Database

The maintenance runner applied [AddNotifications.sql](../src/WikiWikiWorld.Data/SqliteScripts/AddNotifications.sql) to `/opt/wiki/data/app.db` at 01:19 UTC on December 13. It ran `CheckNotificationsBefore.sql`, created and validated `/opt/wiki/data/.db-backups/app.db-20261213T011904Z-mv5hcc18.db`, and passed integrity, foreign-key and `VerifyNotifications.sql` checks. The existing topic and two posts remained. The migration generated zero historical notifications.

## Verification

- The clean Release build had zero warnings and errors. All 621 application tests and nine maintenance tests passed. Localization checks found no missing or empty entries. The migration matched the fresh schema on a disposable database. A second fixture preserved an existing thread and both posts.
- Signed-in development checks covered desktop and mobile layouts, keyboard access, read and unread counts, hiding with undo, muting and unmuting. Production checks used anonymous requests only.
- The [inbox](https://en.magazedia.com/@QINGCHARLES/notifications), unread filter and settings returned 302 to sign-in with the requested return paths. The live profile stylesheet and icon sprite matched the release by SHA-256.
- The English and Japanese home pages, language selector, English Cinepedia, Cinefex Talk index and existing thread returned 200. The downloads API returned 401 as expected. The production container ran as UID 1654 with the expected revision, writable data mount, zero restarts and no failure, critical or unhandled error lines.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T011807Z-c6f793b0890a` and `latest` | `sha256:efdd52abce518e9d06fa5d47147170fe9c6bc7219ac7d5f81d7439642c46274a` |
| Previous release | `rollback-before-release-20261213T011807Z-c6f793b0890a` | `sha256:c457335411a3213910f5865ffbc88aa3785394446ccddd1d1a27baf586185e67` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T011807Z-c6f793b0890a'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c457335411a3213910f5865ffbc88aa3785394446ccddd1d1a27baf586185e67'
```

Leave the additive notification schema in place. The previous application ignores it and creates no receipts while it runs. Restoring a database snapshot would discard later writes.
