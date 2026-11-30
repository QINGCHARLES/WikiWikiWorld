# Image display sizes release, 2026-11-30

The owner asked to commit and deploy on-demand AVIF display sizes (`cd2c11d`). Uploaded originals are never changed;
the site now makes 640, 1280 and 1920 px AVIF copies beside each revision on first request and offers them through
`srcset`. See the "Image display sizes" bullet in [PROJECT.md](../PROJECT.md).

## Release

- Pre-flight: production ran `release-20261130T025836Z-7807b32d996e`. `git log 7807b32..main` held only `bc2298f`
  (prompts) and `cd2c11d`; no schema scripts, deploy scripts or settings. No database change.
- Tag `release-20261130T075420Z-cd2c11df1c34`, digest
  `sha256:2d2d738ac684fa1aa7c1c1a664b9083ec15ff143037f7480209ccb6c8e88d64c`; `latest` points at it.
- Started through `/home/deploy/update.sh` with that digest at about 07:55Z.

## Verification (production)

- en, ja and ar Magazedia home pages, `playboy-usa-february-2025` and Cinepedia return 200.
- The Linux chiseled image writes AVIF: `330.jpg.w640.avif` (the 6,073,697-byte Playboy cover) returned
  `200 image/avif`, 67,889 bytes; later requests were static. The page's `srcset` lists 640, 1280, 1920 and the
  original at 2250w.
- The host has two cores. A 1280 or 1920 px copy of that 2250 × 2813 JPEG takes longer than the 3 s wait, so its first
  request got the designed no-store 302 to the original; the encode finished in the background and the next request
  returned the copy (1280: 217,684 bytes; 1920: 455,229 bytes).
- About nine hours after the release: container up with zero restarts, 145 copies made by ordinary traffic, no
  leftover `.display-*.tmp` files, and no `fail:`, `crit:` or "Could not make" log lines. Load average 0.08.
- Not checked in production: how many current images have no recorded width (they keep the plain original; 4 of 193
  on development).

## Rollback

Pass `ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261130T075420Z-cd2c11df1c34` (sha256:a8cd2e4a…) to
`/home/deploy/update.sh`, then point `latest` at the image that is running. The `*.w{width}.avif` files beside the
uploads are harmless to the old image and can be left or deleted; the new code remakes any that are missing.
