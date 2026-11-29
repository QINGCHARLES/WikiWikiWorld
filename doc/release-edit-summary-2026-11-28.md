# Edit summary field — release 2026-11-28

Deployed commit `fd901eb1581a` at 7:53 p.m. CST on 2026-11-28 (`2026-11-29T01:53:46Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Edit summary:** the web article editor (create and edit) has an optional one-line "Edit summary" field above Save. It is stored as the new revision's `RevisionReason`, which History, the Firehose and profile contributions already show. A blank summary keeps each save path's fixed reason ("New article creation", "User edit", "Updated image file and article"). Summaries are trimmed, capped at 500 characters (`CreateEditModel.MaxEditSummaryLength`, enforced by `maxlength` and on the server), never prefilled from the previous revision, and kept on the form when a save fails validation. File revisions keep their fixed reasons; the API, which already required a reason, is unchanged. The label, hint and length error are translated for Arabic and Japanese.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T015227Z-fd901eb1581a` (also `latest`) | `sha256:5dc173d34c454757267369c4dabaee44856ede3df3b0f7563b098dbb4f1a9f78` |
| Previous production image (`caadeee4c9d0`) | `rollback-before-release-20261129T015227Z-fd901eb1581a` (pinned on host and in GHCR) | `sha256:d4ae7d26bf61f57a837e3bb327d778e2e98992818821111e29868c90ba4b5bef` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development, signed in as DevvyTheBot: a new article created with a summary, an edit with the summary blank, and an edit whose summary contained `&` and `<typo>` showed, on History, the typed summary, "User edit" and the escaped plain-text summary respectively. The field was empty on each edit load. A save rejected for empty content kept the summary; a 501-character summary (with `maxlength` removed) was refused without creating a revision. The test article was deleted afterwards.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The deployed `WikiWikiWorld.Web.dll` contains `EditSummary` and `MaxEditSummaryLength`, and the `ja` and `ar` satellite assemblies contain the translated label.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playboy`, `en.magazedia.com/playboy/history` and `en.magazedia.com/firehose:`; HTTP 404 for a missing slug; an anonymous `/playboy/edit` redirects to the login page.
- Not checked on production: the editor form itself, which needs a signed-in account.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T015227Z-fd901eb1581a'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:d4ae7d26bf61f57a837e3bb327d778e2e98992818821111e29868c90ba4b5bef
```

No content depends on this release: after a rollback, summaries already saved stay in History and new web edits go back to the fixed reasons.
