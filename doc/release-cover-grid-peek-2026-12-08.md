# Cover grid fade-out preview, December 8, 2026

Production started commit `c3d5135a589e` at 11:57 p.m. CST on December 8 (05:57 UTC on December 9).
The release uses the existing database schema.

- A `{{CoverGrid}}` with more than 40 tiles (`CoverGridRenderer.FoldAfterTiles`, previously 100) now folds. Grids of
  41–100 tiles without `Group=` lines fold as one unlabeled group.
- A folded group previews a row and a half: the first row whole and the second clipped and faded out above its
  "Show all N issues" button, like long citation lists and issue spreads. Before this, only the first row showed and
  the button sat alone under it. Focusing a clipped cover with the keyboard lifts the clip.
- The image was built on the production host from `git archive` of the commit with `deploy/Dockerfile`, as the
  previous releases were. This PC has no Docker.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T055452Z-c3d5135a589e` and `latest` | `sha256:e6b6ddfc071cff2c9ec7be25bb70e551b9edd8c15e637edfba531a534d0c9534` |
| Previous release (`997a42319be7`, magazine spreads) | `rollback-before-release-20261209T055452Z-c3d5135a589e` (pinned on host and in GHCR) | `sha256:c321de6c749478e1929dfc85ecbec590adfc877b6127dc421681c70aec919de0` |

## Verification

- **Before deploying:**
  - The Release build of a clean worktree of the commit had no warnings, and all 518 tests passed. The Git-ignored
    `appsettings.Development.json` was copied in for the test run and removed afterwards.
  - On development, Chromium showed a folded group at 4 columns (1024 px) and 2 columns (375 px) with the second row
    faded. The clip height matched 1.5 mats plus the 1rem gap.
- **Production:**
  - The container runs `e6b6ddfc` as UID 1654, labeled with revision `c3d5135a589e`, with zero restarts. There were no
    `fail:`, `crit:` or unhandled-exception lines in its first minutes.
  - These pages returned 200: the English, Japanese and bare-domain Magazedia home pages, English Cinepedia, `cinefex`
    and `super-street`. `api/downloads` returned 401 without a token.
  - [Cinefex](https://en.magazedia.com/cinefex) (86 issues) now folds. At 1024 px the preview held 16 tiles and showed
    8 (4 columns, two rows) in a 401 px clip under 256 px mats. "Show all 86 issues" opened all 86 covers and read "Show
    less", and closing it brought the preview back.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T055452Z-c3d5135a589e'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c321de6c749478e1929dfc85ecbec590adfc877b6127dc421681c70aec919de0'
```

Nothing stored depends on this release.
