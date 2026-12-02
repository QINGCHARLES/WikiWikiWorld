# Blank fields on article PUT return 400 — release 2026-12-02

Deployed commit `78f98e14b7be` at 4:44 p.m. CST on 2026-12-02 (`2026-12-02T22:44Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Problem:** `PUT api/article/{slug}` with an empty or whitespace-only `Title`, `Text` or `RevisionReason` passed the value to `ArticleRevisionService.UpdateArticleAsync`, whose guard threw an `ArgumentException`. The caller got a 500 with a stack trace. `POST` already rejected blank fields with a 400.
- **Fix:** the PUT handler checks the three fields first and returns `400 Bad Request`: "Title, Text, and RevisionReason are required and cannot be blank." Nothing is saved. Documented in [doc/api.md](api.md).
- Production ran `release-20261202T222007Z-a65cbe6f6cbf` (MediaWiki save warnings).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T224354Z-78f98e14b7be` (also `latest`) | `sha256:19d3b9ea36fb4f9079364c264f134df9bbf70b82df6e12c180cab9886271f61e` |
| Previous production image (`a65cbe6f6cbf`, MediaWiki save warnings) | `rollback-before-release-20261202T224354Z-78f98e14b7be` (pinned on host and in GHCR) | `sha256:e53baa91a984b8258ec13aa5b71295c59cc4b7e39ba02691527ae722d1060ad7` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in, then removed).
- On development, PUT with text of spaces, an empty string or only line breaks, a blank title and a blank revision reason each returned 400; a normal PUT still saved. The test article was deleted.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `a65cbe6` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. `en.magazedia.com`, `magazedia.com` and `/look-in` answered 200.
- On production, a PUT of `look-in` with whitespace-only text returned the 400, and the article's text was unchanged.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T224354Z-78f98e14b7be'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e53baa91a984b8258ec13aa5b71295c59cc4b7e39ba02691527ae722d1060ad7
```

No content depends on this release.
