# Home cover sizes and 960 px copies, December 12, 2026

Production started commit `bf204138ebf4ca5d347b48844d3edf7932674ad5` at 11:09 p.m. CST on December 12 (05:09:53 UTC on December 13). It answers a mobile Lighthouse run (Moto G Power, slow 4G) that scored performance 65 with a 29.7 s largest contentful paint and 65 MB of transfer. That run predates the lazy-cover release, which removed most of the transfer; this release fixes what remained:

- The home grid's `sizes` claimed the full viewport on phones, where a cover renders at about 70% of it inside the grid gutters and mat, so phones fetched the 1280 copy or the whole original. `sizes` now follows `home.css` and `matted-covers.css`: exact for one column and a slight upper bound for two to seven. At 412 px a cover renders 276 px wide and the browser picks the 640 copy.
- The first cover of a page load has `fetchpriority="high"`; covers added by "Show more" do not.
- The layout preconnects to `p.typekit.net` and, for font files, `use.typekit.net`, since the render-blocking Typekit stylesheet imports from the first and its fonts are anonymous CORS requests.
- `ImageUrlHelper.DisplayWidthsPixels` gains 960 (now 640, 960, 1280, 1920) for 3× phones, where a one-column cover needs about 890 device pixels and an original narrower than 1280 px was sent whole. Every renderer that uses `BuildSrcSet` offers it.

The release applies only this change (`8b235bd` on local `main`) on top of production revision `c0474e6`. The development prototypes committed beside it were left out. No schema or host configuration changes were required. Each 960 px copy is encoded on first request; until then that request falls back to the original after 3 s, as for any cold copy.

## Verification

- The clean Release build of the release commit had zero warnings and errors. All 621 tests passed.
- In development, the measured cover width matched the `sizes` estimate exactly at 412 and 495 px (one column) and stayed at or above it at 498, 746, 749, 1024 and 1920 px. After "Show more" there was still one high-priority cover. A `w960.avif` copy was made on request (200, `image/avif`, 85,785 bytes) and `w800.avif` returned 404.
- The production container ran as UID 1654 with the release revision, zero restarts and no failure, critical or unhandled exception lines. English and Japanese Magazedia, the bare domain and English Cinepedia returned 200. The downloads API returned 401.
- The live English home page had the new `sizes` on all 49 covers with copies, one `fetchpriority="high"`, both preconnect links, and `960w` candidates; a live `w960.avif` returned 200 `image/avif` (137,398 bytes). A Datastar grid fragment had no high-priority cover.
- No Lighthouse run was made after the release.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T050723Z-bf204138ebf4` and `latest` | `sha256:69e23fd16bc36c880e246b4827b1d185fc12b8afb0654d1b18bd35870259c6fb` |
| Previous release | `rollback-before-release-20261213T050723Z-bf204138ebf4` | `sha256:a52488715913f78fadafcafcce5994af8440ea68bb505c5d026736b1898cab51` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T050723Z-bf204138ebf4'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a52488715913f78fadafcafcce5994af8440ea68bb505c5d026736b1898cab51'
```

Rolling back restores the home grid fade release unchanged. Any 960 px copies already made stay on disk unused; they are disposable.
