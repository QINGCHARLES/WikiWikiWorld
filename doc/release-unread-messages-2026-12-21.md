# Unread conversations in the account menu

Production started `3ac0cac8afba3d181fec9fc7aef737766138328b` at 04:33:32 UTC on December 21, 2026 (December 20 CST). Its only code change since the login resubmit release `45260ff` is `1c452c0`; `3ac0cac` adds that release's record. The account menu shows how many conversations hold a message from someone else that the member has not opened, beside Messages and in the avatar total.

## Schema

`AddPrivateMessageReads.sql` was applied to `/opt/wiki/data/app.db` at 04:29 UTC through `/home/deploy/db-maintenance/db-update.sh production`, with `CheckPrivateMessageReadsBefore.sql` as the precheck and `VerifyPrivateMessageReads.sql` as the verification, before the new container started. The scripts and `run.log` are staged under `/home/deploy/db-maintenance/private-message-reads-20261221T042816Z/`. The runner reported that the SQL applied and that integrity, foreign-key and verification checks passed. Backup: `/opt/wiki/data/.db-backups/app.db-20261221T042901Z-ss_3324u.db`.

`PrivateConversationParticipants` gained the nullable `LastReadMessageId`, with no backfill. The four existing participant rows are null, so each conversation with a message from someone else counts as unread once, until it is opened.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Unread messages | `release-20261221T042855Z-3ac0cac8afba` and `latest` | `sha256:7f24ff21610737b6e92135b7d8f121ab8b4e5faa3f975ed190565066c50e6157` |
| Previous login resubmit image | `rollback-before-release-20261221T042855Z-3ac0cac8afba` on the host and GHCR | `sha256:2c4aeba69fc53ed4a6dec1260552879d44873c1f170b1179ba07094eaebebff0` |

## Verification

- The clean-worktree Release solution build at `3ac0cac` completed with zero warnings and errors. All 692 tests passed, including the private-messaging schema test, which now runs the new scripts after the upgrade path.
- Before the release, on the development database and a local server: a conversation started by DevvyTheBot did not count for its sender; two replies from another account showed 1 beside Messages and in the menu's accessible label; opening the thread cleared it on the same response. The count's query plan uses index seeks only.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector, English Cinepedia and central login discovery. Downloads returned 401 and `/message/new` redirected to login.
- A read-only query on the production database found the new column and one conversation with unread messages for QINGCHARLES on English Magazedia. The signed-in menu itself was not viewed on production, since that needs a password.

## Rollback

The added column is ignored by the previous build, so the schema can stay.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261221T042855Z-3ac0cac8afba'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:2c4aeba69fc53ed4a6dec1260552879d44873c1f170b1179ba07094eaebebff0'
```
