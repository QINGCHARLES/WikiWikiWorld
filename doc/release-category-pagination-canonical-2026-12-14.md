# Category pagination canonicals and page-1 redirect, December 14, 2026

Production started commit `d329f18753c8f45b711ce4571c8c13da39d7f8ad` at 02:49:45 UTC on 2026-12-15 (8:49:45 p.m. CST on 2026-12-14). `{{CategoryMembers}}` pagination now links page 1 to the clean `/category:{slug}` path and later pages to lowercase `?categorypage=N`, explicit `?CategoryPage=1` (or `<= 1`) requests return a 301 permanent redirect to the clean category URL, and indexable non-article pages without a share card (such as categories and info pages) emit `<link rel="canonical">`. No schema or host configuration changes were required.

## Verification

- The clean-worktree Release build (`d329f18`) produced zero warnings and errors. All 634 tests in `WikiWikiWorld.Web.Tests` passed, including updated `CategoryMembersTests` and the new `CategoryPageRedirectsPageOneAndEmitsCanonicalUrl` test in `RedirectTests`.
- Live checks on `https://en.magazedia.com/`:
  - `/category:fashion-magazines?CategoryPage=1` returns HTTP 301 with `Location: /category:fashion-magazines`.
  - `/category:fashion-magazines` emits `<link rel="canonical" href="https://en.magazedia.com/category:fashion-magazines">`.
  - `/category:fashion-magazines?CategoryPage=2` emits `<link rel="canonical" href="https://en.magazedia.com/category:fashion-magazines?categorypage=2">`.
- English and Japanese Magazedia, the language selector, and English Cinepedia returned 200; `/api/downloads` returned 401.
- The running container matched revision `d329f18753c8f45b711ce4571c8c13da39d7f8ad` and digest `sha256:8c0ccfad104640e4424583b7a0d5ae89d83e126455c7e8d46fb3266c226dabfc`, running as UID 1654 with zero restarts and no `fail:`, `crit:`, or `Unhandled` log lines.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261215T024226Z-d329f18753c8` and `latest` | `sha256:8c0ccfad104640e4424583b7a0d5ae89d83e126455c7e8d46fb3266c226dabfc` |
| Previous release | `rollback-before-release-20261215T024226Z-d329f18753c8` | `sha256:81483e4d5d2f5dcdc18916b6037fbb8487a54ffdd0fb9f9f648d2ea6f6d6fc84` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261215T024226Z-d329f18753c8'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:81483e4d5d2f5dcdc18916b6037fbb8487a54ffdd0fb9f9f648d2ea6f6d6fc84'
```
