# Issue layout warnings and the Playboy (Argentina) repair — release 2026-12-02

Deployed commit `abe63f71641d` at 10:57 a.m. CST on 2026-12-02 (`2026-12-02T16:57Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

## What happened

A Gemini Neon batch, run on the owner's PC through `MaggieTheBot` with the helper `.local/issue-work/publish_issue.py`, created Playboy (Argentina) issues № 38 to № 91 (52 articles, 10:02–16:54 UTC). It broke the issue prompt in four ways, and no save warned about any of them:

- **Display title:** only the second ` - ` part of the title (`№ 81`), so the heading did not name the magazine; the third part (`September 2012`) became the revision reason.
- **`## References`** above `{{Citations}}`, which prints its own heading.
- **IssueContents** near the end of the article under `## Contents` or `## Table of contents`, instead of at the end of the lead.
- **IssueCredits** last, under `## Masthead and credits`, with no text to float beside.

The owner stopped the batch. Issues № 25 to № 37, made earlier, were correct.

## The release

- Saves now warn (API and editor; `ArticleSaveWarnings.Layout.cs`) about a heading directly above `{{Citations}}`, `{{IssueContents}}` or `{{IssueCredits}}`; on issue articles, an IssueContents block after the first section heading and an IssueCredits box with no paragraph after it (its own citations may come first); and an issue display title that does not start with its publication's display title, or its title when it has none. `ArticleRevisionService.FindIssuePublicationAsync` replaces `FindIssueNumberingAsync` and returns the publication's title, display title and `IssueNumbering` from the same single query.
- Run over all 2,652 live articles before release, the rules flagged only the 52 Gemini issues, plus two genuine `## References` headings above `{{Citations}}` (`metal-hammer`, `sneaker-freaker`). A first version of the credits rule also flagged 14 correct issues whose credits box is followed by its own `{{Citation}}`. It now skips those, and flags none of them.
- The credits box was not misplaced by CSS: at 1100 and 1380 px it lines up with the infobox and cover carousel. It looked stranded only because its section was empty. No CSS changed.

## The repair

All 52 articles were repaired through `MaggieTheBot` with `--prompts skip`, one revision each, after the release was live. Each article was checked against its revision Id before saving:

- the display title became the publication's (`[[Playboy|#|playboy-logo]]` and `Argentina`) followed by each designation part on its own line;
- the heading above `{{Citations}}` was deleted;
- IssueContents moved to the end of the lead and IssueCredits after the first paragraph of the first section, each with any citations straight after it and without its extra heading.

A check confirmed that each new text held exactly the old lines minus the three dropped headings. Every save came back with no warnings under the new rules. All 65 current Playboy (Argentina) issue pages then showed the logo heading, with no `References`, `Contents`, `Table of contents` or `Masthead and credits` heading and no raw directive.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T165643Z-abe63f71641d` (also `latest`) | `sha256:aa598491a9ce4a069d2efccca750bd6df51870198654d58cb7b8dbdfdd6ac2ed` |
| Previous production image (`d7262bb06b1d`, xx-test off, error page text) | `rollback-before-release-20261202T165643Z-abe63f71641d` (pinned on host and in GHCR) | `sha256:31656f8792f7738ad19c9317a0b8b567883920ff190f32db8e27d22f2b0f25f0` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree.
- On development, copies of the publication, the broken № 81 and the correct № 25 were saved. № 81 drew exactly six warnings, one per mistake; № 25 drew none.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `d7262bb` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. `magazedia.com/`, `en.`, `ja.` and `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/` and `crtr.world/` answered 200.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T165643Z-abe63f71641d'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:31656f8792f7738ad19c9317a0b8b567883920ff190f32db8e27d22f2b0f25f0
```

A rollback removes only the warnings; the repaired articles are content and stay repaired.
