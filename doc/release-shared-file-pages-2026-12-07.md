# Shared File pages and video spacing, December 7, 2026

Production started `56d1d593a070` at 12:06 p.m. CST on December 7 (18:06 UTC).

- Image and video File articles share the preview column, File details card, source attribution, original-file and upload actions, and File History. Images use the artwork mat and backdrop controls. Videos use an unmatted native player, and selecting an earlier video revision updates its source and poster.
- A video embed uses the article's normal paragraph spacing after its caption and File details link. There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T180214Z-56d1d593a070` and `latest` | `sha256:4da62e1197b52aa3b332aa8b10b17095d9864cf9fff33753a592bc07b151c440` |
| Previous image | `rollback-before-release-20261207T180214Z-56d1d593a070` | `sha256:bb1a8cebf5c0b6eed47f5eeb3295e36bcce90006666a3288212b76f26b382206` |

## Verification

- All 504 .NET tests passed. The exact release image passed File page and CSS checks on the production host with disposable data.
- Local Chromium checks covered image and video history switching, original-file links, historical URLs, native playback without JavaScript, and the signed-in **Upload New Version** action. The final preview check confirmed the video has no matte padding or backdrop controls.
- On production, Chromium checked the [video File page](https://en.magazedia.com/file:skinny-steve-vfx-breakdown-cinefex-no-127), the [VMAN image File page](https://en.magazedia.com/file:cover-of-vman-no-49-fall-winter-2022-2023), and the [Cinefex article](https://en.magazedia.com/cinefex-no-127-october-2011) at desktop and mobile widths. The video played and sought on desktop. The caption gap measured the same 16 pixels as adjacent paragraphs at both widths.
- The live container runs as UID 1654 with zero restarts. The [Video guide](https://en.magazedia.com/wiki:video) and [Source guide](https://en.magazedia.com/wiki:source) were updated. All 25 English help pages match their committed sources.

## Rollback

The previous image is pinned on the host and in GHCR. Rollback keeps the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T180214Z-56d1d593a070'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:bb1a8cebf5c0b6eed47f5eeb3295e36bcce90006666a3288212b76f26b382206
```
