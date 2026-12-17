# Multi-item side-by-side `{{Image}}` rows

Production started `3bc8dfc2f5950302e6828f0d59c85a7e994527e5` on December 16, 2026 at 23:51 CST (December 17 at 05:51 UTC). No schema change was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261217T054737Z-3bc8dfc2f595` and `latest` | `sha256:bb0ec617a324233efcc667b4e3e7caf52745f7afc2a447f44eca84a9645b7019` |
| Previous release | `rollback-before-release-20261217T054737Z-3bc8dfc2f595` | `sha256:c145bce75697beb4a6d6bd4fb3c5e36da2ab5d4c3ba65d82959324d53f6c45c8` |

## Verification

- Built and tested from a clean detached worktree based on `b3bf67e` (cherry-picking `e363666`). Release build passed with 0 warnings and 0 errors; all 652 .NET tests passed (including 3 new multi-image row tests in `ImageExtensionTests`).
- Visually verified on development (`https://en.magazedia.com.localhost:7126/image-row-demo`) across plain diptych, breakout with border + shared caption, and paper frame with top captions.
- Verified running container digest and revision, UID 1654, zero restarts, and zero startup/runtime errors. `en.magazedia.com`, `ja.magazedia.com`, `magazedia.com`, and `en.cinepedia.wiki` returned HTTP 200; `/api/downloads` returned 401.
- Updated issue prompt 35 (`prompts/magazedia-issue.md`, `prompts/README.md`), `MARKDIG_EXTENSIONS.md`, `doc/api.md`, and `scripts/seed_wiki_docs.py`.
- Published live updates with 0 warnings and verified live rendering on [wiki:images](https://en.magazedia.com/wiki:images), [wiki:formatting](https://en.magazedia.com/wiki:formatting), and [Dazed & Confused - Issue 3 - 1992](https://en.magazedia.com/dazed-and-confused-issue-3-1992) (displaying the *Get Lively!* cassette sleeves side-by-side in `.article-image__row`).

## Rollback

The previous single-line `ImageBlockParser` does not parse multi-line `{{Image ... |~| ...}}` blocks. If rolling back, revert any live articles using multi-item `{{Image}}` rows (including `dazed-and-confused-issue-3-1992`) and restore the previous `wiki:images` and `wiki:formatting` revisions.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261217T054737Z-3bc8dfc2f595'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c145bce75697beb4a6d6bd4fb3c5e36da2ab5d4c3ba65d82959324d53f6c45c8'
```
