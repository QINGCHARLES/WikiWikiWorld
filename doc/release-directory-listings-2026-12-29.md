# Directory listings in the home page footer

Production started `b97c7a94154df76356e36b35065e27aeee865c9f` at 23:37:56 UTC on 29 December 2026. No schema change was required.

English Magazedia's unfiltered home page ends the footer's link list with "Directory listings", a pop-up of ten directories that list the site in return for a link back. The commit is based on `origin/main` (`a1b1d78`), which contains the previous production commit `e71e202`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Directory listings | `release-20261229T233421Z-b97c7a94154d` and `latest` | `sha256:169d1ed2b2707883496f94ab1c368c8bb35a1b72c21cfd356381711b727d7a1c` |
| Previous production | `rollback-before-release-20261229T233421Z-b97c7a94154d` on the host and GHCR | `sha256:5d6393b165d8e8aa12a598e8c5d3dc38b12758f1efa6042147a8761ab5011ec2` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 724 tests passed. No test covers the listings themselves.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- The live home page has the panel and its ten links. `/?category=music`, `/?downloads=1`, `/about:`, `/category:music`, Japanese Magazedia, the culture selector and English Cinepedia returned 200 without it. The anonymous downloads API returned 401.
- In Chrome at 1280 px on the live site, no badge had loaded before the panel opened, all nine loaded after, and Escape closed it. Phone width was checked on development only. Firefox and Safari were not checked.
- All 28 help pages were Current.
- When fetched on 28 December, the Findly, ScrollLaunch and FWFW listing pages returned 404. The links shipped anyway, as those sites may be waiting to see the badge.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T233421Z-b97c7a94154d'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:5d6393b165d8e8aa12a598e8c5d3dc38b12758f1efa6042147a8761ab5011ec2'
```
