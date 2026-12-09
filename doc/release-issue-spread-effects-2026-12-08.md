# Magazine spread effects, December 8, 2026

Production started commit `997a42319be7` at 11:01 p.m. CST on December 8 (05:01 UTC on December 9).
The release uses the existing database schema.

- Facing pages share a 4,477-byte AVIF for the fold lighting, paper edges, and mat shadows. Captions and page
  numbers are centered between the bottom of the page and the bottom of the mat.
- The chiseled image was built with `deploy/Dockerfile`, which includes FFmpeg and ffprobe for the existing video
  feature.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T045756Z-997a42319be7` and `latest` | `sha256:c321de6c749478e1929dfc85ecbec590adfc877b6127dc421681c70aec919de0` |
| Previous release | `rollback-before-release-20261209T045756Z-997a42319be7` | `sha256:529d3544d4318ba79be64429fd766fbde1c9b43501a9ad00b3b70b40e02ec386` |

## Verification

- All 518 tests passed in a clean Release worktree. The candidate container served HTTPS, the expected AVIF
  bytes, and the caption CSS against disposable data. FFmpeg and ffprobe both ran.
- Chromium expanded all 68 pages on the live [Cinefex issue](https://en.magazedia.com/cinefex-no-22-june-1985#preview).
  Desktop and mobile each fetched the effects AVIF once. Mobile expansion worked by keyboard with JavaScript
  disabled. Captions were centered on all 35 mats.
- The production container ran as UID 1654 with zero restarts. English, Arabic, Japanese, and bare-domain Magazedia
  home pages and English Cinepedia returned 200. The anonymous downloads API returned 401.

## Rollback

The previous image is pinned on the host and in GHCR. Rollback uses the existing production data mount.

```bash
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T045756Z-997a42319be7'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:529d3544d4318ba79be64429fd766fbde1c9b43501a9ad00b3b70b40e02ec386'
```
