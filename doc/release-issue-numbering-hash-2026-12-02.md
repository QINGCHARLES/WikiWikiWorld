# IssueNumbering with a printed # — release 2026-12-02

Deployed commit `d250d29860c0` at 04:12:28 UTC on 2026-12-02, built from a clean worktree. No schema change. The owner
asked for the deploy so Apartamento could keep the "issue #01" its covers print.

- **What changed:** the hidden `IssueNumbering` infobox value may put ` #` before the example number (`Issue #01`). The
  save warning treats a part in that form as the running number, not a `#` sign; the normalizer writes it. Issue prompt
  20 and `wiki:infobox` describe it.
- Production ran `release-20261202T034025Z-be07b0c19090` ([record](release-issue-titles-2026-12-02.md)).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T041139Z-d250d29860c0` (also `latest`) | `sha256:a83ac25db4c3b533e70a340fe8862ce4e5a2c6f8e68c7f189a80cbe1e9a04eb7` |
| Previous production image (`be07b0c19090`) | `rollback-before-release-20261202T041139Z-d250d29860c0` (pinned on host and in GHCR) | `sha256:4a083599799cd87d0067c2014418a973449d8130fb351b10ee5c51fe15873b06` |

## Verification

- In the release worktree: all 504 .NET tests, `scripts/localization.py check` and `scripts/issue_titles.py --test`
  (59 checks) passed; the copied `appsettings.Development.json` was removed before publishing. Before the commit, the
  warning was run directly against `Issue #01` (passes), `Issue #1` and `№ 1` (warn with the publication's form) and
  `Issue #01` on a publication without the field (warns about the `#`).
- Host `update.sh` matched the repository; the previous image was pinned and the release started by digest.
- Container running as UID `1654`, `restarts=0`, no `fail:`, `crit:` or unhandled-exception log entries; the Magazedia
  cultures, Cinepedia, Fanfare, CRTR, `/outlander`, `/dog-issue-03` and `/apartamento` answered 200 and a missing slug
  404.
- Production Apartamento got `IssueNumbering=Issue #01` (as MaggieTheBot; no warnings, nothing rendered), and
  `Apartamento - № 1 - Spring/Summer 2008` became `Apartamento - Issue #01 - Spring/Summer 2008` at
  `/apartamento-issue-01-spring-summer-2008` (no warnings); both earlier slugs redirect.
- `wiki:infobox` republished; `check_wiki_docs.py prod`: 23 pages, all Current. GHCR `latest` promoted afterwards.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T041139Z-d250d29860c0'
```

Then point `latest` back at `sha256:4a083599799cd87d0067c2014418a973449d8130fb351b10ee5c51fe15873b06` with
`docker buildx imagetools create` on the host. The previous build would report Apartamento's `IssueNumbering=Issue #01`
as malformed on its next save and warn about the `#` in its issue title; neither changes what readers see.
