# ImageSharp removal — release 2026-11-28

Deployed commit `ca3677c15883` at 8:16 p.m. CST on 2026-11-28 (`2026-11-29T02:16:28Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **ImageSharp removed:** `SixLabors.ImageSharp.Web` 3.2.0 and the `AddImageSharp()`/`UseImageSharp()` registrations are gone, and with them ImageSharp 3.1.11 and its four high and two moderate advisories (GHSA-j3p4-wp97-rph4, GHSA-j9gm-c75j-xc9q, GHSA-jjfr-hcj7-qf5w, GHSA-v76p-62qx-wwq2, GHSA-gwg2-r3hj-4w44, GHSA-wmxv-xphr-5c9g). The patched releases (ImageSharp 3.2.0, ImageSharp.Web 3.3.0) add an MSBuild licence check that fails Release builds without a Six Labors licence key; the owner chose removal because nothing used the library. Its only feature was query-string resizing (`?width=` and similar) of `wwwroot` files: no code generated such URLs and no current article in development or production contained one (production checked read-only with `sqlite3 -readonly`). Uploads never used ImageSharp. Static and uploaded files are served unchanged, and a resize query now returns the original file.
- Also in this build: the issue-writing procedure `prompts/write-issue.md` and its `prompts/README.md` entry (`f05b672`); no application effect.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T021455Z-ca3677c15883` (also `latest`) | `sha256:b4d6e8dee9abdd946bfd64491f789155c73131faf9d233c5072dc6bd70ef8e92` |
| Previous production image (`fd901eb1581a`, the edit summary release) | `rollback-before-release-20261129T021455Z-ca3677c15883` (pinned on host and in GHCR) | `sha256:5dc173d34c454757267369c4dabaee44856ede3df3b0f7563b098dbb4f1a9f78` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in). The build and container publish produced no warnings, and `dotnet list package --vulnerable --include-transitive` reports no vulnerable packages.
- On development: the Playboy article's three images loaded; `/images/magazedia-share-v1.jpg` and `/sitefiles/1/globe.png` returned 200 with their image types and `public, max-age=2592000`; `?width=10` returned the original 34,936 bytes; the server log had no errors.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The deployed `WikiWikiWorld.Web.deps.json` has no SixLabors entries, `/app/SixLabors.ImageSharp.dll` is absent, and the web assembly still contains the edit summary field.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playboy`, `en.magazedia.com/playboy/history` and `en.magazedia.com/firehose:`; HTTP 404 for a missing slug. `en.magazedia.com/images/magazedia-share-v1.jpg` (with and without `?width=10`, both the original 34,936 bytes) and `/sitefiles/1/logo.svg` returned 200 with the right content types.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T021455Z-ca3677c15883'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:5dc173d34c454757267369c4dabaee44856ede3df3b0f7563b098dbb4f1a9f78
```

A rollback restores the vulnerable ImageSharp 3.1.11. No content depends on this release.
