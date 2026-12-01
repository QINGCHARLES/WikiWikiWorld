# Downloads admin release, 2026-12-01

The owner asked overnight for the whole downloads admin system to be built and deployed: `/Admin/Downloads`,
`/Admin/UploadQueue`, the `{{DownloadsBox}}` fixes and the unique hash index (`3f01e8f`). Behaviour, schema procedure
and development checks: [downloads-admin.md](downloads-admin.md).

## Order

1. **Pre-flight.** Production ran `release-20261201T070807Z-efc842c73b0e` (`sha256:a5056e4d…`), read from the host just
   before deploying. `git log efc842c..main` held three documentation-only commits (`0b69cbb`, `33a688d`, `3d6c54b`)
   and `3f01e8f`; the only ordering requirement was this release's additive index. `origin/main` had nothing newer.
   Tests (504) passed and `scripts/localization.py check` reported nothing missing.
2. **Schema.** `AddDownloadUrlsUniqueActiveHash.sql` with `CheckDownloadUrlsUniqueActiveHashBefore.sql` and
   `VerifyDownloadUrlsUniqueActiveHash.sql`, staged at `/home/deploy/db-maintenance/downloads-unique-hash-20261201T083940Z`
   (SHA-256 checked against the repository; the host runner matched too), applied with `db-update.sh production` at
   08:40:01Z. Precheck (no active duplicates, index absent), integrity, foreign-key and verification checks passed.
   Backup: `/opt/wiki/data/.db-backups/app.db-20261201T084001Z-u5go662s.db`. The running release was unaffected
   (200, no restarts). Tested first on a backup copy of development (duplicate refused, deleted duplicate allowed,
   second run refused) and applied to development the same way.
3. **Deploy.** Tag `release-20261201T084008Z-3f01e8fd780f`, digest
   `sha256:a17c412fa9a4c842523600985c604cc470e8712951ee8f5b95bbcf7993af9dee`; `latest` points at it. The running image
   was tagged `rollback-before-release-20261201T084008Z-3f01e8fd780f` and the release started through
   `/home/deploy/update.sh` with the digest at 08:41:17Z.

## Verification (production)

- The container is running with zero restarts and no `fail:`, `crit:` or exception lines.
- The en, ja and ar Magazedia home pages, Cinepedia, `032c` and `gq-style-usa` return 200.
- `/Admin/Downloads`, `/Admin/Downloads/Edit` and `/Admin/UploadQueue` redirect anonymous visitors to sign-in.
- `gq-style-usa-summer-2017` still shows its download with the same address; `gq-style-usa-summer-2016` still shows the
  Summer 2017 file, because its article cited that hash. At the owner's request the box was removed from
  `gq-style-usa-summer-2016` (as MaggieTheBot, through the API) later that morning; there is no record for the 2016 issue.
- Read-only check of the live database after the release: `CopyrightStatus` and `DownloadUrlStatus` (column `Status`),
  `PublicationUploadQueueStatuses` and `PublicationUploadCopyrightExemptions` (column `Code`) and `DownloadUrlNotes` have
  exactly the names the new code queries, so the admin pages' lookups match the schema.
- Five live articles have placeholder boxes that never matched a record (`{{DownloadsBox Hash=a1b2c3…|Description=…}}`
  and similar made-up hashes): `cinefex-no-1`, `details`, `edge-issue-no-1`, `fruits`, `sneaker-freaker-russia`. They
  showed "Download file not available." before and after; `/Admin/Downloads` now lists them under "Hashes with no
  download" (with the `wiki:downloads` help page's `sha256_hash` example). Left for the owner.
- **Not verified in production:** anything signed in (the pages themselves, saving, the queue). There was no
  administrator sign-in available to the agent. All of it was exercised on development; see
  [downloads-admin.md](downloads-admin.md#verification).

## Rollback

Pass `ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261201T084008Z-3f01e8fd780f` to
`/home/deploy/update.sh`, then point `latest` at the running image. The index can stay: the old build only reads
`DownloadUrls`.
