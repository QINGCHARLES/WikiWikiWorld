# Folded citation lists and smaller citation marks — release 2026-11-29

Deployed commit `a9775d32b8ed` at 1:38 a.m. CST on 2026-11-29 (`2026-11-29T07:38Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Smaller in-text citation marks:** `sup.citation-ref` (†N) is 0.68em with line-height 0, so it is less prominent and no longer opens up the gap above its line (`css/pages/article.css`).
- **Folded citation lists:** on the article page, a bibliography taller than 1.8 × 20rem shows its first 20rem, faded out, with a "Show all citations" button below (`js/article-view.js`; label from `View.cshtml`, translated in `ar` and `ja`). The button opens the list, removes itself, and moves focus to the first entry that was hidden. Following a †N link to a hidden entry, loading the page with one in the URL fragment, or keyboard focus reaching the hidden part opens the list too. Without JavaScript, and in print, the full list shows.
- The citations help page and `MARKDIG_EXTENSIONS.md` now describe the folding and the lettered back-references from the [previous citation release](release-citation-backrefs-2026-11-29.md).
- Carries the bare-domain 404 release (`b167f94`) and its record, which another session deployed between the two citation releases.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T073724Z-a9775d32b8ed` (also `latest`) | `sha256:0a027ba030b5c5cbccc9c4a7b0765925dc3f9b6a22a636d5d48d5fb7b36467a5` |
| Previous production image (`683d5f7d2532`, the bare-domain 404 release) | `rollback-before-release-20261129T073724Z-a9775d32b8ed` (pinned on host and in GHCR) | `sha256:cdceb3bb2f622d6e47c4a562c4e16a01f19d645da30e8ac6e8ca849397d14b09` |

## Verification

- All 474 .NET tests (`-c Release`) and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development, the Inked article (26 citations) folded from 1873px to 320px. The button opened the list, removed itself and focused entry 5 without scrolling; clicking the in-text `†20` and loading `#cit:20` each opened the list with entry 20 at the top of the view; focusing a visible back-reference left the list folded and focusing a hidden one opened it. In-text marks measured 15px against 22px body text (previously about 18.5px).
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The running image was confirmed to be the previous release before it was pinned, and the release tag was pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0`; no `fail:` lines in the log after start.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/inked` and `en.magazedia.com/playboy-usa-volume-1-issue-1`; HTTP 404 for a missing slug and for `magazedia.com/playboy` (the previous release's fix). In a browser, the live Playboy issue page folded its 34 citations from 3071px to 320px with the button shown.
- GHCR `latest` promoted to the release digest after these checks.
- `python scripts/check_wiki_docs.py prod` reported `wiki:citations` **Behind** (the seed change in this commit); `--publish` updated it to revision 2759, after which all 22 pages were **Current**.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T073724Z-a9775d32b8ed'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:cdceb3bb2f622d6e47c4a562c4e16a01f19d645da30e8ac6e8ca849397d14b09
```

No content depends on this release: after a rollback, bibliographies show in full. The citations help page would then describe folding that no longer happens; republish its previous text only if the rollback is meant to last.
