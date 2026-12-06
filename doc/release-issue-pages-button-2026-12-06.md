# Issue pages: Show all button below the fade — December 6, 2026

Production moved to `74ed3972b1ed` at 9:21 a.m. CST on December 6 (15:21 UTC).

- **`{{IssuePages}}`** (`74ed397`): a folded issue's "Show all N pages" button now sits 0.75rem below the faded half
  row, as the citations' button does, instead of over it. On a phone it had covered the whole half row.
- Content, not code: the `## Pages` heading in `gq-style-usa-summer-2017` was renamed `## Preview` through the API.
  The Gemini prompt in `.local/` now uses `## Preview` too.

There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261206T152046Z-74ed3972b1ed` and `latest` | `sha256:dc0e7704e32260319ede28f1988f65d7db7b4023d495b4db55514315e9424d21` |
| Previous active image (`f921e45c97d1`, issue pages fold) | `rollback-before-release-20261206T152046Z-74ed3972b1ed` (pinned on host and in GHCR) | `sha256:7afd3c7ffd29a25f79c2e62a4a140af9af57a8b0f1cc349d83b22d28948488d1` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed.
- The deploy confirmed production was still on `7afd3c7…` before pinning it. The host's `/home/deploy/update.sh`
  still matched `deploy/update.sh`. The deploy removed one superseded image.
- In production, the container ran as UID 1654 with zero restarts and no error lines at startup. The English, Arabic
  and Japanese Magazedia homepages, English Cinepedia and `gq-style-usa-summer-2017` returned HTTP 200, and the
  served `issue-pages.css` is the new one.
- On `gq-style-usa-summer-2017` at 375 px wide, the button's top is 12 px below the clipped mats, and the section is
  headed "Preview".

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261206T152046Z-74ed3972b1ed'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7afd3c7ffd29a25f79c2e62a4a140af9af57a8b0f1cc349d83b22d28948488d1
```
