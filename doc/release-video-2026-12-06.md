# MP4 uploads and video embeds, December 6, 2026

Production started `b2150b186009` at 11:03 p.m. CST on December 6 (05:03 UTC on December 7).

- File articles accept an MP4 with one H.264 video track and optional AAC audio. `FileStorage:MaxVideoUploadSizeBytes` defaults to 25 MiB.
- The server uses ffprobe to check staged video and FFmpeg to turn its first decoded frame into a JPEG. The poster and original follow the same revision and upload recovery workflow.
- `{{Video file:slug}}` displays the poster and plays the original MP4 inline when selected. Readers can seek using HTTP byte ranges. See the [live video guide](https://en.magazedia.com/wiki:video).
- The chiseled .NET 11 image includes FFmpeg and ffprobe from Ubuntu 26.04. The release requires no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261207T045825Z-b2150b186009` and `latest` | `sha256:860e65b3543fe4fc68bbf01c8abdf8032a27898298cc866a5f62601146752085` |
| Previous image | `rollback-before-release-20261207T045825Z-b2150b186009` | `sha256:f889ec8208bbdfbc5597fc9a522a1bc57be54bfd247661c9410f44a7aa6b4716` |

## Verification

- All 502 .NET tests passed. The localization check found every string.
- The image was built from the committed source. The transferred archive's SHA-256 matched before loading it on the host. The installed update script matched the repository version.
- An isolated container on the production host ran the candidate as UID 1654 against disposable SQLite data. An authenticated synthetic upload created a File article, generated a valid JPEG, and served the unchanged MP4. A ranged request returned HTTP 206 and the expected bytes. The Markdown embed and File page resolved the video. An invalid MP4 returned HTTP 400 and produced no article. The disposable container and volume were removed.
- Chromium checks on the same feature code verified keyboard playback, seeking, and the direct-video fallback with JavaScript disabled.
- The live container serves the new video script, runs both media tools, and reported zero restarts. Public checks returned HTTP 200 for the English, Japanese and Arabic Magazedia homepages, the culture selector, English Cinepedia, the video guide, the Cinefex issue, and an image File article.
- The authenticated live API reached the MP4 validator and rejected a deliberately unreadable synthetic file with HTTP 400. A follow-up lookup confirmed no article was created. All 25 live English help pages matched their committed sources.

## Rollback

The previous image is pinned on the host and in GHCR. Rollback keeps the current data mount and uploaded files. The previous app shows the new video directive as source text until the video build is restored.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261207T045825Z-b2150b186009'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:f889ec8208bbdfbc5597fc9a522a1bc57be54bfd247661c9410f44a7aa6b4716
```
