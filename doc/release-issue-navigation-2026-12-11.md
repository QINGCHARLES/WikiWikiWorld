# Issue navigation, December 11, 2026

Production started commit `b78d6786cafc` at 1:23 a.m. CST (07:23:16 UTC). The release uses the existing database schema.

An issue's editor can place [IssueNavigation](../MARKDIG_EXTENSIONS.md#issuenavigation) immediately before Citations. Each selected neighbor uses its current full title and primary cover when one is available. An editor can link across a verified publication rename. Both article save paths report malformed blocks and unusable links through their usual warnings.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261211T072011Z-b78d6786cafc` and `latest` | `sha256:39fe500c18258c3f9994143fcb9cdb45d6f547a19437853b3fe047593ef4f270` |
| Previous release | `rollback-before-release-20261211T072011Z-b78d6786cafc` | `sha256:86a56d26bc110a364adae49d8aba756361e71d3220fc1ea8d433c8d737a0ac81` |

## Verification

- The clean Release build had zero warnings and errors. All 529 tests passed.
- In the isolated development database, Cinefex № 22 rendered the neighboring wide covers before Citations with JavaScript disabled at 320, 390, 768 and 1280 px. Both links worked, and the cards had visible keyboard focus. The API and web editor both saved an issue with a missing neighbor, gave the same warning, and rendered the valid card. The four changed help pages matched the seed on dev.
- Production ran the expected revision as UID 1654 with zero restarts and no failure, critical, or unhandled exception entries in the startup logs.
- The English, Japanese and bare-domain Magazedia home pages and English Cinepedia returned 200. The unauthenticated downloads API returned 401. Chromium loaded the versioned navigation stylesheet, showed both examples as code on the live help page, and found the existing Cinefex CoverGrid's first issue link and cover.
- Production help revision 27172 introduced Issue Navigation. Formatting, Cover Carousel and Cover Grid now link to it. Both the publish check and a second read-only `python scripts/check_wiki_docs.py prod` found all 26 pages Current.
- The article-writing and workflow prompts are available on `origin/main`. The API client's prompt gate accepted common 31, issue 28, magazine 36 and brand 3, and rejected the superseded issue prompt.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261211T072011Z-b78d6786cafc'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:86a56d26bc110a364adae49d8aba756361e71d3220fc1ea8d433c8d737a0ac81'
```
