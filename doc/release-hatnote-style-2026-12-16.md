# Article hatnote styling

Production started `e678bc19bd1f3816f7f5fed05fca66a96b4d473a` at 2026-12-16 07:52:31 UTC. This combines GitHub commit `a252a3e4cca973df5c8027621c977acd4ab41746` with the deployed Google Favorites footer from `6b3ef3d3677a8a78eb1ec48596f906d49e697fe8`. Only the article and Carbon stylesheets changed from the previous release.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T074914Z-e678bc19bd1f` and `latest` | `sha256:3c9de953e552dfed71ec39990a05cf005a7d709c681e5d1db2bb498b23dc882c` |
| Previous release | `rollback-before-release-20261216T074914Z-e678bc19bd1f` | `sha256:1cd6271cfbe5c94cb9003a1bed846673c8b93d3e2e745d3c70b37dadc84eb39c` |

## Verification

- The clean Release build had zero warnings and errors. All 635 tests passed.
- Chrome compared the [VIP hatnote](https://en.magazedia.com/vip-singapore) with the [032c upload prompt](https://en.magazedia.com/032c-no-1-winter-2000) at 390 and 1350 px in both themes. Background, shadow, padding and link color matched. The note retained italics and its original link and fit without horizontal overflow.
- The expected image ran as UID 1654 with zero restarts and no startup failures, critical errors or unhandled exceptions. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- `python scripts/check_wiki_docs.py prod` reported all 26 pages current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T074914Z-e678bc19bd1f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1cd6271cfbe5c94cb9003a1bed846673c8b93d3e2e745d3c70b37dadc84eb39c'
```
