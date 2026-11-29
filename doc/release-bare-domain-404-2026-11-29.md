# Bare-domain 404s — release 2026-11-29

Deployed commit `683d5f7d2532` at 1:30 a.m. CST on 2026-11-29 (`2026-11-29T07:30:30Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Plain 404 on the bare culture-selector domain:** on `magazedia.com`, any page other than the language picker (and the pages that opt in through `AllowsCultureSelectorRootDomain`) threw "No culture specified in URL and no default culture configured for site: 1" in `BasePageModel` and answered 500; the error page then failed as well. Crawlers and attack scanners probing paths such as `/wp-login.php` and `/.env` caused about 200 of these in the half hour after the previous deploy. `BasePageModel.OnPageHandlerExecuting` now ends such requests with a plain-text `Not found.` and status 404, with status-code re-execution switched off because the not-found page needs a content culture too (commit `b167f94`). Sites and subdomains with a culture resolve exactly as before.
- Carries `683d5f7`, the record of the citation back-references release, which another session deployed from `7b6247a` while this fix was being made.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T072950Z-683d5f7d2532` (also `latest`) | `sha256:cdceb3bb2f622d6e47c4a562c4e16a01f19d645da30e8ac6e8ca849397d14b09` |
| Previous production image (`7b6247a84475`, the citation back-references) | `rollback-before-release-20261129T072950Z-683d5f7d2532` (pinned on host and in GHCR) | `sha256:a78be9b9a5ab6cda2f7fe60d688718843ba10f704ad6681a8c03366a3c4295e6` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in). The worktree excluded the other session's uncommitted `Load.sql` change and untracked `RepairUpsideSeedCollision.sql`.
- On development: the bare domain answered a plain 404 for `/playboy`, `/wp-login.php`, `/.env`, `/Search`, `/Account/Login` and an unmatched route; `/`, `/robots.txt`, `/sitemap.xml` and stylesheets answered 200; `en.` and `ja.` pages and the normal not-found page were unchanged; the log had no errors.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries after the checks.
- Over public HTTPS: `magazedia.com/`, `/robots.txt` and `/sitemap.xml` answered 200; `magazedia.com/playboy`, `/wp-login.php`, `/.env` and `/Search` answered 404 with `Not found.`; `en.magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/` and `en.magazedia.com/playgirl-1955-1957` answered 200; a missing slug on `en.` answered the normal 404 page.
- GHCR `latest` promoted to the release digest after these checks.

## Still open

The error page (`Pages/Error.cshtml`) uses `ErrorModel : PageModel`, but the shared layout declares `@model BasePageModel`, so any genuine 500 renders a blank error page. Separate fix.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T072950Z-683d5f7d2532'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a78be9b9a5ab6cda2f7fe60d688718843ba10f704ad6681a8c03366a3c4295e6
```

No content depends on this release: after a rollback, probe paths on the bare domain answer 500 again.
