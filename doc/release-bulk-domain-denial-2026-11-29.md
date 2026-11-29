# Bulk trusted-domain denial release, 2026-11-29

Production started serving commit `caa969035795` at 4:52 p.m. CST (22:52 UTC) as `release-20261129T225047Z-caa969035795`. The **Deny selected** button records a denial for each checked proposal that is still pending and reports the number denied. The release uses the existing SQLite schema.

| Image | Tag | Digest |
| --- | --- | --- |
| Release | `release-20261129T225047Z-caa969035795` and `latest` | `sha256:a8f23a17f5e98803f77bd903ec8480fdfb423320b3dc5cad1f44c3ca95506e5f` |
| Previous release | `rollback-before-release-20261129T225047Z-caa969035795` | `sha256:bd264afd5653d6edd626ebdbcbec68f0aaee931c81d96d235a01edbbe768ac70` |

All 497 Release tests and the localization check passed. A disposable application instance verified selected denial, confirmation, empty and stale selections, and antiforgery validation. The signed-in production page displayed both buttons and prompted for a selection on an empty submission. The queue showed 117 pending proposals with audit notes. Public HTTPS probes passed on all four sites, all 22 wiki help pages were Current, and the container ran as UID 1654 with zero restarts.

The previous image is pinned on the host and in GHCR. To restore it, run:

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T225047Z-caa969035795'
```

Verify the running image, then point GHCR `latest` to the restored digest.
