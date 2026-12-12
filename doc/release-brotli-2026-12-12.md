# Brotli for public HTML, December 12, 2026

Production started commit `9fcce8441e28` at 20:31:17 UTC (2:31 p.m. CST). The clean Release build had zero warnings and errors. All 604 .NET tests passed. No database or host configuration change was needed.

ASP.NET Core prefers Brotli at equal client preference, followed by gzip and zlib-wrapped deflate. The existing public HTTPS opt-in and static asset handling remain unchanged. Before rollout, recompressing the same six decoded production responses locally with .NET 11 Brotli Optimal saved 29.3% against gzip. SmallestSize saved more bytes but took up to 350 ms per sample, so dynamic responses use Optimal.

## Production checks

Separate requests for gzip and for a browser-style list of encodings returned the following compressed HTML body sizes. Measurements exclude headers, images and other assets. Every body decoded successfully and compressed responses varied by Accept-Encoding.

| Page | Gzip bytes | Brotli bytes | Reduction |
| --- | ---: | ---: | ---: |
| Home | 21,544 | 13,942 | 35.3% |
| Time | 12,307 | 9,013 | 26.8% |
| Vanity Fair November 1989 | 8,889 | 6,649 | 25.2% |
| GQ Style USA Summer 2017 | 26,641 | 18,644 | 30.0% |
| Vogue | 22,875 | 16,312 | 28.7% |
| Playboy | 61,527 | 44,107 | 28.3% |
| Total | 153,783 | 108,667 | 29.3% |

Brotli alone, deflate alone and identity worked. Requests rejecting Brotli or giving gzip higher preference received gzip. Requests with cookies, authorization, query strings or Datastar headers remained uncompressed, as did the login page. Home filters and the Show more fragment passed. Japanese and bare-domain Magazedia and English Cinepedia returned HTTP 200. Anonymous downloads API access returned 401. The container ran the expected revision as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261212T202805Z-9fcce8441e28` and `latest` | `sha256:9f8b88977696c1d78e5a497c60da36c16d5b1513ce5eb852e2faca76c54f7b83` |
| Previous release | `rollback-before-release-20261212T202805Z-9fcce8441e28` | `sha256:bde4db03d73cdef0c4ee86af1dcb7c5c10b68720dc10799e1d7614bd675ed5ea` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261212T202805Z-9fcce8441e28'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:bde4db03d73cdef0c4ee86af1dcb7c5c10b68720dc10799e1d7614bd675ed5ea'
```
