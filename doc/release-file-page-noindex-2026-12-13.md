# Exclude file pages from sitemaps and search indexing, December 13, 2026

Production started commit `d8b4a23936cc06b3e49482b2cebad8070ba54226` at 05:05:34 UTC on 2026-12-14 (11:05:34 p.m. CST on 2026-12-13). File (`ArticleType.File`) pages are now omitted from XML sitemaps, the HTML sitemap hub and section routes, and IndexNow submissions, and emit `<meta name="robots" content="noindex">` on article view. No schema or host configuration changes were required.

## Verification

- The clean-worktree Release build (`d8b4a23`) produced zero warnings and errors. All 611 tests in `WikiWikiWorld.Web.Tests` passed, including updated `SitemapTests` and the new `FileArticleDisablesSearchEngineIndexing` test in `RedirectTests`.
- Live checks on `https://en.magazedia.com/`:
  - `/sitemap.xml` dropped from 37,499 URLs to 20,052 URLs with `0` `/file:` entries.
  - `/info:sitemap` omits the Files section; `/info:sitemap/files` and `/sitemaps/files-1.xml` return 404.
  - `/file:cover-of-outlander-issue-01` emits `<meta name="robots" content="noindex">`, while `/outlander-issue-02` remains indexable without a `noindex` tag.
- English and Japanese Magazedia, the language selector, and English Cinepedia returned 200; `/api/downloads` returned 401.
- The running container matched revision `d8b4a23936cc06b3e49482b2cebad8070ba54226` and digest `sha256:ed402a48586f3e8501212a9f3615840945660912db7cd613bb2824618e2cd646`, running as UID 1654 with zero restarts and no `fail:`, `crit:`, or `Unhandled` log lines.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261214T050036Z-d8b4a23936cc` and `latest` | `sha256:ed402a48586f3e8501212a9f3615840945660912db7cd613bb2824618e2cd646` |
| Previous release | `rollback-before-release-20261214T050036Z-d8b4a23936cc` | `sha256:4f30725b08adaf24a1669fd1e5caa6c867cb7fe202d034d1cd8db18a1d4327f9` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261214T050036Z-d8b4a23936cc'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4f30725b08adaf24a1669fd1e5caa6c867cb7fe202d034d1cd8db18a1d4327f9'
```
