# Issue title renames, second pass — production, 2026-12-04

The 2 December pass ([issue-title-renames-2026-12-02.md](issue-title-renames-2026-12-02.md)) found issues only by their `{{Eyebrow …ISSUE}}` line, so it skipped every stub that has an `{{Infobox PublicationIssue}}` and no Eyebrow. About 290 issues kept titles in the older `Name (date)` form, and grids mixed the two forms. `scripts/normalize_issue_titles.py` now recognises an issue by either marker, the same test `scripts/cover_grid_worklist.py` uses. CoverGrid follows renamed issues since `release-20261204T020049Z-0e0ce1c8ef26` ([release-cover-grid-renames-2026-12-04.md](release-cover-grid-renames-2026-12-04.md)), so renaming no longer breaks grid tiles.

## What ran

- **Plan:** `plan prod` read 3,794 articles: 2,448 issues. 2,035 already followed the convention, 282 were ready and 131 had problems.
- **Held back from the ready set (37):** every entry whose title already had the convention form. Applying them would have changed only a slug (`cereal-magazine-vol-6-2014` to `cereal-vol-6-2014`, the just-merged `dazed-december-2011`), changed "Issue N - year" titles to "№ N" (undoing the 2 December Wired (Germany) correction), or changed display titles in doubtful ways picked up from the publication article ("Época (Brazil)" to "Época", "Huffington.", "office", Outlander). They are marked `held` in the plan.
- **Applied** as MaggieTheBot with reason "Normalize issue title to the house convention (issue prompt 24, section 2)": a canary of three (`the-new-york-times-magazine-july-21-1974`, `bloomberg-businessweek-october-25-31-2010`, `vogue-uk-december-2001`), then the rest. 245 renamed across 152 publications, 0 failed, no issue-title warnings. Text was never changed. Log: `.local/issue-titles/apply-prod-20261204.log`; plan: `.local/issue-titles/plan-20261204-apply.json`; report: `.local/issue-titles/report-20261204.html` (all Git-ignored).

## Left for the owner (60 old-style titles)

- 27 whose title names a publication other than the linked article: a former name or a separate series (*Advertising Age* / *Ad Age*, *Dazed & Confused* / *Dazed*, *Cincinnati* / *Cincinnati Magazine*). Issue prompt 24 keeps a significant former name in the title.
- 25 designations the parser could not settle (*125 Magazine (Issue 17, Religion)*, *Baumeister (B11, November 2015)*, *Cinefex № 1*, *Edge Issue No. 1*). One is a duplicate: `bloomberg-businessweek-december-8-14-2014` and `bloomberg-businessweek-8-14-december-2014` were the same issue, the 85th Anniversary Issue with split-run covers. They were merged on 4 December into `bloomberg-businessweek-8-14-december-2014`, which now shows both covers (the AK-47 and the pill); the other slug is a redirect, and the duplicate grid line was removed.
- 8 winter seasons printed with one year.

The other 71 problem entries already have convention titles; most are former-name questions.

## Verification

- 20 random renames: the new slug answers 200 and the old slug 302 to it.
- Grids for The New York Times Magazine, The New Yorker, Bloomberg Businessweek, ZEITmagazin, Time and New York: no "Missing Article" tiles; the only old-style caption left is the held Bloomberg Businessweek duplicate. The New York Times Magazine grid now shows dates only, since every caption starts with the publication name.
- Container `wikiwikiworld`: up, no `fail:`, `crit:` or unhandled-exception log lines during the run.

## Undoing

As for the first pass: `PUT` the plan entry's `title` and `display` back with `NewUrlSlug` set to its old `slug`.

## Missing Eyebrows

The same stubs had no Eyebrow, so their pages showed no "Magazine Issue" label. `scripts/add_issue_eyebrows.py` adds the issue Eyebrow matching the publication's type (issue prompt 24, section 8) directly after a leading ShortDescription, or at the top of the text, and changes nothing else. The slug list was every article in the plan's snapshot with an `{{Infobox PublicationIssue}}` and no Eyebrow line (322, at their slugs after the renames above).

- All 322 belong to magazines: 234 publications have the MAGAZINE Eyebrow, and the rest are publication stubs with no Eyebrow of their own. The site has only three ZINE or NEWSLETTER publications, and none of them was involved. Every issue got `{{Eyebrow MAGAZINEISSUE}}`.
- Applied as MaggieTheBot with reason "Add the missing issue Eyebrow (issue prompt 24, section 8)": a canary of two (`the-new-york-times-magazine-21-july-1974` at the top of the text, `cinefex-no-1` after its ShortDescription), then the rest. 322 updated, 0 failed. Log: `.local/issue-eyebrows/apply-prod.log`.
- Verified: the canaries and 15 random pages show the "Magazine Issue" label, covers still render, and the container logged no errors.

10 more issues spelled the Eyebrow `{{Eyebrow MAGAZINE ISSUE}}` with a space, which the renderer does not recognise, so they showed no label either. At the owner's request they were changed to `{{Eyebrow MAGAZINEISSUE}}` (reason "Fix the issue Eyebrow spelling, MAGAZINE ISSUE to MAGAZINEISSUE (issue prompt 24, section 8)"), and all 10 now show the label: `coucou-no-60-december-2017`, `dazed-no-274-winter-2021-2022`, `elle-uk-july-2012`, `epoca-brazil-no-977-13-march-2017`, `new-scientist-netherlands-no-19-february-2015`, `panorama-no-2483-vol-51-issue-51-11-december-2013`, `popeye-no-823-november-2015`, `vogue-france-may-1963`, `wallpaper-august-2012`, `gq-italy-no-141-june-2011`.
