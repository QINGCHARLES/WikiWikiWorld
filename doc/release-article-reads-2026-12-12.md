# Indexed article reads, December 12, 2026

Production started commit `6564a16301dc` at 12:10 a.m. CST (06:10 UTC). The clean Release build had zero warnings and errors. All 545 tests passed.

## Database

At 06:07 UTC the production maintenance runner backed up `/opt/wiki/data/app.db` to `/opt/wiki/data/.db-backups/app.db-20261212T060746Z-rm6uutd9.db`. It ran `CheckArticleContributorsBefore.sql`, `AddArticleContributors.sql` and `VerifyArticleContributors.sql`. Backup integrity, database integrity, foreign keys and index verification passed. The existing edition and slug index was already present.

## Production verification

A separate read-only container using the release image and its Microsoft.Data.Sqlite provider (SQLite 3.53.4) ran the two EF Core statements captured from a Release article request against the live database. For `vanity-fair-november-1989`, `gq-style-usa-summer-2017` and `playboy`, both queries returned rows and EXPLAIN QUERY PLAN reported the same searches.

- Current article — `SEARCH a USING INDEX IX_ArticleRevisions_SiteId_Culture_UrlSlug_DateCreated (SiteId=? AND Culture=? AND UrlSlug=?)`
- Recent authors — `SEARCH a USING INDEX IX_ArticleRevisions_ArticleContributors (CanonicalArticleId=?)`. SQLite used a temporary B-tree to sort the grouped authors by their most recent contribution.

The three articles, English, Japanese and bare-domain Magazedia, and English Cinepedia returned HTTP 200. The anonymous downloads API returned 401. All 26 seeded help pages were current. The expected revision ran as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T060757Z-6564a16301dc` and `latest` | `sha256:e41d0f64ec0ec50fb3dabf2d3e45e68c23cc27d212547428aa5c628a72d61026` |
| Previous release | `rollback-before-release-20261212T060757Z-6564a16301dc` | `sha256:7051e22ec4d50ba2f08b6c145f1921e1448ba583f6c141f62479f234eb1edf45` |

## Rollback

The previous application supports the additive index. Leave it in place for an application rollback.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T060757Z-6564a16301dc'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7051e22ec4d50ba2f08b6c145f1921e1448ba583f6c141f62479f234eb1edf45'
```
