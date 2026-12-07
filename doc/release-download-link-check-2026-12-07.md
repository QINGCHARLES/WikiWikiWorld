# Download link-check dates — December 7, 2026

Production moved to `8af53e282800` at 11:41 a.m. CST on December 7 (17:41 UTC), after the schema update below.

- **Two new `DownloadUrls` columns** (`8af53e2`): `DateLinkChecked` is when a link check last asked the host about the
  address, whatever it found. `DateLinkOnline` is when a check last found the file online. Both are nullable UTC dates.
  Both null means never checked, and an online date older than the checked date means the file has gone offline since.
  `CK_DownloadUrls_LinkCheck` stops `DateLinkOnline` being set without a check or later than it
  ([reference](downloads-admin.md#apidownloads)).
- **`POST api/downloads/{id}/link-check`** with `{"Online": true|false}` records a check with the server's time. It
  leaves `DateModified` alone. A `PUT` that changes a record's address clears both dates. Every record the API returns
  now includes both.
- Nothing writes the dates automatically yet. The planned checker (a small VPS calling NitroFlare's `getFileInfo`) will
  use the new call. Until it runs, every record reads "never checked".

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T173940Z-8af53e282800` and `latest` | `sha256:bb1a8cebf5c0b6eed47f5eeb3295e36bcce90006666a3288212b76f26b382206` |
| Previous active image (`07ab9c823766`, video captions) | `rollback-before-release-20261207T173940Z-8af53e282800` (pinned on host and in GHCR) | `sha256:752e484ec17531193e726b2b853f2a63e564af6c19ba26335ece99613d297322` |

## Schema update

Applied at 17:40 UTC with the [maintenance runner](database-maintenance.md), before the new image was deployed, while
`07ab9c823766` was serving. That build does not select the new columns, so it was unaffected.

```bash
/home/deploy/db-maintenance/db-update.sh production /opt/wiki/data/app.db \
  /home/deploy/db-maintenance/download-link-check-20261207/AddDownloadUrlsLinkCheck.sql \
  /home/deploy/db-maintenance/download-link-check-20261207/VerifyDownloadUrlsLinkCheck.sql \
  /home/deploy/db-maintenance/download-link-check-20261207/CheckDownloadUrlsLinkCheckBefore.sql
```

- The staged scripts matched the repository by SHA-256, and the host runner matched `deploy/`.
- The backup is `/opt/wiki/data/.db-backups/app.db-20261207T174034Z-e50tpo8i.db`. The precheck, integrity, foreign-key
  and verification checks passed.
- The change is additive: a rollback to the previous image needs no schema change, and that image ignores the columns.

## Verification

- **Before deploying:**
  - The Release build was made in a clean worktree of the release commit and had no warnings, and all 504 tests passed.
  - `python scripts/localization.py check` reported nothing missing. The 15 unused Arabic and Japanese entries came with
    the previous release; this one adds no strings.
- **Development:**
  - The runner applied the change to a copy of the development database and then to the database itself. A second run
    was refused by the precheck, and a fresh `Create.sql` database passed the same verification with identical
    columns.
  - The constraint refused an online date with no check and one later than the check. It accepted equal dates and an
    earlier online date, including fractions of a second written with different numbers of digits.
  - Through the API on record 3:
    - Both dates started null.
    - `Online: true` set both to the same time without changing `DateModified`.
    - `Online: false` moved only `DateLinkChecked`.
    - A body without `Online` got 400, and an unknown id got 404.
    - A `PUT` with the same address kept both dates, and one with a new address cleared them. The address was then
      restored.
- **Production:**
  - The container ran as UID 1654 with zero restarts and no error lines at startup.
  - These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector,
    English Cinepedia, `/stern`, `file:w-logo`, `gq-style-usa-summer-2017` and `cinefex-no-1-march-1980`. The download
    box still carries the `Download` click event.
  - `api/downloads` and the new `link-check` call returned 401 without a token.
  - `python scripts/check_wiki_docs.py prod` reported 23 of 25 pages Current. `wiki:source` and `wiki:video` were Behind
    because of uncommitted seed changes from other work, not this release.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount, and the new columns
can stay.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T173940Z-8af53e282800'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:752e484ec17531193e726b2b853f2a63e564af6c19ba26335ece99613d297322
```
