# Article topics

Production started `7865362e203fecd3a6938519e83efa0ed9b58459` at 2026-12-16 17:40:28 UTC. This replaces the numbered index for `{{ArticleContents}}`. No schema changes were needed.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T173649Z-7865362e203f` and `latest` | `sha256:7142c1c94e3fff52e3168e55cc91f83d6c16caf6beb8c96a1b088ca6366324fc` |
| Previous release | `rollback-before-release-20261216T173649Z-7865362e203f` | `sha256:c34672a82d4264b4e51bfb54201b5f0fafb4ebc8ad145ad3be9935f175c32fb3` |

## Verification

- Clean Release build with zero warnings or errors. All 640 .NET tests and 32 browser script tests passed.
- The running image matched the revision and digest, UID 1654, zero restarts and no startup errors. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The anonymous downloads API returned 401.
- [Playboy](https://en.magazedia.com/playboy) revision 71489 added only the marker before the opening paragraph of revision 71464. No save warnings. The title, display title, type and article ID were preserved.
- In Chromium at 320, 390, 900 and 1360 px, all 27 destinations resolved. The fade ended 56% through row two, and Enter on All sections removed the control and exposed the remaining topics. History and Active editions jumps worked. Without JavaScript all 27 links remained visible.
- Published [Article Contents](https://en.magazedia.com/wiki:article-contents) for readers, editors and bots and updated [Formatting](https://en.magazedia.com/wiki:formatting) and [Issue Contents](https://en.magazedia.com/wiki:issue-contents). All 27 pages were current after `python scripts/check_wiki_docs.py prod --publish`. Verified both topic lists and the issue guide cross-link in Chromium. Updated common prompt 34 and batch handoff 9.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T173649Z-7865362e203f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c34672a82d4264b4e51bfb54201b5f0fafb4ebc8ad145ad3be9935f175c32fb3'
```

The previous renderer supports the marker and shows the numbered index. A sustained rollback should also update the instructions for readers and bots to match that behaviour.
