# Article locks

Production started `e71e20224cba66ab3f8eaf68a394cce6986e7edb` at 22:04:40 UTC on 29 December 2026.

Administrators can limit editing of an article to chosen roles at `/{slug}/lock`. See [Locking an article](roles-and-trusted-domains.md#locking-an-article).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261229T220015Z-e71e20224cba` and `latest` | `sha256:5d6393b165d8e8aa12a598e8c5d3dc38b12758f1efa6042147a8761ab5011ec2` |
| Previous | `rollback-before-release-20261229T220015Z-e71e20224cba` | `sha256:1f7e7705db19cc35d9331f57d3f6466760321529171394b116343b6528b008d4` |

## Schema

`AddArticleLocks.sql` was applied to `/opt/wiki/data/app.db` through the maintenance runner before the container was replaced. The precheck, integrity, foreign key and verification checks passed. The backup is `/opt/wiki/data/.db-backups/app.db-20261229T215854Z-xi9mthpl.db`. The change adds one empty table and its index.

## Verification

- The clean Release build had zero warnings and errors. All 724 tests passed.
- All 38 steps of an end-to-end check passed against the same commit on a throwaway site and database: locking, unlocking, and refused edits, moves, reverts, deletes and file uploads through the site and the API. This check was not repeated on production.
- The container started as UID 1654 with zero restarts. English and Japanese Magazedia, the bare domain and English Cinepedia returned 200. The anonymous downloads API returned 401. The startup log check found no failure, critical or unhandled exception entries.
- On production, an anonymous request for a lock page was redirected to sign in.

## Rollback

The previous build ignores the table, so rolling back stops enforcing locks but keeps them.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T220015Z-e71e20224cba'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1f7e7705db19cc35d9331f57d3f6466760321529171394b116343b6528b008d4'
```
