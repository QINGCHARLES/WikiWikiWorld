# Article lock API

Production started `12fa277904c9b074bd4f0b6bb81e99f97132ec79` at 07:13:17 UTC on 30 December 2026.

`GET`, `PUT` and `DELETE /api/article/{slug}/lock` show, set and remove an article's lock. The Bot role may now lock and unlock, as Administrators already could. See [article locks in the API](api.md#article-locks) and [locking an article](roles-and-trusted-domains.md#locking-an-article).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261230T070821Z-12fa277904c9` and `latest` | `sha256:281f69a88fa92b295b65534b3884d8452c3adecb1e51f1e3102f78fabb15af6a` |
| Previous | `rollback-before-release-20261230T070821Z-12fa277904c9` | `sha256:e154d19d5cb6d47b8ec3f55afb346824e11b0a5c053a5ced7a493f4968b761d0` |

## Roles

With the owner's approval, `grant-role` was run in the release image for MaggieTheBot and Bot, and exited 0. A `UserRoles` query then listed MaggieTheBot as VIP and Bot, the only Bot on production. DevvyTheBot has no production account.

There was no schema change.

## Verification

- The clean Release build had zero warnings and errors. All 738 tests passed.
- End-to-end checks of the lock page and the lock API passed against the same commit on a throwaway site and database. They covered locking, changing and unlocking as a Bot, refusals for other roles and for missing tokens, and bad requests.
- The container started as UID 1654 with zero restarts. English and Japanese Magazedia, the bare domain, English Cinepedia and a Runway article returned 200. Anonymous requests to the downloads and lock APIs returned 401. The log had no failure, critical or unhandled exception entries.
- With MaggieTheBot's token, `GET` on the lock of `runway-american-magazine` and `runway-international-magazine` returned 200 and showed both unlocked. No lock was set or removed on production.

## Rollback

The previous build has no lock API and lets only Administrators lock and unlock. It still enforces existing locks. MaggieTheBot can keep the Bot role.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T070821Z-12fa277904c9'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e154d19d5cb6d47b8ec3f55afb346824e11b0a5c053a5ced7a493f4968b761d0'
```
