# Lighter issue spread shadows, December 9, 2026

Production started commit `02fcda9bd8b4` at 10:47 p.m. CST on December 9 (04:47 UTC on December 10). The release uses the existing database schema.

The `IssuePages` stylesheet sets the top and bottom cast-shadow sprite layers to 80% opacity.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261210T044440Z-02fcda9bd8b4` and `latest` | `sha256:01922c425908da3a338aacec6e1de477116c028c026305ad3c288c94d2f149f0` |
| Previous release | `rollback-before-release-20261210T044440Z-02fcda9bd8b4` | `sha256:1f86a5fd4351e6ce8955e180481bb5424ed8c86d371b4328a7b774b60df340d3` |

## Verification

- The release contains one CSS change relative to the previous production revision. The clean Release build had zero warnings and errors, and all 518 tests passed.
- Chromium verified 80% opacity on both cast-shadow layers and 100% on the folio and paper-edge layers on the [Cinefex issue preview](https://en.magazedia.com/cinefex-no-22-june-1985#preview).
- The production container ran as UID 1654 with zero restarts and no failure or critical log entries. The English, Japanese, and bare-domain Magazedia home pages and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- `python scripts/check_wiki_docs.py prod` found all 25 help pages current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261210T044440Z-02fcda9bd8b4'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1f86a5fd4351e6ce8955e180481bb5424ed8c86d371b4328a7b774b60df340d3'
```
