# Magazedia favicon, December 13, 2026

Production started commit `b7cee1d8650306885ab1bd822bef2001c43324e7` at 18:30:08 UTC (12:30:08 p.m. CST). The release applies the favicon change from `61c257c` on main to the previous production release and its deployment record. Development prototypes stayed out of the image. The database schema and host configuration are unchanged.

Magazedia uses the lime cover M on its language editions and culture selector. The pages link to fingerprinted SVG, ICO and 180 × 180 Apple touch assets. Clients requesting `/favicon.ico` directly get the Magazedia ICO with 16, 32 and 48 pixel images. Other sites keep the shared icon.

## Verification

- The clean Release build had zero warnings and errors. All 630 application tests and 14 deployment tests passed.
- With a disposable SQLite database, the English, Japanese and bare Magazedia hosts served the new ICO and all three links. English Cinepedia kept its original ICO and had no Magazedia icon links. The same checks passed in production.
- Chrome decoded the live icons at 16 px on the [English homepage](https://en.magazedia.com/) in light mode and [GQ](https://en.magazedia.com/gq) in dark mode. The files matched the approved artwork after normalizing SVG line endings. Each fingerprinted URL returned 200 with the expected media type and a one-year immutable cache policy.
- The four home pages returned 200. Anonymous access to the downloads API returned 401. The expected revision and image ran as UID 1654 with writable data and certificate mounts, zero restarts and no failure, critical or unhandled exception lines in startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T182652Z-b7cee1d86503` and `latest` | `sha256:123bf74f628b0a3270671cfe11e2ec357a6ef25a07f935ea7ee3d15bc681c382` |
| Previous release | `rollback-before-release-20261213T182652Z-b7cee1d86503` | `sha256:e519e05d5842573a147faf927097d12588637e714bef841036e99a8fb8901ae3` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T182652Z-b7cee1d86503'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e519e05d5842573a147faf927097d12588637e714bef841036e99a8fb8901ae3'
```
