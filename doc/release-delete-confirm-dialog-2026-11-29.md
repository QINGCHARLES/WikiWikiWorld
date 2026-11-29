# Delete confirmation dialog — release 2026-11-29

Deployed commit `74eed6671887` at 12:42 a.m. CST on 2026-11-29 (`2026-11-29T06:42:18Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Delete confirmation:** the article menu's Delete item, the editor's delete link and the `/{slug}/delete` page's button now open one modal "Delete …?" dialog (`Pages/Article/_DeleteArticleDialog.cshtml`, `js/confirm-dialog.js`, `css/components/confirm-dialog.css`). Cancel has focus, so Enter and Esc back out; only the dialog's own Delete button posts the soft delete. Before this release the confirmation page looked like the action, and one click on its button deleted the article. Without JavaScript the links still lead to the page and its form.
- The release also carries prompt-only commits since the previous release (common 11, issue 12, magazine 31).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T064137Z-74eed6671887` (also `latest`) | `sha256:64a2f3465ea4d025368d11f2380bc2c5756dcd8b2747f2ff8728eb378bbc71a1` |
| Previous production image (`c5039ee7ac0c`, the IssueContents Kind label) | `rollback-before-release-20261129T064137Z-74eed6671887` (pinned on host and in GHCR) | `sha256:ba7a612faaaa87f1d365da7eb36568ddd49bebd4c7d4bc7c59bb03bbae1d0bfd` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in). The dialog reuses existing translated strings.
- On development, signed in as DevvyTheBot with a throwaway article: the menu item opened the modal without navigating and closed the menu; Enter on the focused Cancel and Esc each closed it and the article remained; the `/delete` page's button opened the dialog instead of posting; confirming deleted the article, returned to the home page, and the article then answered 404. The editor's dialog renders outside its form and posts to the article's `/delete` address.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0`.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playgirl-1955-1957` and `en.magazedia.com/playboy-usa-volume-1-issue-1`; HTTP 404 for a missing slug. `confirm-dialog.css` and `confirm-dialog.js` are served.
- GHCR `latest` promoted to the release digest after these checks.

## Existing errors found during this check

The log held 218 failed requests within 30 minutes of start (654 `fail:` lines, three per request), not caused by this release: any path other than `/`, `/robots.txt` and `/sitemap.xml` on the bare culture-selector domain `magazedia.com` (for example `https://magazedia.com/playboy`) throws "No culture specified in URL and no default culture configured for site: 1" in `SiteResolverService.ResolveSiteAndCulture`, and the error page then fails to render with a model-type mismatch, so the visitor gets a 500. `SiteResolverService` has not changed since `c61b893`. Earlier release checks ran too soon after start to see crawler traffic on that domain.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T064137Z-74eed6671887'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ba7a612faaaa87f1d365da7eb36568ddd49bebd4c7d4bc7c59bb03bbae1d0bfd
```

No content depends on this release: after a rollback, the delete controls go to the confirmation page as before.
