# Standalone error page — release 2026-11-29

Deployed commit `ac02e1d0c38a` at 1:40 a.m. CST on 2026-11-29 (`2026-11-29T07:40:24Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Error page renders again:** the shared layout declares `@model BasePageModel`, which resolves the site and content culture, but `ErrorModel` is a plain `PageModel`. Every genuine 500 therefore failed a second time while rendering the error page ("The model item passed into the ViewDataDictionary is of type 'ErrorModel'…"), and the visitor got an empty response. `Pages/Error.cshtml` is now a standalone document, like the culture selector, with its `lang` and direction taken from the UI culture, so it renders even when resolving the site is what failed.
- The page still carries the stock ASP.NET "Development Mode" text; removing it is a separate change.
- Built on `a9775d3` (citation list folding), which another session deployed just before; this release adds only `ac02e1d`. That session's uncommitted edits to `Load.sql`, `Program.cs` and `PublicationHead.cs` were not in the build.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T073942Z-ac02e1d0c38a` (also `latest`) | `sha256:7f5957dc330a0ea0509c21dd7c3dce297107ae8eef82b0def6ac42f52884b5e9` |
| Previous production image (`a9775d32b8ed`, citation list folding) | `rollback-before-release-20261129T073942Z-ac02e1d0c38a` (pinned on host and in GHCR) | `sha256:0a027ba030b5c5cbccc9c4a7b0765925dc3f9b6a22a636d5d48d5fb7b36467a5` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development, `/Error` rendered on `en.`, `ja.`, `ar.` (right to left) and the bare domain. Development shows the developer exception page for real exceptions, so the page was exercised by requesting it directly, which runs the rendering that failed in production.
- The deploy script confirmed production was still on `a9775d32b8ed` before replacing it. Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- Over public HTTPS: `/Error` answered 200 with the standalone page on `en.magazedia.com`, `magazedia.com` and `ar.magazedia.com` (`dir="rtl"`); `magazedia.com/`, `en.magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/` and `en.magazedia.com/playboy-usa-volume-1-issue-1` answered 200; `magazedia.com/wp-login.php` answered the plain 404; a missing slug on `en.` answered the normal 404 page.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T073942Z-ac02e1d0c38a'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:0a027ba030b5c5cbccc9c4a7b0765925dc3f9b6a22a636d5d48d5fb7b36467a5
```

No content depends on this release: after a rollback, genuine 500s render an empty page again.
