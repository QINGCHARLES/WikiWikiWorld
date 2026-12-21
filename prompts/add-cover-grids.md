# Antigravity procedure: add issue CoverGrids to publication articles

Version 5, 21 December 2026. How an agent in Antigravity adds the `## Issues` CoverGrid to every Magazedia publication article that has issue articles, or brings an existing grid up to date. The article rules are in `magazedia-common.md` and `magazedia-magazine.md`. This is procedure metadata, not article text.

This run edits only the `## Issues` section of publication articles. It never edits issue articles, never creates a publication article, and never rewrites any other part of a publication article, even one that breaks a rule.

## 1. Read the prompts and check the account

1. Read `prompts/magazedia-common.md` from start to finish, then `prompts/magazedia-magazine.md`. If a read stops early, keep reading from where it stopped until the end of the file. The rules this run applies are common rules section 2, "Significant and minor name changes", section 10, "End matter and categories", and section 11, "Publishing", and magazine prompt section 4, "CoverGrid".
2. Record the `Version N` in each header, for `--prompts common=N,magazine=M` on every save. When a save is refused because a prompt changed on `main`, read the changed prompt again, recheck the grid you are saving against it, and use the new numbers. Never retry with the old ones.
3. The target is `prod` unless the user asked for `dev`. Run `python scripts/wiki_api.py status <prod|dev>`. If there is no valid token, stop and tell the user: a production token needs their password (`token prod --user MaggieTheBot`), which you must never ask for or type.
4. Do not run this procedure while a `write-issue.md` run is publishing issues on the same site. Both edit publication grids, and the API keeps whichever save comes last, so one run can silently undo the other's grid change.

## 2. Build the worklist

1. Run `python scripts/cover_grid_worklist.py <prod|dev>`. It reads every issue article once, so it takes about half an hour on production. It writes `.local/cover-grids/worklist.json`. `.local/` is Git-ignored. Reuse a worklist from earlier the same day instead of building it again; build it again if it is older or if issues have been published since.
2. Each entry in `Publications` holds:
   - `Slug`, `Title` and `Eyebrow`: the current publication article (a redirected link is already followed); `LinkedAs` lists the older slugs its issues link to;
   - `IssueHeadings` and `GridSlugs`: the article's `##` headings that mention issues or covers, and the slugs already in its grids;
   - `Issues`: every issue that links to it, with its `Slug`, `Title`, infobox `Issue` and `CoverDate`, `InGrid`, `OldStyleTitle`, and `OtherName`, which is set when the title begins with a name other than the publication's `Title`. `OldStyleTitle` marks a title not yet in the issue-title convention, such as *The New Yorker (April 1, 1972)*; its publication part is read from before the final parenthesis. Such an issue belongs in the grid like any other. Do not retitle it: renaming issues is a separate job;
   - `ToAdd`, `OldStyleTitles`, `OtherNames` and `GridSlugsNotFound`: the issues not yet in a grid, how many issues have old-style titles, the other names found, and grid slugs that match none of the issues.

   An issue link to a publication that was renamed, such as `/v-magazine` for the article now at `/v`, is already resolved to the current article.
3. Publications with `ToAdd` of 0 and nothing in `GridSlugsNotFound` are done: skip them. Skip a publication that already has its own list of issues, such as a `## List of issues` section, and list it in the report: merging an existing list of issues into the grid is the user's decision, not this run's. `IssueHeadings` shows every `##` heading that mentions issues or covers. Most are prose sections, such as `Notable covers` or `Notable issues and articles`: they are not lists of issues, so process the publication normally, and leave them where they are, with `## Issues` after them. `IssuesWithoutPublicationLink` and `LinkedPublicationsWithoutArticle` are for the report only (step 6). Do not fix them in this run.

## 3. Pilot first

Do the first five publications, then stop and give the user the report (step 6). Wait for the user to tell you to continue. Choose the five so that they test different cases, including:

- one where `OtherNames` is not empty;
- one whose issues use both link forms (`LinkedAs` is not empty, or the issues come from `Publication=[*Name*](/slug)` and `Publication=*[Name](/slug)*`), such as `zeitmagazin`;
- one whose `Eyebrow` is `ZINE`, `JOURNAL` or `NEWSLETTER`, if the worklist has one;
- the publication with the most issues.

After the user approves the pilot, work through the remaining publications in worklist order. Every 50 publications, give the user a short progress line.

## 4. Build one publication's grid

1. **Fetch fresh.** `GET api/article/<slug>` for the publication immediately before you work on it. Do not build from the worklist's copy of the grid: another editor may have changed the article since the worklist was built.
2. **Decide the grids.** Apply magazine prompt section 4, "Heading and grids":
   - An `OtherName` that differs from the `Title` only as the test in common rules section 2 allows (a leading *The* or *A*, a possessive 's, punctuation, capitalization, the word "Magazine") is a minor change: those issues go in the main grid.
   - An `OtherName` that passes that test as a different name is a significant former name. Its issues get their own `###` grid, headed with the name in italics and the years the article gives for it, earliest name first: `### *Intelligent Life* (2007–2016)`, then `### *1843* (2016–present)`. If the article gives no years for that name, skip the whole publication and put it in the report.
   - An `OtherName` that is a different edition or run the article covers gets its own `###` grid in the same way.
   - An `OtherName` that is not a name at all, such as *Sideburn Issue 4*, is a title in neither form: put the issue in the main grid and list it in the report.
   - An `OtherName` the article does not mention at all may be an issue linked to the wrong publication. Leave that issue out and put it in the report.
3. **Order each grid.** Apply magazine prompt section 4, "Order". Use each issue's title, `Issue` and `CoverDate`: running number first, then volume and issue, then date. Follow the publication's own sequence for seasons, double issues and specials. When two issues cannot be placed relative to each other, choose the more likely order and list the pair in the report.
4. **Keep what is there.** Apply "Existing tiles" in magazine prompt section 4. Keep every existing line, in its place, with its curated caption, `CoverImage` and title-only tiles. Put a reused tile's slug at the start of its line, followed by `|#|`. Leave the slugs in `GridSlugsNotFound` where they are and list them in the report.
5. **Write entries** as magazine prompt section 4, "Entries", describes: one bare slug per line. Never shorten a caption yourself.
6. **Place the section.** Put `## Issues` after the body text and any other content sections, and before `## External links`, `{{Citations}}` and the rest of the end matter (common rules, section 10). If the article already has `## Issue covers`, rename it to `## Issues` in place. If it already has `## Issues`, update the grids inside it.
7. **Long grids.** A grid of more than 100 tiles gets `Group=` lines (magazine prompt section 4, "Long grids"). Grids of 100 tiles or fewer get none.

This pass edits publication grids only. Individual issue navigation is a separate editorial edit under issue prompt section 8, "Issue navigation." It adds no tiles for issues that have no article (magazine prompt section 4, "Known issues without an article"), since finding them is research, and it never adds or removes the Complete runs categories (magazine prompt section 4, "Complete runs"), which sit outside the Issues section. List in the report any publication whose grid has no title-only tiles or missing-cover placeholders and whose run looks complete, so an editor can check it.

## 5. Check, save and verify

1. **Check the edit's scope** in Python before every save. The Issues section of a text runs from its `## Issues` or `## Issue covers` heading to the `}}` that closes the last CoverGrid after that heading. Remove the Issues section from the text you fetched and from your new text, and collapse runs of blank lines in both. The two results must be identical. If they are not, you changed something outside the Issues section: rebuild the text from the fetched copy, and do not save.
2. **Save.** Write `.local/cover-grids/update.json` with Python (`encoding="utf-8"`), holding the fetched `CanonicalArticleId`, `Title`, `DisplayTitle`, `Type`, your new `Text`, and a `RevisionReason`:
   - "Add the issue grid" for a new section;
   - "Add N issues to the issue grid" for an existing grid;
   - add ", with a grid for each name" when you made `###` grids.

   `GET` the article once more just before saving. If its revision changed since step 4.1, start again at step 4.1. Then run:

   `python scripts/wiki_api.py request <prod|dev> PUT api/article/<slug> --json .local/cover-grids/update.json --prompts common=<N>,magazine=<M>`

3. **Warnings.** Fix a warning about the CoverGrid or the Issues section and save again. Leave every other warning alone; list it in the report, because this run must not edit the rest of the article.
4. **Verify the page.** Load `https://en.magazedia.com/<slug>` (the development host for `dev`). For each grid, count the tiles inside its `<div class="cover-grid">`, leaving out any `cover-grid-peek` row: the count must equal that grid's lines. Every issue slug must appear as `href="/<issue-slug>"`. No `{{CoverGrid` text may show on the page. If a check fails, fix the text and save again, or report the publication.

## 6. Report

Keep `.local/cover-grids/report.md` and add to it after every publication, so a restarted run can skip what is done. For each publication, record one of the following:

- **Saved:** the slug, the number of tiles in each grid, and the `###` headings you made.
- **Skipped:** the reason, for example "no years for the former name *X*", "wrong-publication issue *slug*", or "scope check failed".
- **Questions:** order pairs you guessed, slugs in `GridSlugsNotFound`, and warnings you left alone.

At the end, and when you stop after the pilot, reply with:

- totals: saved, skipped and unchanged;
- the full list of skipped publications and open questions;
- `LinkedPublicationsWithoutArticle`: each slug and its number of issues. These are publication articles worth writing.
- `IssuesWithoutPublicationLink`: each issue slug. These issues need a `Publication` link in a later pass.

Leave `.local/cover-grids/` in place for the user to review.
