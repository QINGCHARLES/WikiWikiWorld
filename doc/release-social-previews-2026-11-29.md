# Public social previews — release 2026-11-29

Deployed at 2:34 a.m. CST from commit `2dfd1bb98d02` using the .NET 11 Linux x64 chiseled image. The release requires no schema change.

- Current articles, homepages, and language selectors across all four sites emit shared Open Graph and X Card metadata with a canonical URL. Publication JSON-LD and RIS citations retain their existing paths.
- The cache generates 1200 × 630 JPEGs on demand, capped at 550,000 bytes. Its `v3` filenames vary by upload revision and header focus. Each site has its own fallback card.
- Eligible anonymous HTTPS HTML negotiates gzip or zlib-wrapped deflate. Revision pages, private and interactive endpoints, and requests carrying credentials continue to use their existing HTTP behavior.

| Image | Registry tag | Digest |
| --- | --- | --- |
| Production | `release-20261129T083206Z-2dfd1bb98d02` and `latest` | `sha256:23caeecc0e9c384d265a9c42f8c59dd7a7e3c41c8f78c8edbe85067a8f796974` |
| Rollback | `rollback-before-release-20261129T083206Z-2dfd1bb98d02` | `sha256:029116690b56b1e8045256376116f8960075d0df940b5b79427614b6759219eb` |

## Verification

- All 479 tests and the localization check passed against the deployed commit. Tests include an image that exceeds the ceiling on its first encode. The packaged Linux image passed an HTTPS smoke test under UID 1654 using disposable data.
- Live HTTPS checks covered the February 2025 *Playboy* issue, *Fast Company*, *Movies About Magazines*, *Spider-Man: No Way Home*, and the public landing pages on all four sites. Verified single canonical and Open Graph values, explicit X tags, image GET and HEAD, and stable image ETags. The live *Playboy* cover, *Fast Company* header, and Cinepedia header served 106,144, 257,779, and 176,589 bytes respectively.
- Meta's crawler request with a Range header received the complete HTML and negotiated gzip. Deflate, identity, encoding preferences, credentialed requests, a login page, a historical article, an unknown slug, and the RIS response passed. Requests using the Discord, X, Telegram, WhatsApp, LinkedIn, and Slack crawler user agents received the current card.
- Bluesky's own preview service fetched the two new Magazedia images. Facebook Sharing Debugger, Discord Embed Debugger, and the X and Threads composers require signed-in sessions for visual checks.
- `python scripts/check_wiki_docs.py prod` reported 22 Current, zero Behind, zero Missing, and zero Edited on site.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T083206Z-2dfd1bb98d02'
```

If rolling back, point GHCR `latest` at the rollback digest. The generated JPEGs can remain on disk.
