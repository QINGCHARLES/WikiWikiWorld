# Three-panel issue fold-outs

Production started `d4c1b46031dc805d494960a6a3fac6539d9c296f` on December 16, 2026 at 22:45:42 CST (December 17 at 04:45:42 UTC). No schema or image conversion was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261217T044227Z-d4c1b46031dc` and `latest` | `sha256:c145bce75697beb4a6d6bd4fb3c5e36da2ab5d4c3ba65d82959324d53f6c45c8` |
| Previous release | `rollback-before-release-20261217T044227Z-d4c1b46031dc` | `sha256:7142c1c94e3fff52e3168e55cc91f83d6c16caf6beb8c96a1b088ca6366324fc` |

## Verification

- Built the release from a clean worktree based on `72aa1df`. Release build passed with zero errors and warnings. All 649 .NET tests and 32 browser script tests passed.
- Verified the running digest and revision, UID 1654, zero restarts and no startup errors. English, Japanese and bare-domain Magazedia, English Cinepedia and the Summer 2026 issue returned 200. The anonymous downloads API returned 401.
- The [GQ Style gallery](https://en.magazedia.com/gq-style-usa-fall-2016#preview) retained its 216 thumbnails. In a Chromium session only, substituted two rendered development mats into the production page to check the deployed CSS and JavaScript with the same AVIF. Both directions opened and closed with pointer and keyboard controls. Mats grew from 275 to 514 pixels at a 1280-pixel viewport and from 183 to 286 at 320 pixels without horizontal overflow. No issue or thumbnail File article was edited.
- The development gallery also exercised the full-width cap, reduced motion, print and the no-script layout. Windows WebKit verified layout only because it could not display the AVIF.
- Updated issue prompt 34 and write-issue procedure 10. Published [Formatting](https://en.magazedia.com/wiki:formatting) revision 71546 and [Issue Pages](https://en.magazedia.com/wiki:issue-pages#three-panel-fold-outs) revision 71547. All 27 help pages were current after `python scripts/check_wiki_docs.py prod --publish`.

## Rollback

The previous parser rejects `Foldouts=`. Before reverting, check for File articles edited since this release and remove that optional property from their sheet metadata if present. Preserve the ranges for reapplication. Restore the previous help revisions if withdrawing the feature.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261217T044227Z-d4c1b46031dc'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7142c1c94e3fff52e3168e55cc91f83d6c16caf6beb8c96a1b088ca6366324fc'
```
