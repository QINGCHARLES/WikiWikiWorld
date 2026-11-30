# Image display sizes release, 2026-11-30

The owner asked to commit and deploy on-demand AVIF display sizes (`cd2c11d`). Uploaded originals are never changed;
the site now makes 640, 1280 and 1920 px AVIF copies beside each revision on first request and offers them through
`srcset`. See the "Image display sizes" bullet in [PROJECT.md](../PROJECT.md).

## Release

- Pre-flight: production ran `release-20261130T025836Z-7807b32d996e`. `git log 7807b32..main` held only `bc2298f`
  (prompts) and `cd2c11d`; no schema scripts, deploy scripts or settings. No database change.
- Tag `release-20261130T075420Z-cd2c11df1c34`, digest
  `sha256:2d2d738ac684fa1aa7c1c1a664b9083ec15ff143037f7480209ccb6c8e88d64c`; `latest` points at it.
- Started through `/home/deploy/update.sh` with that digest at about 07:55Z.

## Verification (production)

- en, ja and ar Magazedia home pages, `playboy-usa-february-2025` and Cinepedia return 200.
- The Linux chiseled image writes AVIF: `330.jpg.w640.avif` (the 6,073,697-byte Playboy cover) returned
  `200 image/avif`, 67,889 bytes; later requests were static. The page's `srcset` lists 640, 1280, 1920 and the
  original at 2250w.
- The host has two cores. A 1280 or 1920 px copy of that 2250 × 2813 JPEG takes longer than the 3 s wait, so its first
  request got the designed no-store 302 to the original; the encode finished in the background and the next request
  returned the copy (1280: 217,684 bytes; 1920: 455,229 bytes).
- About nine hours after the release: container up with zero restarts, 145 copies made by ordinary traffic, no
  leftover `.display-*.tmp` files, and no `fail:`, `crit:` or "Could not make" log lines. Load average 0.08.

## Missing image dimensions repaired (production, 16:37Z)

Five live file revisions had no recorded width or height, so they got no `srcset`. The files were measured; only two
still exist:

| Revision | File | Result |
| --- | --- | --- |
| 7 | current GQ Style (USA) Spring/Summer 2014 cover, `c56c2f34…/7.jpg` | set to 766 × 960 |
| 17 | old `header-for-gq-style-usa-summer-2016` revision, legacy flat file `images/8667180e-ca9c-405c-af07-eae70a626e0c.jpg` | set to 2107 × 998 |
| 1 | current `byte-volume-1-issue-1-september-1975-cover` | no file on live or development (404); left alone |
| 8, 9 | old Playboy February 2025 cover and header revisions | files gone; marked deleted (below) |

- Applied with `db-update.sh production` from `/home/deploy/db-maintenance/image-dimensions-20261130T163659Z`
  (`update.sql`, `precheck.sql`, `verify.sql`; SHA-256 checked against the staged copies, and the host runner matched
  the repository). Tested first on a backup-API copy of the development database, including a refused second run.
- Backup: `/opt/wiki/data/.db-backups/app.db-20261130T163717Z-uedl23df.db`. Integrity, foreign-key and verification
  checks passed.
- The GQ Style cover now renders with an `srcset` in the cover grid and on its file page; its 640 px copy is 40,871 bytes.
- Revision 17's file is still in the pre-migration flat layout, so its revision URL returns 404; the admin
  File migration page would move it. The four revisions with recorded `FileSizeBytes` of 222,564 are a legacy
  placeholder (revision 7's file is 223,029 bytes); not changed.

## Rollback

Pass `ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261130T075420Z-cd2c11df1c34` (sha256:a8cd2e4a…) to
`/home/deploy/update.sh`, then point `latest` at the image that is running. The `*.w{width}.avif` files beside the
uploads are harmless to the old image and can be left or deleted; the new code remakes any that are missing.

## Dead file revisions marked deleted (production, 16:47Z)

At the owner's request, revisions 8 and 9 (non-current; their files no longer exist) were given
`DateDeleted = '2026-11-30 16:47:03.000+00:00'`, so file history no longer shows them as broken thumbnails. The current
revisions of `cover-of-playboy-usa-february-2025` (330, the original from Playboy) and
`header-for-playboy-usa-february-2025` (324) are untouched.

- Applied with `db-update.sh production` from `/home/deploy/db-maintenance/missing-file-revisions-20261130T164733Z`
  (hashes checked). The precheck requires both rows to be non-current and undeleted and both files to keep a current
  revision; it correctly refused the older development copy, where 8 and 9 are still current, and passed on a
  fixture shaped like production.
- Backup: `/opt/wiki/data/.db-backups/app.db-20261130T164733Z-1kidodup.db`. Integrity, foreign-key and verification
  checks passed. Both file pages now list only revisions whose files exist; the issue page returns 200.
- Undo: set `DateDeleted` back to `NULL` for Ids 8 and 9.
- The whole `byte-volume-1-issue-1-september-1975-cover` file article (no file anywhere) was deleted by the owner
  through the site; it now returns 404.
