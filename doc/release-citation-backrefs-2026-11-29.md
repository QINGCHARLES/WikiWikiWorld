# Citation back-references and title spacing — release 2026-11-29

Deployed commit `7b6247a84475` at 1:27 a.m. CST on 2026-11-29 (`2026-11-29T07:27Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Space after citation titles:** the page prettifier (`InlineAwarePrettyFormatter`) trimmed trailing whitespace from text in blocks that mix prose with block children, so a citation entry, which holds its "Referenced by" line in a `div`, rendered "…(primary source).*Playboy*". Text followed by an inline element now keeps its whitespace. The same fix applies to any list item holding a nested list.
- **Lettered back-references:** under each citation, the links back to its uses in the text read a, b, c… (then aa, ab…) instead of repeating `†N` with superscript counts.
- **Citation list styles** (`css/pages/article.css`): back-references on their own line in small muted sans type, muted list numbers, space between entries, and a highlight on the citation or in-text mark a link lands on.
- Carries `7b6247a`, the record of the previous release.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T072510Z-7b6247a84475` (also `latest`) | `sha256:a78be9b9a5ab6cda2f7fe60d688718843ba10f704ad6681a8c03366a3c4295e6` |
| Previous production image (`74eed6671887`, the delete confirmation dialog) | `rollback-before-release-20261129T072510Z-7b6247a84475` (pinned on host and in GHCR) | `sha256:64a2f3465ea4d025368d11f2380bc2c5756dcd8b2747f2ff8728eb378bbc71a1` |

## Verification

- All 474 .NET tests (`-c Release`) and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in). No new strings.
- On development, the Inked article's citations showed the restored space, lettered back-references, and the highlight in both directions (back-reference to the in-text `†12`, and the reverse).
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0`; no `fail:` lines in the log after start.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/inked` and `en.magazedia.com/playboy-usa-volume-1-issue-1`; HTTP 404 for a missing slug. The Playboy issue page serves `(primary source)</em>. <em>Playboy</em>` and back-references `a`–`d`.
- GHCR `latest` promoted to the release digest after these checks.
- `python scripts/check_wiki_docs.py prod`: 22 pages, all **Current**.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T072510Z-7b6247a84475'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:64a2f3465ea4d025368d11f2380bc2c5756dcd8b2747f2ff8728eb378bbc71a1
```

No content depends on this release: after a rollback, citations render as before.
