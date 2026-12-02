# Issue-title warning and hidden IssueNumbering — release 2026-12-02

Deployed commit `be07b0c19090` (code from `216b452`) at 03:41:19 UTC on 2026-12-02, built from a clean worktree. No
schema change. The owner asked for the deploy after the live renames ([issue-title-renames-2026-12-02.md](issue-title-renames-2026-12-02.md)).

- **Issue-title save warning:** `ArticleSaveWarnings.FindInIssueTitle` warns (API and editor) when an issue article's
  title breaks `Publication - № N - Vol. X Issue Y - Date`. It looks up the issue's publication (infobox link, else the
  title's publication part) and honours its `IssueNumbering`.
- **Hidden infobox fields:** a schema field can be `Hidden`: checked on save, never rendered, and an infobox with only
  hidden fields renders nothing. Magazedia's `Publication` type gains `IssueNumbering` (format: a word and an example
  number, such as `Issue 01`).
- Production ran `release-20261201T184041Z-03c7e982bf46`. The other commits since are documentation, prompts and
  `scripts/`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T034025Z-be07b0c19090` (also `latest`) | `sha256:4a083599799cd87d0067c2014418a973449d8130fb351b10ee5c51fe15873b06` |
| Previous production image (`03c7e982bf46`, display-title warning) | `rollback-before-release-20261202T034025Z-be07b0c19090` (pinned on host and in GHCR) | `sha256:598e20cdd73528f6a439d6c07586a98fc3d9955e4ada9c4998feb0bf9f202af4` |

## Verification

- In the release worktree: all 504 .NET tests, `python scripts/localization.py check` and `scripts/issue_titles.py
  --test` (56 checks) passed. The copied `appsettings.Development.json` was removed before publishing.
- On development (1 December): the warning flagged every legacy form tried and passed every compliant title; all 630
  titles the rename plan proposed passed it. With `IssueNumbering=Issue 01` on Outlander, `Issue 02` passed, `Issue 2`
  and `№ 2` warned, and `Issue 01` on a publication without the field still warned. The Outlander page showed no
  infobox, and a malformed value (`Issue`) produced an infobox warning.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`). The previous image was pinned and
  the release pulled before the old container stopped; the release started by digest.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- Over public HTTPS: `magazedia.com/`, `en.`, `ja.` and `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`,
  `crtr.world/`, `/eye`, `/number-5`, `/outlander` and `/11-freunde-no-155-october-2014` answered 200; a missing slug
  404; `/eye-magazine` 302 to `/eye`.
- Production Outlander now has a hidden-only `{{Infobox Publication IssueNumbering=Issue 01}}` (as MaggieTheBot). The
  save returned no warnings (the previous build would have reported `IssueNumbering` as an unknown field) and the page
  shows no infobox. Its issues keep `Outlander - Issue 01` and `Issue 02`.
- `python scripts/check_wiki_docs.py prod`: `wiki:infobox` was Behind and was published with `--publish`; then 23
  pages, all Current.
- GHCR `latest` promoted to the release digest after these checks.
- **Not verified in production:** the issue-title warning on a live issue save; no issue article was edited to provoke it.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T034025Z-be07b0c19090'
```

Then point GHCR `latest` back at the previous digest (the production host has Buildx and package write access):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:598e20cdd73528f6a439d6c07586a98fc3d9955e4ada9c4998feb0bf9f202af4
```

After a rollback, Outlander's page would show an "IssueNumbering: Issue 01" row, because the previous build renders
unknown infobox keys; remove that infobox first, or accept the row until the next deploy.
