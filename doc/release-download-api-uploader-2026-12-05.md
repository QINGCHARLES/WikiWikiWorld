# Download API names the uploader — December 5, 2026

Production moved to `423eebd03de8` at 5:44 p.m. CST on December 5 (23:44 UTC).

`POST` and `PUT api/downloads` now take an optional `UploadedByUserName`, the account shown as "Provided by"
([reference](downloads-admin.md#apidownloads)). The site's own uploads are Magzilla's. The GQ Style (USA) Summer 2017
record created through the API an hour earlier had been credited to the caller, QINGCHARLES.

- On create, the caller is still the default.
- On update, leaving the field out keeps the current uploader.
- An unknown or deleted account gets a 400.

There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261205T234254Z-423eebd03de8` and `latest` | `sha256:f6f08f44bb94e020687b0c722028757f9b2bf66070868b27af10b5aaec728baa` |
| Previous active image (`e89f5f17212e`, download API) | `rollback-before-release-20261205T234254Z-423eebd03de8` (pinned on host and in GHCR) | `sha256:3dd7bc916481dc4af921d0d7b7587dbc95b2f628277a853981d4ddfec643441b` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed, and
  `python scripts/localization.py check` reported nothing missing.
- On development (port 7127), a GET then PUT of record 3 with `UploadedByUserName: Magzilla` changed "Provided by" to
  @Magzilla on `gq-style-usa-summer-2017`, and no other field changed.
  - An unknown username got a 400.
  - A record created with `@Magzilla` was credited to Magzilla, and was then deleted.
- The host had 5.4 GB free after pulling the image, against 62 MB at the previous release.
- In production, the container ran as UID 1654 with zero restarts and no error lines at startup.
  - These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector,
    English Cinepedia, `/stern`, `file:w-logo` and `gq-style-usa-summer-2017`.
  - `api/downloads` without a token returned 401.
  - `python scripts/check_wiki_docs.py prod` reported all 23 pages **Current**.

## Production fix

At 00:13 UTC on December 6, QINGCHARLES used a GET then PUT of record 3 with `UploadedByUserName: Magzilla`. No other
field changed, and `gq-style-usa-summer-2017` now shows "Provided by @Magzilla".

At about 00:35 UTC, with the owner's go-ahead, the owner's local copy was uploaded to NitroFlare over HTTPS, using the
account's user hash from `.local/tokens/nitroflare-user-hash.txt` (Git-ignored). NitroFlare reported the same 43,901,650
bytes. A PUT of record 3 changed only its address, from `https://example.com` to
`https://nitroflare.com/view/9CA4D112FB99503/GQ_Style_%28USA%29_-_Summer_2017.pdf`. The live button links there with
`rel="nofollow noopener noreferrer"`, and "Provided by" is still @Magzilla. The record's copyright status is still
UNKNOWN.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261205T234254Z-423eebd03de8'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:3dd7bc916481dc4af921d0d7b7587dbc95b2f628277a853981d4ddfec643441b
```
