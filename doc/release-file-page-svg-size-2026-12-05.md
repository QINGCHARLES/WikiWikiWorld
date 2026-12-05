# File page previews for size-less SVGs — December 5, 2026

Production moved to `01e2af23a854` at 1:31 a.m. CST on December 5 (07:31 UTC). The File page preview now gives the image its stored width and height. An SVG with a `viewBox` but no `width` or `height` (for example `file:w-logo`) has no size of its own, and it had collapsed to 0×0 in the preview. The 70vh height cap is now folded into `max-width`, so tall images still shrink in both directions together. There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261205T073056Z-01e2af23a854` and `latest` | `sha256:1a1bccd6b31c56821bcb95df73bf9a6b8bd53986a8110df5f0e2e0c19ceff437` |
| Previous active image (`20afa509daa5`, File page filename) | `rollback-before-release-20261205T073056Z-01e2af23a854` (pinned on host and in GHCR) | `sha256:7fdb7e59a5f2db30f2e13623cef425b86b9465579404e2d701db702f83f152cc` |

## Verification

- In a clean worktree of the release commit, the Release build had no warnings, all 500 tests passed, and `python scripts/localization.py check` reported nothing missing.
- On development at 1200×800, `file:w-logo` rendered at its stored 181×287. A large cover (7264×9237) was held to 70vh at 440×560, the wide `file:032c-logo` filled the column at 794×228, and a GQ cover rendered at 464×560. At 375×812 the covers and logos fit the screen without horizontal overflow. Every image kept its stored aspect ratio.
- The published Linux x64 image uses the .NET 11 `resolute-chiseled-extra` base. In production it ran as UID 1654 with zero restarts and no error lines at startup.
- The English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector, English Cinepedia, `/stern`, `file:w-logo` and `file:032c-logo` returned HTTP 200. In production `file:w-logo` rendered at 181×287.
- `python scripts/check_wiki_docs.py prod` reported all 23 pages **Current**.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261205T073056Z-01e2af23a854'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7fdb7e59a5f2db30f2e13623cef425b86b9465579404e2d701db702f83f152cc
```
