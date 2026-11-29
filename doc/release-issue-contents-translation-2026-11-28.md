# IssueContents Translation property — release 2026-11-28

Deployed commit `3eee5065c43f` at 6:44 p.m. CST on 2026-11-28 (`2026-11-29T00:44:47Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- `{{IssueContents}}` sections and entries accept an optional `Translation=`. On an entry it renders as its own line (`p.issue-contents-translation`) after the printed title, description and credit; on a section, as a line inside the `h3` under the printed name. Printed values stay as printed. An older build shows a block that uses the key as an error box.
- Issue prompt version 7 tells writers to use it instead of parentheses inside the printed values (versions 6 and 7 were committed in the same push).
- Also shipped: `75daacc` (home grid in batches of 100 with a Show more pill), `3402f80` (timeline sizes as custom properties, rendering unchanged) and `9dc2ee0` (the home page test updated for `75daacc`'s new `Offset` argument; the test project did not compile without it).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T004400Z-3eee5065c43f` (also `latest`) | `sha256:a973d9f83a218b4e2fcce637848d43f68666abc8e74ce0cf6cad520a6f8cd8c4` |
| Previous production image (`c8b874d98d4b`, tag `release-20261128T043032Z-c8b874d98d4b`, which had no release record) | `rollback-before-release-20261129T004400Z-3eee5065c43f` (pinned on host and in GHCR) | `sha256:c0aa0f2d9e02175014cd8bf816cf1d0cf21f80a92b497656fc2c48c18ca59681` |

## Verification

- All 474 .NET tests (`dotnet test tests/WikiWikiWorld.Web.Tests -c Release`, with the Git-ignored `appsettings.Development.json` copied into the worktree) and `python scripts/localization.py check` passed in the release worktree.
- Before deploying, a development page using `Translation` on a section and on 24 entries rendered at desktop and phone widths.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playboy` and `en.magazedia.com/?offset=100`; HTTP 404 for a missing slug. The versioned `/css/components/issue-contents.css` served the `.issue-contents-translation` rules.
- GHCR `latest` promoted to the release digest after these checks.

## Content updated after the release

As MaggieTheBot through the API:

- `wiki:issue-contents` now documents `Translation`, from `scripts/seed_wiki_docs.py`.
- [*Playboy* (Macedonia) № 1](https://en.magazedia.com/playboy-macedonia-no-1-october-2010) moved its 24 contents translations from parentheses into `Translation`. The page renders 31 entries, 24 translation lines and no error box.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T004400Z-3eee5065c43f'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:c0aa0f2d9e02175014cd8bf816cf1d0cf21f80a92b497656fc2c48c18ca59681
```

After a rollback, the converted article's contents block shows as an error box, because the older build rejects the `Translation` key. Revert that article to revision 2662 (`2026-11-29T00:15:47Z`, translations in parentheses) through its history, or redeploy this release.
