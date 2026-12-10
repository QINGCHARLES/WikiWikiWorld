# Issue grid chevrons, December 9, 2026

Production started commit `d35bd9e12138` at 10:57 p.m. CST on December 9 (04:57 UTC on December 10). The release uses the existing database schema.

The `IssuePages` and `CoverGrid` expand buttons now use the same down chevron as the citation expand button. The icon is decorative, and both controls use native disclosures.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261210T045448Z-d35bd9e12138` and `latest` | `sha256:433730d4e21e85c15595a11b1d34cd205c16c28a4017144ae0a5ca9c4d56c71a` |
| Previous release | `rollback-before-release-20261210T045448Z-d35bd9e12138` | `sha256:01922c425908da3a338aacec6e1de477116c028c026305ad3c288c94d2f149f0` |

## Verification

- The clean Release build had zero warnings and errors, and all 518 tests passed.
- Chromium verified the chevron on [Show all 68 pages](https://en.magazedia.com/cinefex-no-22-june-1985#preview) and [Show all 93 issues](https://en.magazedia.com/cinefex) at 1280 px and 390 px. Both disclosures opened with Enter and hid their button with JavaScript disabled.
- The production container ran as UID 1654, with zero restarts and no failure or critical log entries. The English, Japanese, and bare-domain Magazedia home pages and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- `python scripts/check_wiki_docs.py prod` found all 25 help pages current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261210T045448Z-d35bd9e12138'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:01922c425908da3a338aacec6e1de477116c028c026305ad3c288c94d2f149f0'
```
