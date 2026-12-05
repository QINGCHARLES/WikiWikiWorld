# Article file upload wizard — December 4, 2026

Production moved to `467c79fd9389` at 11:25 p.m. CST on December 4 (05:25 UTC on December 5). The article editor shows the dropzone when the selected article type is **File**. The image uploads during the article save and uses actual transfer progress for the dither preview. The release uses the existing file storage and revision schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261205T052156Z-467c79fd9389` and `latest` | `sha256:e70142c582bd943a5006ba18da5e58a3acd4039542fe032f1ce68457a3987301` |
| Previous active image | `rollback-before-release-20261205T052156Z-467c79fd9389` | `sha256:113b6dfb14766316a6b4495e29e30bbb8b0b177a4b8fe2ee32de6873d1190d35` |

## Verification

- All 500 Release tests passed from the release commit. The localization check reported no missing strings.
- Chromium checks on a disposable development database covered creation and replacement, type switching, upload progress, cancellation, retry, and the native file picker with JavaScript disabled.
- The published Linux x64 container uses the .NET 11 `resolute-chiseled-extra` base. In production it ran as UID 1654 with zero restarts and no startup error lines.
- The English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector and English Cinepedia returned HTTP 200. The public JavaScript and CSS matched the release checksums, and an anonymous visit to `/create:` redirected to sign-in.
- The required help-page check published the previously behind `wiki:eyebrow` from its committed seed and reported all 23 pages **Current**.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261205T052156Z-467c79fd9389'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:113b6dfb14766316a6b4495e29e30bbb8b0b177a4b8fe2ee32de6873d1190d35
```
