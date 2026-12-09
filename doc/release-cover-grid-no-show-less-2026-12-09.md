# Cover grids stay open, December 9, 2026

Production started commit `40f7d5237732` at 1:59 p.m. CST on December 9 (19:59 UTC).
The release uses the existing database schema.

- Opening a folded `{{CoverGrid}}` group ("Show all N issues") now hides the button, so the group stays open, as an
  issue's pages do. The "Show less" label is gone from cover grids. The home page's category pills and the bookmarks
  page still have their own "Show less".
- Built on the production host by the procedure in [Deploying a release](deploying.md).

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T195636Z-40f7d5237732` and `latest` | `sha256:cf5cc7496e3413856c133a0107a173e96cefef34764be0b160445c21ea5b453b` |
| Previous release (`c3d5135a589e`, cover grid fade-out preview) | `rollback-before-release-20261209T195636Z-40f7d5237732` (pinned on host and in GHCR) | `sha256:e6b6ddfc071cff2c9ec7be25bb70e551b9edd8c15e637edfba531a534d0c9534` |

## Verification

- **Before deploying:** the Release build of a clean worktree of the commit had no warnings, and all 518 tests passed.
  On development, opening a folded group hid both its button and its preview and showed all 68 covers.
- **Production:**
  - The container runs `cf5cc749` as UID 1654, labeled with revision `40f7d5237732`, with zero restarts. There were no
    `fail:`, `crit:` or unhandled-exception lines.
  - These pages returned 200: the English, Japanese and bare-domain Magazedia home pages, English Cinepedia, `cinefex`
    and `super-street`. `api/downloads` returned 401 without a token.
  - [Cinefex](https://en.magazedia.com/cinefex): the button reads "Show all 86 issues" with a single label. Pressing it
    opened all 86 covers, hid the button and the preview, and left no "Show less" on the page.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T195636Z-40f7d5237732'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e6b6ddfc071cff2c9ec7be25bb70e551b9edd8c15e637edfba531a534d0c9534'
```

Nothing stored depends on this release.
