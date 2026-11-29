# Box sources, cover links and share-image order — release 2026-11-28

Deployed commit `caadeee4c9d0` at 7:39 p.m. CST on 2026-11-28 (`2026-11-29T01:39:46Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Sources footer:** on the article page, a paragraph of citations alone directly after an infobox, `{{IssueContents}}` or `{{IssueCredits}}` block renders inside that box as a footer labelled "Sources" (`MarkDigExtensions/BoxSources.cs`, called by `ArticleRenderer` after citations are numbered). It replaces the stray row of reference marks that used to sit beside or below the box. The contents panel ends in a darker strip. Citation numbering and the bibliography are unchanged. "Sources" is translated for Arabic and Japanese.
- **Cover links:** each resolved `{{CoverCarousel}}` cover links to its file article (`/file:slug`), with a zoom-in cursor on pointer devices. Arrows and dots remain separate buttons; a swipe still scrolls on touch screens.
- **Share image:** an issue shares its front cover, then its header. A publication now shares its header, then its first carousel cover, before the Magazedia card; before this release a publication never used a cover.
- Issue prompt version 8 (same commit) requires a search for later coverage of each issue, reuses the publication article's logo in the display title, and keeps box citation paragraphs to citations only.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T013906Z-caadeee4c9d0` (also `latest`) | `sha256:d4ae7d26bf61f57a837e3bb327d778e2e98992818821111e29868c90ba4b5bef` |
| Previous production image (`3eee5065c43f`) | `rollback-before-release-20261129T013906Z-caadeee4c9d0` (pinned on host and in GHCR) | `sha256:a973d9f83a218b4e2fcce637848d43f68666abc8e74ce0cf6cad520a6f8cd8c4` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development: the Playboy (Macedonia) № 1 article showed four Sources footers (two infoboxes, contents, credits) and no stray citation paragraphs, with the same 39 bibliography entries and 74 reference marks as production. A test publication shared its cover with no header and its header once one was added. In a two-cover carousel the arrow moved to the second cover without leaving the page, and clicking that cover opened its file page. Checked at desktop and phone widths.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playboy` and `en.magazedia.com/032c-no-1-winter-2000`; HTTP 404 for a missing slug.
- Production's Playboy (Macedonia) № 1 page rendered four Sources footers, its cover linked to `/file:cover-of-playboy-macedonia-no-1-october-2010`, 39 bibliography entries and 74 reference marks, and `og:image` on its cover although it now also has a header. The versioned `article.css` served the `.box-sources` rules.
- GHCR `latest` promoted to the release digest after these checks.

## Content updated after the release

As MaggieTheBot through the API, from `scripts/seed_wiki_docs.py` and `doc/issue-credits.md`, each only after confirming its live text still matched the previous seed: `wiki:infobox`, `wiki:issue-contents` and `wiki:issue-credits` describe the Sources footer, and `wiki:cover-carousel` the cover links. All four render.

Before the deploy, the Playboy (Macedonia) № 1 article's display title was changed to `[[Playboy|#|playboy-logo]]\nMacedonia\n№ 1\nOctober 2010`, keeping the header image added in revision 2666.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T013906Z-caadeee4c9d0'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a973d9f83a218b4e2fcce637848d43f68666abc8e74ce0cf6cad520a6f8cd8c4
```

No content depends on this release: after a rollback, box citations show as separate paragraphs again and covers are unlinked.
