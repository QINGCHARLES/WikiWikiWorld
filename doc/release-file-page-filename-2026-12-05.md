# File pages without the original filename — December 5, 2026

Production moved to `20afa509daa5` at 1:16 a.m. CST on December 5 (07:16 UTC). File article pages no longer show the uploader's original filename, in the info panel or in the file history. The filename is still stored, and its extension still builds each revision's image URL. The editor and `GET /api/file/{slug}` still show it. The release also carries the logo workflow change from light/dark self-theming SVGs to light/dark pairs (`8b7b6fa`), which is documentation only. There is no schema change.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261205T071416Z-20afa509daa5` and `latest` | `sha256:7fdb7e59a5f2db30f2e13623cef425b86b9465579404e2d701db702f83f152cc` |
| Previous active image (`467c79fd9389`, upload wizard) | `rollback-before-release-20261205T071416Z-20afa509daa5` (pinned on host and in GHCR) | `sha256:e70142c582bd943a5006ba18da5e58a3acd4039542fe032f1ce68457a3987301` |

## Verification

- In a clean worktree of the release commit, the Release build had no warnings, all 500 tests passed, and `python scripts/localization.py check` reported nothing missing.
- On development, `file:thrasher-logo` (four revisions) showed Type, Codec, Dimensions and Size in the panel and no filename anywhere. All five history images loaded.
- The published Linux x64 image uses the .NET 11 `resolute-chiseled-extra` base. In production it ran as UID 1654 with zero restarts and no error lines at startup.
- The English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector, English Cinepedia, `/stern` and `file:thrasher-logo` returned HTTP 200. `file:thrasher-logo` and `file:stern-logo` showed no Filename row and no filename text.
- `python scripts/check_wiki_docs.py prod` found `wiki:display-title` Behind (the seed's logo advice changed in `8b7b6fa`). `--publish` updated it, and all 23 pages were then **Current**.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261205T071416Z-20afa509daa5'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e70142c582bd943a5006ba18da5e58a3acd4039542fe032f1ce68457a3987301
```
