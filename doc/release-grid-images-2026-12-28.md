# CoverGrid image warnings

Production started `c911916aa7467a11b171971e5543f5da072be6d0` at 15:42:23 UTC on December 28, 2026. The preceding production revision was `2694f31125a0daaa4e196cb0b7322b3df63637b3`. No schema change was required.

An explicit CoverImage can keep the wrong artwork on a publication page after an issue editor removes it. The API and editor now report up to five mismatches per save. Issue saves check the submitted gallery. Publication saves read indexed gallery references for the linked issues with explicit images. All gallery variants are allowed. The warning leaves both articles intact.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Grid image warnings | `release-20261228T153843Z-c911916aa746` and `latest` | `sha256:de96b2e3a135bff5e2f6628b5157dc29b76d1701e921970594ce46076153f1cc` |
| Previous production | `rollback-before-release-20261228T153843Z-c911916aa746` on the host and GHCR | `sha256:d23743e497d57242f27b2dcc0f1f41de9aa5be2a7664636cacc4cccb3e30ccc4` |

## Verification

- The removed-image regression test failed before the change. SQLite tests cover both save directions, alternate covers, former issue slugs, editions and title-only tiles. They also verify that another issue's image cannot satisfy the check. The clean Release build had zero warnings and errors. All 705 tests passed.
- The production digest and revision matched. UID 1654, zero restarts, no failure, critical or unhandled exception log matches.
- English and Japanese Magazedia, the culture selector and English Cinepedia returned 200. Anonymous downloads API access returned 401.
- Live API edits to GRØSS (164757) and its first volume (164755) preserved the grid's selection of the second cover without a mismatch warning. The public issue showed both gallery files and the publication linked to the issue with its selected image. The invalid case was tested in SQLite to avoid publishing a deliberate mismatch.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T153843Z-c911916aa746'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:d23743e497d57242f27b2dcc0f1f41de9aa5be2a7664636cacc4cccb3e30ccc4'
```
