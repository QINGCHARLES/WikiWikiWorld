# xx-test off, error page text, Load.sql removed — release 2026-12-02

Deployed commit `d7262bb06b1d` at 10:37 a.m. CST on 2026-12-02 (`2026-12-02T16:37Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **`xx-test` is off in production** (`d4d3cac`): `xx-test.magazedia.com` is no longer one of Magazedia's production domains, so the existing unknown-host rule answers it with a `308` to the same path on `en.magazedia.com`, and `xx-test.magazedia.wiki` follows through the `.wiki` mapping. The culture picker on `magazedia.com` no longer lists it. Development keeps `xx-test`. The DNS record and the certificate's `xx-test` names are unchanged; the only production page on that culture was the owner's user page, which stays in the database.
- **Error page text** (`ef264d4`): the standalone error page no longer shows the stock ASP.NET "Development Mode" paragraphs that told visitors how to switch the server to the Development environment. It keeps the heading, the message and the request ID. The five translations were removed from the Arabic and Japanese resources.
- **`Load.sql` removed** (`d7262bb`): the seed script no longer loaded against the current schema, and a rebuild restores `app.db` from a backup. `doc/server-rebuild.md` says so. The file was not in the image, so this part changes nothing in production.
- **HTTP 500 reporting** needed no change: `LogWebErrorReporter` (since `8b4ac77`, 2026-11-29) already sends every HTTP 500 to `https://log.iloverats.lol/api/logevent`, and the production container has `LogWeb__ApiKey` set. See "HTTP 500 reporting" in [PROJECT.md](../PROJECT.md).
- Production ran `release-20261202T113925Z-1595b50d7271`. The other commits since (`bf20778`, `9d55782`) are documentation only.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T163534Z-d7262bb06b1d` (also `latest`) | `sha256:31656f8792f7738ad19c9317a0b8b567883920ff190f32db8e27d22f2b0f25f0` |
| Previous production image (`1595b50d7271`, File slugs without the `file:` prefix) | `rollback-before-release-20261202T163534Z-d7262bb06b1d` (pinned on host and in GHCR) | `sha256:03b9a406da9a0b63ee1095b0ed31d3b3ca5afa59dd5ab6e1c7c90d51e606eda8` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in). `appsettings.Production.json` parsed as JSON.
- On development, `/Error` rendered with only the heading, message and request ID on `en.` and on `ar.` (`dir="rtl"`).
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`). The deploy confirmed production was still on `1595b50` before pinning it and pulling the release tag.
- Container running as UID `1654` with `restarts=0`, zero `fail:`, `crit:` or unhandled-exception log entries, and `LogWeb__ApiKey` present.
- Over public HTTPS: `magazedia.com/`, `en.`, `ja.` and `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/` and `en.magazedia.com/gq-usa` answered 200; `magazedia.com/wp-login.php` answered 404. `xx-test.magazedia.com/` and `/@QINGCHARLES` answered `308` to the same paths on `en.magazedia.com` (both 200), and `xx-test.magazedia.wiki/` ended on `en.magazedia.com/`. The `magazedia.com` culture picker no longer mentions `xx-test`. `/Error` on `en.` and `ar.` showed no Development text.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T163534Z-d7262bb06b1d'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:03b9a406da9a0b63ee1095b0ed31d3b3ca5afa59dd5ab6e1c7c90d51e606eda8
```

No content depends on this release: after a rollback, `xx-test.magazedia.com` serves its culture again and the error page shows the Development text again.
