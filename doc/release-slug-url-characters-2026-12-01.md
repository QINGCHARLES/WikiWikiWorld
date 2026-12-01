# Slug URL characters — release 2026-12-01

Deployed commit `efc842c73b0e` at 1:10 a.m. CST on 2026-12-01 (`2026-12-01T07:10Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **New and renamed slugs refuse `?`, `#` and `%`:** article paths are written into links and form actions without percent-encoding, so in such a slug the browser reads `?` as a query string, `#` as a fragment and `%` as an escape. The delete and bookmark forms then post to the wrong address; deleting the three GQ seed pages whose slugs were question marks failed this way until the delete page's own form was used with JavaScript off. `ArticleUrlHelper.ContainsUrlBreakingCharacter` is checked by the editor (create, rename, and edit with a new file), by `POST api/article/{slug}`, and by a `PUT` with `NewUrlSlug`. The editor shows a translated message and keeps the form; the API answers `400`. Only a new or changed slug is checked, so an existing one can still be edited; no live slug has these characters.
- Production ran `release-20261130T190305Z-82e1b25bb053`. The other commits since (`72e8d75`, `5744da1`, `f0b19bb`, `6b6959a`, `168a44d`) change only documentation, prompts, `scripts/` and `Load.sql`, none of which is in the image.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261201T070807Z-efc842c73b0e` (also `latest`) | `sha256:a5056e4da88dc606f7e2de4ca287da80caa9a14252cae6c996a327bb0b1f94b7` |
| Previous production image (`82e1b25bb053`, bullet before the site name in page titles) | `rollback-before-release-20261201T070807Z-efc842c73b0e` (pinned on host and in GHCR) | `sha256:d77508936937d29623f45f31cc9a7c2afd0da0e9e82dfa11db4116c35339e3ba` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development: API create with `?`, `#` and `%` (sent percent-encoded) each answered `400`, and a plain slug was created; an API rename to `a?b`, `a#b` and `a%b` each answered `400`, and a plain rename succeeded. In the editor, a create submitted with `?` past the field's browser pattern showed the message and created nothing; a rename to `%x` showed the message with the form kept; an ordinary save with the slug unchanged succeeded.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- Over public HTTPS: `magazedia.com/`, `en.`, `ja.` and `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/` and `en.magazedia.com/mary-beths-bean-bag-world` answered 200; `magazedia.com/wp-login.php` and a missing slug answered 404. `POST api/article/slugcheck-%3F` as MaggieTheBot answered `400` with the new message, and the slug stayed free (404).
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261201T070807Z-efc842c73b0e'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:d77508936937d29623f45f31cc9a7c2afd0da0e9e82dfa11db4116c35339e3ba
```

No content depends on this release: after a rollback, the editor and API accept these characters in slugs again.
