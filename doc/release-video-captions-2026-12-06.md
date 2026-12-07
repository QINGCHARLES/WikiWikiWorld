# Shared video captions and credits, December 6, 2026

Production started `07ab9c823766` at 11:25 p.m. CST on December 6 (05:25 UTC on December 7).

Video and image embeds share caption and credit markup, typography, inline Markdown, and link policy. Video supports `CaptionPosition=top` and a `Credit=` line for attribution or copyright. **File details** appears on its own line. There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T052240Z-07ab9c823766` and `latest` | `sha256:752e484ec17531193e726b2b853f2a63e564af6c19ba26335ece99613d297322` |
| Previous image | `rollback-before-release-20261207T052240Z-07ab9c823766` | `sha256:860e65b3543fe4fc68bbf01c8abdf8032a27898298cc866a5f62601146752085` |

## Verification

- All 504 .NET tests passed. The localization check found every string. The candidate image passed image and video caption rendering checks on the production host with a disposable database.
- The live [Cinefex № 127](https://en.magazedia.com/cinefex-no-127-october-2011) caption uses the new style at Chromium widths of 1280 and 390 pixels. The link appears on a separate line. Keyboard playback and seeking worked with the uploaded MP4. The article remained at revision 19950.
- The live container runs as UID 1654 with zero restarts. The [video guide](https://en.magazedia.com/wiki:video) was updated to revision 20038. All 25 live English help pages match their committed sources.

## Rollback

The previous image is pinned on the host and in GHCR. Rollback keeps the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T052240Z-07ab9c823766'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:860e65b3543fe4fc68bbf01c8abdf8032a27898298cc866a5f62601146752085
```
