# VIP-only Talk topics

Production started `f2490372667f7bdf7f1b9633ae4a5b4240beccd0` at 01:02:19 UTC on December 21, 2026 (December 20 CST). It is one commit on top of `3e559a6`, the DM Chat documentation commit; the image it replaced was built from `152c502`. The uncommitted `ExpectedRevisionId` API edits in the development checkout are not part of it.

## Schema

`AddVipTalk.sql` was applied to `/opt/wiki/data/app.db` at 00:56 UTC through `/home/deploy/db-maintenance/db-update.sh production`, with `CheckVipTalkBefore.sql` as the precheck and `VerifyVipTalk.sql` as the verification. The runner reported that the SQL applied and that integrity, foreign-key and verification checks passed. Backup: `/opt/wiki/data/.db-backups/app.db-20261221T005657Z-u3hszwxi.db`.

Before the change, the live roles ran `…2a01` to `…2a06`, with Catalogue Viewer at `…2a05` and Catalogue Editor at `…2a06` from `AddCentralSignIn.sql`. The new VIP role is `3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a07`. `ArticleTalkSubjects` gained the nullable `DateRestricted` and `RestrictedByUserId`. No topic was restricted and no one held VIP at release. On 2026-12-21 at 06:09 UTC, with the owner's approval, `grant-role` was run in the release image (by digest) for MaggieTheBot, QINGCHARLES and Magzilla; each exited 0, and the `UserRoles` query then listed exactly those three VIP holders.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| VIP Talk | `release-20261221T005659Z-f2490372667f` and `latest` | `sha256:4e65f524c88ee6be0dd05a0ad08259abe8c23bb31bcaab8bbf88517084b001f1` |
| Previous Chat image | `rollback-before-release-20261221T005659Z-f2490372667f` on the host and GHCR | `sha256:551f79440206f1a6da1ad5001a68eff36f8da0e98407513dc3b4f417ca8d42bc` |

## Verification

- The clean-worktree Release solution build at `f249037` completed with zero warnings and errors. All 692 tests passed.
- Before the release, the scripts ran on a disposable copy of the development database in production order (central sign-in, then VIP). A local browser check of the rebased build covered: the signed-out 404 for a VIP thread, the topic list and Talk tab count without it, and the VIP badge and composer box for an administrator. It also covered the messages inbox and new-message page.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector, English Cinepedia, central login discovery and the Cinefex No. 19 Talk page. Downloads returned 401. The Magazedia Log In link reached the wikiwikiworld.org password form.
- No VIP-only topic exists yet, so a signed-out 404 was not checked on production.

## Rollback

The added columns and role are ignored by the previous build, so the schema can stay.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261221T005659Z-f2490372667f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:551f79440206f1a6da1ad5001a68eff36f8da0e98407513dc3b4f417ca8d42bc'
```
