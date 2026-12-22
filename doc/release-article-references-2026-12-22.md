# Stored article references release

Production started `46f611c03639f61d6d16298cf0fb99c891491c82` at 22:40:57 UTC on December 22, 2026. `/links` and `/uses` now read [stored references](article-references.md) instead of searching all article text, and the one-at-a-time limit on them is gone.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261222T223342Z-46f611c03639` and `latest` | `sha256:ba90b37dc885385bc1ef85f9c228e733537229be88ca07ebefcbd06a344b6eb4` |
| Previous image (HEAD support) | `rollback-before-release-20261222T223342Z-46f611c03639` on the host and GHCR | `sha256:aa889397b1ec86796463f08d60d8ad1855dc42a313ce63a1d6f5084b699e3430` |

## Steps and checks

- **Schema:** `AddArticleReferences.sql` applied through the maintenance runner; integrity, foreign keys and verification passed. Backup: `/opt/wiki/data/.db-backups/app.db-20261222T223351Z-8c0h6e9k.db`.
- **Fill:** 66,490 current pages and 91,336 rows in one minute on one CPU, with the site serving.
- **Comparison before the switch:** all 36,905 links found by the old text rule were stored, with none missing or extra. All 21,049 title logos were stored. Of 32,841 `file:` names in article text, 7 were not: prose, a code example, addresses inside citations, and the GRØSS cover below. The old page did not count those either.
- **After the switch:** a second fill found nothing to add or remove. The main sites and login page answered, with zero restarts and no failures in the log. Twelve simultaneous requests for the heaviest list (the Vogue logo, 5,000 pages) all succeeded.
- **Development:** table and fill applied to `data/app.db` the same day.

## Known issue, not caused by this release

`/grøss-vol-1` shows a missing cover. The carousel turns `cover-of-grøss-vol-1` into `cover-of-grss-vol-1`, which does not match the file's address. Fixed in code by `SlugHelper.NormalizeReference`, which keeps letters of every script in image and page references. After deploying that fix, rerun `backfill-references --apply` once to correct the stored row.

## Rollback

Leave the table in place. After moving forward again, rerun the backfill.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T223342Z-46f611c03639'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:aa889397b1ec86796463f08d60d8ad1855dc42a313ce63a1d6f5084b699e3430'
```
