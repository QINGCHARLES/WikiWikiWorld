# Download records API — December 5, 2026

Production moved to `e89f5f17212e` at 5:19 p.m. CST on December 5 (23:19 UTC). The release adds `api/downloads`. It
lists, gets, creates, updates, deletes and restores download records, with the admin pages' rules and the
`ManageDownloads` permission ([reference](downloads-admin.md#apidownloads)). A record's hash still never changes: a
re-hashed file gets a new record. There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261205T231833Z-e89f5f17212e` and `latest` | `sha256:3dd7bc916481dc4af921d0d7b7587dbc95b2f628277a853981d4ddfec643441b` |
| Previous active image (`b0afa598025c`, File page redesign and download nofollow) | `rollback-before-release-20261205T231833Z-e89f5f17212e` (pinned on host and in GHCR) | `sha256:aae9f24db6f9b0ec60ac266a9f9642444170dfb5f1aefccc98a487f91d4a7a65` |

## Outage: full disk, about 30 seconds

Pulling the new image left the host's root filesystem at 100%, with 62 MB free. The new container could not open
SQLite (`SQLite Error 10: 'disk I/O error'`) and restarted eight times.

- **Down** from 23:19:33 to 23:20:05 UTC, when the container started cleanly on its own.
- **Cause:** 165 Docker images (26 GB, 23 GB reclaimable) had built up from earlier releases and rollback pins.
- **Fix:** with the owner's approval, `docker image prune -f` removed the dangling (untagged) images and reclaimed
  about 2 GB. The disk is now at 85%, with 5.6 GB free. Every tagged release and rollback image was kept.
- **Data:** the database files were not touched, and pages render again.
- **Before the next release:** check free space, because each release adds an image of about 524 MB. Removing old
  tagged images from the host (they stay in GHCR) needs the owner's decision first.

## Verification

- The Release build was made in a clean worktree of the release commit. All 500 tests passed, and
  `python scripts/localization.py check` reported nothing missing, empty or unused.
- On development (port 7127), DevvyTheBot moved `gq-style-usa-summer-2017` to a re-hashed copy through the API.
  - It created record 3 for `c25b2575…bccbe` (43,901,650 bytes) and changed the article's box with
    `PUT api/article/gq-style-usa-summer-2017`.
  - It deleted record 2 (`c3b3ac9d…d305`). The page then showed the new hash and "42 MB".
  - A `PUT` with a different hash was refused with 400, and a call without a token got 401.
- In production the container runs as UID 1654. The Magazedia home page and `gq-style-usa-summer-2017` returned
  HTTP 200 after the recovery.

## Production use: GQ Style (USA) Summer 2017

The owner's local copy of the issue was 43,901,650 bytes with SHA-256
`c25b2575753ad1393b74e9078e050d73bdc6e427d30f206524ecbb0fde2bccbe`. The record the page offered was `c3b3ac9d…d305`, at
48,215,851 bytes. At 23:41 UTC, QINGCHARLES moved the page to the local copy through the API.

- Created record 3 with the new hash and size. It copied the rest of record 2, including the placeholder address
  `https://example.com`, which replaced the hijacked ausfile.com link.
- Changed the box on `gq-style-usa-summer-2017` to the new hash, as a new article revision.
- Deleted record 2.

The live page shows the new hash, "PDF · 42 MB", "Provided by @QINGCHARLES", and a `nofollow` button.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261205T231833Z-e89f5f17212e'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:aae9f24db6f9b0ec60ac266a9f9642444170dfb5f1aefccc98a487f91d4a7a65
```
