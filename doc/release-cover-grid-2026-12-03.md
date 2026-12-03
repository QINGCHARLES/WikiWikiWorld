# CoverGrid release — 3 December 2026

Production switched to commit `06ecedb33887` at 2:04 p.m. CST. The release adds grid caption overrides, direct cover-file entries, and cover-shaped placeholders. Existing slug-only entries still use the issue title and primary cover. No database migration was required.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| CoverGrid release | `release-20261203T200341Z-06ecedb33887` (also `latest`) | `sha256:5abb669940d9f6d68d40d9fcc65817d210dea51f15cc5401c028f194387b47b1` |
| Previous active image | `rollback-before-release-20261203T200341Z-06ecedb33887` | `sha256:60f93e57f053b0420ffc15e7ffaf2347488d679fabe9aed19992a61388092c13` |

## Verification

- All 512 Release tests passed. The SQLite integration test checks old and new entry syntax, captions, links, and placeholder-only grids. The localization check found no missing or unused keys.
- Headless Chrome verified the cover and placeholder proportions, grid columns, and absence of horizontal overflow at 288, 352, and 620 CSS pixels of available content width.
- The live container ran the release digest as UID 1654 with zero restarts and no application error entries during the check. English, Arabic, and Japanese Magazedia, the culture selector, Cinepedia, Fanfare, and CRTR returned HTTP 200.
- The live [1843 article](https://en.magazedia.com/1843) rendered its masthead and existing 41-cover grid. Its stylesheet included the new placeholder rule.
- The help publisher updated `wiki:formatting` and `wiki:cover-grid`, then reported 23 of 23 pages current. The [public CoverGrid guide](https://en.magazedia.com/wiki:cover-grid) displays the new syntax.

## Rollback

The rollback tag is pinned in GHCR and on the host. Pull it if needed, then restart the application with it.

```sh
ssh deploy@magazedia.wiki 'docker pull ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T200341Z-06ecedb33887 && /home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T200341Z-06ecedb33887'
```

After verifying the rollback, promote the previous digest to `latest` and restore the two help pages from their previous revisions if the rollback will stay in place. New CoverGrid entries rely on the updated renderer.
