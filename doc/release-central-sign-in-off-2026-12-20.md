# Central login shipped switched off — release 2026-12-20

Deployed commit `066dfd118389` at 4:13 p.m. CST on 2026-12-20 (`2026-12-20T22:13Z`). It adds the code for one login across every wiki and magazedia.org, on `wikiwikiworld.org`, but leaves it **off**: `CentralSignIn:Authority` is not set, so every host keeps its own login form and its old cookie, and nobody was logged out. See [central-sign-in.md](central-sign-in.md) for the design and the remaining launch steps.

- **Code:** the `central-sign-in` branch, which also carries the registration verification already live since `ad38f01` ([its release](release-registration-2026-12-20.md)) and `main` up to `5a633d2`. The merge keeps that release's rule that confirming an email never replaces an existing login.
- **Schema:** `AddCentralSignIn.sql` was applied first through `deploy/db-update.sh`, with `CheckCentralSignInBefore.sql` as the precheck and `VerifyCentralSignIn.sql` as the verification. It adds the roles Catalogue Viewer and Catalogue Editor and the four OpenIddict tables, all unused while the login is off. Staged under `/home/deploy/db-maintenance/central-sign-in-20261220T220811Z/` with its `run.log`. Backup before the change: `/opt/wiki/data/.db-backups/app.db-20261220T220843Z-hnmag3fb.db`. The host's `db_update.py` differs from the repository's only in a Windows mapped-drive fix, so it was used as is.
- **Production configuration:** unchanged. Turning the login on still needs the certificate for `wikiwikiworld.org` and `www.wikiwikiworld.org`, an `Email:Sites:0` sender for the login site, and the settings in the checklist.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261220T220903Z-066dfd118389` (also `latest`) | `sha256:f479739cca9acde056290d76e7f38880f8704a8850b0cb053bfd93aa298acf1c` |
| Previous production image (`ad38f01ec2ab`, registration verification) | `rollback-before-release-20261220T220903Z-066dfd118389` (pinned on host and in GHCR) | `sha256:14b98169ae2269ca8282facff7fe3d8028e3e4d4c9ce9805cedc8080e68724eb` |

## Verification

- In the release worktree: Release build with 0 warnings and 0 errors; all 692 .NET tests passed.
- Locally, on a copy of the database: all 28 checks of `tests/e2e/central-sign-in.mjs` passed with the login on, including registration with the emailed code through the per-site sender. With the login off, the wiki's own login form signed in with the old cookie names, Register and Forgot password showed their forms, and `/.well-known/openid-configuration`, `/connect/authorize` and `/connect/token` returned 404.
- Database runner: backup, integrity check, foreign-key check and verification passed.
- Container running image `f479739c…` as UID `1654`, `restarts=0`, revision `066dfd1183896aa2f00f3bbbad2028c5df611c2e`, with no `fail:`, `crit:` or unhandled-exception log entries.
- Over public HTTPS: `en.`, `ja.` and `ar.magazedia.com/`, `magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `/Account/Register` and `/Account/ForgotPassword` answered 200; `/api/downloads` answered 401; `/connect/authorize` and `/.well-known/openid-configuration` answered 404. `/Account/Login` showed the local password form and set no new cookie names.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261220T220903Z-066dfd118389'
```

Then point GHCR `latest` back at the previous digest:

```sh
ssh deploy@magazedia.wiki 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:14b98169ae2269ca8282facff7fe3d8028e3e4d4c9ce9805cedc8080e68724eb'
```

The new tables and roles can stay after a rollback; the previous image ignores them.
