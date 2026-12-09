# AVIF display copies one at a time — December 9, 2026

Production moved to `e0ad9e4d19a9` at 7:23 p.m. CST on December 8 (01:23 UTC on December 9).

`ImageDisplaySizeCache` now makes one AVIF display copy at a time instead of two, and asks libaom for speed 7
(ImageMagick's `heic:speed` define) ([reference](../PROJECT.md)). Copies that already exist are unchanged. New ones come
out 1–5% larger. This release uses the existing database schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T012149Z-e0ad9e4d19a9` and `latest` | `sha256:529d3544d4318ba79be64429fd766fbde1c9b43501a9ad00b3b70b40e02ec386` |
| Previous release (`5b45457f5ba3`, carousel separators) | `rollback-before-release-20261209T012149Z-e0ad9e4d19a9` (pinned on host and in GHCR) | `sha256:9cf8dc6fc2f1cc1f9f558f05e6c2d0231c805302df4ee9cee09def282dc4ff75` |

## Why

On December 8, after download boxes were added to 171 issue articles, the site lagged. Pages still returned quickly,
but images were slow, and the API dropped a few connections. The production host has two cores. The AVIF encoder
(libheif with libaom) starts its own worker threads, so two encodes at once could keep both cores busy while a batch of
new covers was first viewed. While waiting for its copy, a request falls back to the full-size original after 3 seconds.

ImageMagick's thread limit does not help. Magick.NET already runs at one thread, and on a 32-core machine one encode
still used about 3.6 CPU-seconds per wall-second with or without `ResourceLimits.Thread = 1`. `heic:speed` is the only
encoder setting ImageMagick passes through. Encoding four real covers at 1280 px with Magick.NET 15.1.1 gave:

| `heic:speed` | CPU per cover | Size compared with the default |
| --- | --- | --- |
| default | 3.7–4.3 s | — |
| 7 (chosen) | 1.8–2.1 s | +1–5% |
| 8 | 1.2–1.3 s | +1–6% |
| 9 | 0.5–0.8 s | +12–20% |

An encode at speed 7 can still use both cores while it runs. But a burst of new covers now does half the CPU work per
cover, and only one encode at a time competes with requests. Running encodes at a lower Linux priority would reserve CPU for
requests completely. That needs Linux-only P/Invoke and was not part of this release.

## Verification

- **Before deploying:**
  - The Release build of a clean worktree of the commit had no warnings, and all 518 tests passed. The four
    `CanonicalDomainMiddleware` development tests need the Git-ignored `appsettings.Development.json`, so it was copied
    in for the test run and removed before publishing.
  - `python scripts/localization.py check` reported nothing missing. This release adds no strings.
  - On development, the worktree build made 1280 px copies of two uncached JPEG uploads, 4.1 MB and 2.3 MB, in about
    0.8 s each, served as `image/avif`, with no errors logged.
- **Production:**
  - The container runs `529d3544` as UID 1654 with zero restarts and no `fail:`, `crit:` or unhandled-exception lines.
  - These pages returned 200: the English, Japanese and bare-domain Magazedia home pages, English Cinepedia,
    `super-street` and `playboy-croatia-no-268-january-2020`. `api/downloads` returned 401 without a token.
  - An uncached 640 px copy of a JPEG over 1 MB was made and served as `image/avif` in 1.9 s; the next request took
    0.76 s.
  - `python scripts/check_wiki_docs.py prod` reported all 25 pages Current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T012149Z-e0ad9e4d19a9'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:9cf8dc6fc2f1cc1f9f558f05e6c2d0231c805302df4ee9cee09def282dc4ff75'
```

Copies made by this release stay valid after a rollback. They are ordinary AVIF files.
