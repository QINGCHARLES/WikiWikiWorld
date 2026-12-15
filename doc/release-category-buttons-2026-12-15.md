# Stable home category buttons

Production started commit `c75130c1dd2e0d2ccec17c697ebb5424ce4ea64c` at 2026-12-15 23:00:09 UTC. Only `home.css` changed. A thin stroke emphasizes the selected label while keeping the same font weight and width across selections.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261215T225717Z-c75130c1dd2e` and `latest` | `sha256:35056f684824f8cb20efa58ec67e465f1a86c5950dddd4d88afbbc8550525514` |
| Previous release | `rollback-before-release-20261215T225717Z-c75130c1dd2e` | `sha256:153547da1a0809d005c8d47806d6e1251ec45e7099d82edbf6ab2ea853fc9f1c` |

## Verification

- The clean Release build had zero warnings and errors. All 635 tests passed.
- Before deployment, switching from All to General Interest on the English homepage shifted five buttons in Chrome at 1516 px. After deployment, every button retained its position within the list and its dimensions in both directions at 1516, 1200, 820 and 390 px.
- The container ran the expected image as UID 1654 with zero restarts and no startup failures, critical errors or unhandled exceptions. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- `python scripts/check_wiki_docs.py prod` reported all 26 pages current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261215T225717Z-c75130c1dd2e'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:153547da1a0809d005c8d47806d6e1251ec45e7099d82edbf6ab2ea853fc9f1c'
```
