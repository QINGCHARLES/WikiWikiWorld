# Striped wordmark and header M, December 9, 2026

Production started commit `63a9ec8d0bbf` at 2:53 p.m. CST on December 9 (20:53 UTC).
The release uses the existing database schema.

- The Magazedia home page title is now the striped isometric MAGAZEDIA wordmark
  (`wwwroot/images/magazedia-wordmark.svg`). It is an image inside the same `h1`, with the site name as its alt text.
  Other sites keep their text title.
- The header logo is the M from the same wordmark. It is shown upright on Magazedia: the new site override
  `wwwroot/css/sites/1/layout/header.css` drops the −15° tilt that the other sites' logos keep.
- The header logo is a data file, not part of the image. Right after the container swap, `/opt/wiki/data/sitefiles/1/logo.svg` was
  replaced with the new M (1,929 bytes, SHA-256 `ade1689a…`), written as UID 1654 by a throwaway
  `python:3.14-slim` container with networking off. The previous green M (1,007 bytes, SHA-256 `73e787ea…`) is kept at
  `/home/deploy/logo-backups/logo-before-release-20261209T205054Z-63a9ec8d0bbf.svg`.
- The artwork is generated geometry, not a trace: `.local/logo-work/magazedia-wordmark/make_wordmark.py` and
  `make_m.py` (Git-ignored, need `shapely`) rebuild both files.
- Built on the production host by the procedure in [Deploying a release](deploying.md).

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T205054Z-63a9ec8d0bbf` and `latest` | `sha256:8a958c5de9922fb827b59dfb29f1bb943e94aad8b7330d57cfa9952e34b6bacf` |
| Previous release (`40f7d5237732`, cover grids stay open) | `rollback-before-release-20261209T205054Z-63a9ec8d0bbf` (pinned on host and in GHCR) | `sha256:cf5cc7496e3413856c133a0107a173e96cefef34764be0b160445c21ea5b453b` |

## Verification

- **Before deploying:** the Release build of a clean worktree of the commit had no warnings, and all 518 tests passed.
  On development the wordmark showed at 576 × 108 px on desktop and 338 × 64 px on a 375 px phone, and Cinepedia kept
  its text title.
- **Production:**
  - The container runs `8a958c5d` as UID 1654, labeled with revision `63a9ec8d0bbf`, with zero restarts. There were no
    `fail:`, `crit:` or unhandled-exception lines.
  - These returned 200: the English, Japanese and bare-domain Magazedia home pages, English Cinepedia,
    `/images/magazedia-wordmark.svg` and `/sitefiles/1/logo.svg`. `api/downloads` returned 401 without a token.
  - The English home page serves the wordmark image in its `h1` and loads `css/sites/1/layout/header.css`; Cinepedia's
    home page still has its text `h1`. The served `logo.svg` matches the new file byte for byte. In a browser the
    header M stands upright above the wordmark.
- **Caching:** `/sitefiles/1/logo.svg` is served with `Cache-Control: public, max-age=2592000` at an unversioned URL,
  so returning visitors may see the old green M, now untilted, for up to 30 days unless they reload.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T205054Z-63a9ec8d0bbf'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:cf5cc7496e3413856c133a0107a173e96cefef34764be0b160445c21ea5b453b'
ssh magazedia "docker run -i --rm --network none --user 1654:1654 -v /opt/wiki/data/sitefiles/1:/d python:3.14-slim sh -c 'cat > /d/logo.svg.new && mv /d/logo.svg.new /d/logo.svg'" < <(ssh magazedia cat /home/deploy/logo-backups/logo-before-release-20261209T205054Z-63a9ec8d0bbf.svg)
```

The third command restores the green M, which the rolled-back image shows tilted as before. Nothing stored depends on
this release.
