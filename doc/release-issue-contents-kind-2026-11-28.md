# IssueContents Kind label — release 2026-11-28

Deployed commit `c5039ee7ac0c` at 10:56 p.m. CST on 2026-11-28 (`2026-11-29T04:56:34Z`), built from a clean worktree of that commit. The release requires no schema change. Rollback is safe for content only after the one article using `Kind` is changed back (see Rollback).

- **Kind:** `{{IssueContents}}` entries accept `Kind=`, a genre or department tag printed with the entry, such as the 1953 *Playboy*'s "MISS GOLD-DIGGER OF 1953—*article*". It renders as `p.issue-contents-kind`, a small lime label above the title, and the page figure moves down a row to stay level with the title (`MarkDigExtensions/IssueContents.cs`, `wwwroot/css/components/issue-contents.css`). Such tags previously went in `Description` and rendered as a lowercase subtitle.
- Issue prompt version 11 (same commit) uses `Kind` for these tags and starts a translation line with the kind.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T045556Z-c5039ee7ac0c` (also `latest`) | `sha256:ba7a612faaaa87f1d365da7eb36568ddd49bebd4c7d4bc7c59bb03bbae1d0bfd` |
| Previous production image (`4db1714035fe`, the centred subtitle) | `rollback-before-release-20261129T045556Z-c5039ee7ac0c` (pinned on host and in GHCR) | `sha256:b42df26b3ba10d1f94ac06de157ae50f2959e3d8583fa52fbedff0009abda20a` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development, a test article rendered the 13 *Playboy* (USA) contents entries with `Kind` labels and page figures level with the titles, plus a sectioned entry with kind, description, credit and translation, and a featured section with and without kinds. The test article was deleted afterwards.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, both *Playboy* issue articles; HTTP 404 for a missing slug. *Playboy* (Macedonia) № 1's contents still rendered with no error and all 24 translations. The versioned `issue-contents.css` served the `.issue-contents-kind` rules.
- GHCR `latest` promoted to the release digest after these checks.

## Content updated after the release

As MaggieTheBot through the API:

- *Playboy* (USA) Volume 1, Issue 1: the 13 contents tags moved from `Description` to `Kind` (prompts common 10, issue 11; no warnings). The page shows 13 kind labels, no descriptions and no error.
- `wiki:issue-contents` from `scripts/seed_wiki_docs.py`, after confirming its live text matched the previous seed.

## Rollback

First change `Kind=` back to `Description=` in the *Playboy* (USA) Volume 1, Issue 1 contents block, or the previous release shows that block as an error box. Then:

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T045556Z-c5039ee7ac0c'
```

Point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b42df26b3ba10d1f94ac06de157ae50f2959e3d8583fa52fbedff0009abda20a
```
