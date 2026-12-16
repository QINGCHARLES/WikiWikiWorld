# Article contents

Production started `29c4badce9f78400a81fc2bc851fb3986729d3f6` at 2026-12-16 08:27:05 UTC. The release adds the opt-in `{{ArticleContents}}` block to the previous production commit. No schema changes were needed.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T082353Z-29c4badce9f7` and `latest` | `sha256:c34672a82d4264b4e51bfb54201b5f0fafb4ebc8ad145ad3be9935f175c32fb3` |
| Previous release | `rollback-before-release-20261216T082353Z-29c4badce9f7` | `sha256:3c9de953e552dfed71ec39990a05cf005a7d709c681e5d1db2bb498b23dc882c` |

## Verification

- The clean Release build had zero warnings and errors. All 640 tests passed.
- A Chromium preview using the [Playboy](https://en.magazedia.com/playboy) headings resolved all 27 links. The article itself was left unchanged.
- The deployed image ran as UID 1654 with zero restarts and no failure, critical or unhandled exception log entries. English, Japanese and bare-domain Magazedia, Playboy and English Cinepedia returned 200. The anonymous downloads request returned 401.
- Published only [wiki:formatting](https://en.magazedia.com/wiki:formatting) with `python scripts/check_wiki_docs.py prod --publish`. All 26 pages were current. In Chromium with JavaScript disabled, all 11 live links had targets. The index fit at 390 and 1350 px. Enter opened the disclosure and Tab then Enter jumped to Header & Metadata Directives.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T082353Z-29c4badce9f7'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:3c9de953e552dfed71ec39990a05cf005a7d709c681e5d1db2bb498b23dc882c'
```

The previous renderer displays the marker as text. If reverting, remove the standalone marker from the guide and check for articles that have adopted it.
