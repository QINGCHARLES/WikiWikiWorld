# Conditional Talk page indexing and canonicals, December 14, 2026

Production started commit `06daedb33acb14b22879e949c035894111300cf1` at 18:39:18 UTC (12:39:18 p.m. CST). Article Talk list pages (`/slug/talk`) and thread pages (`/slug/talk/{subject}`) are now indexed only when they have visible posts on a clean query-free URL, with `<link rel="canonical">` on populated pages and `noindex` on blank, soft-deleted-only, or query-string views (`?filter=unanswered`, `?compose=true`, `?replyto=`). Article pages keep `rel="nofollow"` on the Talk link when `ThreadCount == 0` and omit `rel` once a discussion exists. No schema or host configuration changes were required.

## Verification

- The clean-worktree Release build (`06daedb`) produced zero warnings and errors. All 633 tests in `WikiWikiWorld.Web.Tests` passed, including the new `TalkSubjectsIndexingFollowsContentAndQueryString` and `TalkSubjectIndexingFollowsVisiblePostsAndQueryString` tests in `TalkTests`.
- Live checks on `https://en.magazedia.com/`:
  - `/vogue/talk` (empty talk page) emits `<meta name="robots" content="noindex">` and no canonical tag.
  - `/vogue` (0 threads) renders `<a href="/vogue/talk" class="article-action-talk" rel="nofollow">`.
- English and Japanese Magazedia, the language selector, and English Cinepedia returned 200; `/api/downloads` returned 401.
- The running container matched revision `06daedb33acb14b22879e949c035894111300cf1` and digest `sha256:81483e4d5d2f5dcdc18916b6037fbb8487a54ffdd0fb9f9f648d2ea6f6d6fc84`, running as UID 1654 with zero restarts and no `fail:`, `crit:`, or `Unhandled` log lines.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261214T183536Z-06daedb33acb` and `latest` | `sha256:81483e4d5d2f5dcdc18916b6037fbb8487a54ffdd0fb9f9f648d2ea6f6d6fc84` |
| Previous release | `rollback-before-release-20261214T183536Z-06daedb33acb` | `sha256:6c9e8f080cc34f26972a3c460fdc189017865fc58d0f0d151da413167666c01c` |

## Download uploader

This release also included commit `aa336f1acc0066e90f6210dad9795893cb113526`. The Downloads detail pane shows **Provided by** above the file size and links the credited username to its profile. An unavailable account appears as a dash. The API list response and database schema are unchanged.

The uploader commit passed 631 .NET tests in a clean Release build, 32 browser script tests and 14 deployment tests. Local browser checks covered active and deleted downloads, unavailable accounts, Datastar updates and the mobile sheet. An authenticated production check confirmed the uploader and profile link in the detail pane. No production records were edited.

The running Talk release contained all five uploader files unchanged, so the separate image `release-20261214T182740Z-aa336f1acc00` required no additional rollout. The rollback below reverts both changes.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261214T183536Z-06daedb33acb'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:6c9e8f080cc34f26972a3c460fdc189017865fc58d0f0d151da413167666c01c'
```
