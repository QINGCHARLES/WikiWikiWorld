# Issue title renames — production, 2026-12-02

The owner approved applying the issue-title convention (`Publication - № N - Vol. X Issue Y - Date`; issue prompt 19,
section 2) to the live English Magazedia after reviewing the dry run. Code and prompts: commit `216b452`.

## What ran

- **Snapshot:** after MaggieTheBot was stopped (last save 02:27 UTC) and `216b452` was pushed, every article in the
  sitemap was read through the API (1,901 articles) and planned with `scripts/normalize_issue_titles.py plan prod`.
- **Plan:** 635 issue articles: 462 ready, 78 already compliant, 95 left for the owner's review (59 former names or
  separate series, 21 designations the script could not settle, 15 seasons crossing New Year with one printed year).
  30 publication titles drop "(magazine)".
- **Held:** `outlander-issue-01` and `outlander-issue-02` keep their titles. Outlander gets the hidden
  `IssueNumbering=Issue 01` override once the build that hides the field is deployed; production still renders unknown
  infobox keys as rows.
- **Applied** as MaggieTheBot with `apply prod`, reason "Normalize issue title to the house convention (issue prompt
  19, section 2)": a canary of three (`11-freunde-no-155-october-2014`,
  `2600-the-hacker-quarterly-volume-29-no-2-summer-2012`, `eye-magazine`), then the rest. 490 renamed (460 issues,
  30 publications), 0 failed. Each article was re-read first; text was never changed. Log:
  `.local/issue-titles/apply-prod.log`; plan: `.local/issue-titles/plan-apply.json` (both Git-ignored).
- At the owner's request `#5 (magazine)` went to `/number-5` instead of the bare `/5`.
- **Correction:** the parser read "Wired (Germany) (Issue 01/2013)" as a double issue and renamed it
  `Wired (Germany) - № 1-2013`. "01/2013" is issue 1 of 2013, so it was renamed again to
  `Wired (Germany) - Issue 1 - 2013` (`/wired-germany-issue-1-2013`; both earlier slugs redirect), and the parser now
  reads a number and year joined by a slash as numbering that restarts each year. No other renamed title had the form.
- **Printed numbering:** after checking the covers, the owner chose the printed form for four magazines. DOG, SKIN and
  The Work Magazine got `IssueNumbering=Issue 01` and their issues became `DOG - Issue 03` (`/dog-issue-03`, with
  `{{Subtitle The Dalmatian}}` added because the name left the title), `SKIN - Issue 08` (`/skin-issue-08`) and
  `The Work Magazine - Issue 05` (`/the-work-magazine-issue-05`); every earlier slug redirects. Apartamento prints
  "issue #01", which needs `IssueNumbering=Issue #01` and the build that accepts a `#`. Minchō, Wired (Germany), YOKE,
  Smith Journal (Volume Two) and Elle (Brazil) (Volume 8) keep their convention titles.

## Verification

- 25 random renames: the new slug serves the new title, and the old slug answers 302 to the new one.
- All 30 renamed publication pages answer 200.
- Container: running, no restarts, no `fail:`, `crit:` or unhandled-exception log lines in the 40 minutes covering the
  run.

## Undoing

Every rename is an ordinary revision. To undo one, `PUT` the plan entry's `title` and `display` back with
`NewUrlSlug` set to its old `slug`; the new address then redirects to the old one. Cover file articles were not renamed,
so image references are unaffected.
