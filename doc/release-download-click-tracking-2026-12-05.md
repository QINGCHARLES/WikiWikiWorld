# Download click tracking — December 5, 2026

Production moved to `7eac52c96cae` at 9:44 p.m. CST on December 5 (03:44 UTC on December 6).

- **Download clicks in Umami** (`7eac52c`): the `{{DownloadsBox}}` button carries `data-umami-event="Download"`, with
  the record's hash and filename as the `hash` and `file` properties
  ([reference](../MARKDIG_EXTENSIONS.md#downloadsbox)). The tracker in `_Layout.cshtml` loads only on
  `en.magazedia.com`, so only clicks there are counted. It counts clicks, not completed downloads.
  - Checked against the tracker production serves (`stats.magazedia.com/core.js`): it sets no cookies and writes
    nothing to `localStorage` or `sessionStorage`. Its only storage read is the `umami.disabled` opt-out key. The UUID
    it generates is a per-event ID for error reports and is never saved.
  - The event carries the file's hash and filename and the usual page fields (screen, language, title, URL, referrer),
    nothing about the visitor. Keep it that way: no usernames or other visitor data in event properties.
- **Citations without a year** (`01bb082`): the source details now end with a period instead of a dangling comma.

There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261206T034302Z-7eac52c96cae` and `latest` | `sha256:83ef532bdbc381d3fc6e219cb1522f12641e52f2d9d6d875e2c149e8ae9c9bc1` |
| Previous active image (`423eebd03de8`, download API uploader) | `rollback-before-release-20261206T034302Z-7eac52c96cae` (pinned on host and in GHCR) | `sha256:f6f08f44bb94e020687b0c722028757f9b2bf66070868b27af10b5aaec728baa` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed, and
  `python scripts/localization.py check` reported nothing missing.
- On development, `gq-style-usa-summer-2017` rendered the button with the three attributes, the address still
  HTML-encoded and `nofollow`. With the production tracker loaded on that page, `fetch` replaced so nothing was sent,
  and navigation blocked, a click produced one `Download` event with the hash and filename.
- The host had 5.1 GB free after pulling the image.
- In production, the container ran as UID 1654 with zero restarts and no error lines at startup.
  - These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector,
    English Cinepedia, `/stern`, `file:w-logo` and `gq-style-usa-summer-2017`.
  - `api/downloads` without a token returned 401.
  - `gq-style-usa-fall-2016` serves the button with the event attributes, and the tracker script is on the page.
  - `python scripts/check_wiki_docs.py prod` reported all 23 pages **Current**.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261206T034302Z-7eac52c96cae'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:f6f08f44bb94e020687b0c722028757f9b2bf66070868b27af10b5aaec728baa
```
