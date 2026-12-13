# Download icons by file type, December 13, 2026

Production started commit `fd73e6a0be51ec18451e052cf65a2a19e44a5575` at 22:23:52 UTC (4:23:52 p.m. CST). The release applies one commit from main (`b0d9501`) to the previous production release, the contents box and pull quote warnings. Development prototypes stayed out of the image. The database schema and host configuration are unchanged.

The downloads box drew a PDF icon for every file, so the Compute!'s Gazette companion disk zips looked like PDFs. PDF and ZIP files now have their own icons and every other type gets a plain page. The icon is also hidden from screen readers, which already hear the format in the line under the filename.

## Verification

- The clean Release build had zero warnings and errors. All 630 application tests passed. The deployment tests were not run; `deploy/` in the built commit is unchanged from the previous release.
- Before release, temporary ZIP and CBZ boxes on a development article showed the ZIP and plain icons beside an existing PDF box. They were removed.
- On production, Compute!'s Gazette № 1 showed the PDF icon on its issue box and the ZIP icon on its disk box, and the main Compute!'s Gazette article showed the ZIP icon on its index disks box.
- The four home pages and both Gazette articles returned 200. Anonymous access to the downloads API returned 401. The expected revision and image ran as UID 1654 with zero restarts and no failure, critical or unhandled exception lines in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T222114Z-fd73e6a0be51` and `latest` | `sha256:4f75d6c5e9eb172036fe2ee3621f17a172c41390072e09a27aefd9b1594e4674` |
| Previous release | `rollback-before-release-20261213T222114Z-fd73e6a0be51` | `sha256:01e45527390fd131a6f230c9ea5f921debd503c829624b88eff8bce8f67619d4` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T222114Z-fd73e6a0be51'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:01e45527390fd131a6f230c9ea5f921debd503c829624b88eff8bce8f67619d4'
```
