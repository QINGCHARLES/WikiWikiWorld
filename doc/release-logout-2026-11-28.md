# Log Out fix — release 2026-11-28

Deployed commit `4d9b8974a288` at 8:39 p.m. CST on 2026-11-28 (`2026-11-29T02:39:14Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Log Out works:** the account menu linked to `/Account/Logout`, but no page handled that address, so Log Out returned 404 on production and nobody could sign out. The new `Pages/Account/Logout` signs this browser out on an antiforgery-protected POST and returns to the home page. A GET shows a confirmation button to a signed-in visitor and redirects anyone else home, so another site cannot sign people out with a link or image. API tokens are unaffected.
- The menu item is now a form with a button, styled like the other account-menu items. The account-menu rule in `header.css` gains `.dropdown-menu` so it outranks the generic dropdown button rule in `navigation.css`, which loads later. The confirmation sentence is translated for Arabic and Japanese.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T023800Z-4d9b8974a288` (also `latest`) | `sha256:89f181910cb3c1875d7b49267abd78081a0f813a9c369b6b5825cd5282b578c0` |
| Previous production image (`ca3677c15883`, the ImageSharp removal) | `rollback-before-release-20261129T023800Z-4d9b8974a288` (pinned on host and in GHCR) | `sha256:b4d6e8dee9abdd946bfd64491f789155c73131faf9d233c5072dc6bd70ef8e92` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in); the build and container publish had no warnings.
- On development, signed in as DevvyTheBot: all eight account-menu items, Log Out included, measured the same height, padding, gap and font. A POST to `/Account/Logout` without the antiforgery token returned 400, and a GET showed the confirmation page; both left the session signed in. Clicking Log Out in the menu returned to the home page showing Log In and Contribute; afterwards the Identity cookie was gone, `/playboy/edit` redirected to login and a GET of `/Account/Logout` redirected home. The server log had no errors.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries; the deployed web assembly contains `LogoutModel`.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playboy`, `en.magazedia.com/playboy/history`, `en.magazedia.com/firehose:` and `en.magazedia.com/images/magazedia-share-v1.jpg`; HTTP 404 for a missing slug.
- On production, anonymous `GET /Account/Logout` redirects (302) to `https://en.magazedia.com/` and `POST /Account/Logout` without a token returns 400 (it was 404 before this release). The versioned `header.css` serves the new account-menu rule.
- Not checked on production: signing out from the menu, which needs a signed-in production account.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T023800Z-4d9b8974a288'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b4d6e8dee9abdd946bfd64491f789155c73131faf9d233c5072dc6bd70ef8e92
```

A rollback brings back the 404 on Log Out. No content depends on this release.
