# Magazedia article prompts

These are the only prompts for writing Magazedia articles. Every agent that writes or rewrites a Magazedia article — Claude, Gemini, or a tool such as the Magazedia Article Writer — uses these files. Do not keep or edit copies elsewhere; if a tool needs the text, it reads it from here.

| File | Version | Use it for |
| --- | --- | --- |
| [magazedia-common.md](magazedia-common.md) | 38 | Every article. Article-only output, titles, sources, prose (including adult readers), romanization, Markdown and formatting (code, websites, where to find copies, YouTube, email), top lines and display title, infoboxes, citations, end matter and categories, publishing, Notes for the editor, shared final checks |
| [magazedia-magazine.md](magazedia-magazine.md) | 36 | An article about a whole publication and its issue grid |
| [magazedia-brand.md](magazedia-brand.md) | 3 | Added to the magazine prompt for an article about a brand with several national editions, titled by its bare name (*GQ*): editions table, brand infobox, edition hatnotes |
| [magazedia-issue.md](magazedia-issue.md) | 37 | An article about one issue, including links to verified neighboring issues and the publication grid update |
| [write-issue.md](write-issue.md) | 11 | Antigravity's procedure for issue articles from scans, including publishing the issue, updating the publication grid, and checking both pages |
| [magazedia-batch-handoff.md](magazedia-batch-handoff.md) | 13 | How an agent that cannot publish hands over drafted magazine articles: one JSON file per article, the Husni citation, and what `scripts/publish_unpublished_articles.py` holds back |
| [add-cover-grids.md](add-cover-grids.md) | 4 | Antigravity's procedure for adding or completing the `## Issues` CoverGrid on every publication article that has issue articles, using `scripts/cover_grid_worklist.py` |

## How an agent writes an article

1. **Read both files, in order, before each article:** `magazedia-common.md`, then the magazine or issue prompt. For a brand article, read `magazedia-brand.md` after the magazine prompt. The common rules apply to every article; the second file adds the rules for its kind of article and points back to common sections by number ("common rules, section 3"). Where the two disagree, the specific prompt wins only where it says it overrides a common rule.
2. **Fill in the inputs.** `[MAGAZINE_NAME]` is the publication's name as requested. The issue prompt's section 1 lists its other inputs (issue designation, page images, known slugs). An agent working without a person supplies what it can establish and records the rest in the Notes for the editor.
3. **Research, write, and verify** as the prompts direct. Inspected scans, including issues in the local archive at `M:\Magazedia\Magazines (Sorted)\`, may be cited without a URL (common rules, section 3).
4. **Publish** through [`scripts/wiki_api.py`](../scripts/wiki_api.py) as `MaggieTheBot` on production, or `DevvyTheBot` on development (common rules, section 11), passing `--prompts` with the versions read in step 1. The tool refuses the save if a prompt has changed on `main` since then; reread it, recheck the draft and save again. Fix every save warning the API returns, then load the page and check it renders.
5. **For each newly published issue, update its publication's CoverGrid.** Follow the issue prompt's section 9, “Update the publication's CoverGrid,” and the magazine prompt's section 4, “CoverGrid.” Check that the tile appears and links to the issue before reporting the work as complete. On the issue itself, verify any neighboring links under issue prompt sections 8 and 9.
6. **Report** the Notes for the editor in the reply (common rules, section 12): what was published, title and status decisions, the grid result for a new issue, conflicts, omissions, and articles worth adding.

One agent writes one publication's article. To write several, give each publication its own agent.

The prompts assume the agent can browse the web, read files and images, and run Python from the repository root. An agent without those abilities returns the article in a `markdown` code block followed by the Notes for the editor, and a person publishes it.

## What the prompts rely on

The prompts describe the site's actual behaviour. When any of these change, update the prompts in the same commit:

- the Markdown pipeline and directives: [MARKDIG_EXTENSIONS.md](../MARKDIG_EXTENSIONS.md);
- the infobox keys: [`InfoboxSchemas/magazedia.json`](../src/WikiWikiWorld.Web/InfoboxSchemas/magazedia.json);
- the API, display titles and save warnings: [doc/api.md](../doc/api.md);
- the wiki's own help pages (`wiki:formatting` and its sub-pages).

## Changing a prompt

- Put a rule in `magazedia-common.md` when it applies to both kinds of article; put it in the magazine or issue prompt only when it is specific to that kind. Never copy a rule into both.
- Bump the changed file's version and date in its header and in the table above, and add a line to the change log below. Keep the header's `Version N, ` form: `wiki_api.py` reads it, and a bump makes the tool refuse saves from drafts written under the older version until they are rechecked. Push the change, since the tool compares against `main` and `origin/main`. A version number belongs to one file; the common rules are versioned separately from the other two.
- Keep section numbers stable where possible. If a common section is renumbered, update every "common rules, section N" reference in the other two files.
- `write-issue.md` and `add-cover-grids.md` name sections and subsection headings of the common, magazine and issue prompts. When one of those is renumbered or renamed, update it in the same commit. `wiki_api.py` does not check the workflow's version, so nothing else will catch a stale reference.
- Commit the change; the Git history is the archive of earlier versions. Do not leave dated copies in other folders.

## Change log

- **20 December 2026 — common 38, batch-handoff 13.** Language categories had three competing names ("English-language magazines", "Magazines in English", "Publications in English"). Common section 10 now gives every publication one `X-language magazines` category per infobox language, alongside its country category. Production magazines were moved to these names the same day. The batch example uses the new common version.

- **18 December 2026 — issue 37.** Back-to-back three-panel fold-outs (such as `70-72,73-75`, an even range immediately followed by an odd range with no facing regular page) share one six-page `IssuePages` mat closed on its center spread with independent left and right pull-out tabs.

- **17 December 2026 — common 37, issue 36, batch-handoff 12.** *American Survival Guide* Vol. 8 Issue 3 (March 2019) opened on a helicopter anecdote from page 84 and gave five sections to its search-dog profile, while the "Head for the Hills?" cover story got a paragraph and the gear, gun and how-to features none. The issue prompt now has the first sentence name the issue and the lead start with the cover story (with a many-feature example beside the *Fruits* one), caps any single feature at about a third of the prose unless the issue is devoted to it, says service-magazine features and reviews are the substance, bans contrived links between unrelated features, keeps display-until dates and digital-newsstand availability out of prose, and checks all of this at the end. The common prompt says the pull quote count is a ceiling, never a reason to choose what to cover. The batch example uses the new common version.

- **17 December 2026 — common 36, write-issue 11, batch-handoff 11.** Common section 3 directs writers to [the local PaddleOCR utility](../doc/ocr-issue.md) when they need OCR. The issue workflow keeps visual review independent of extracted text. The batch example uses the new common version.

- **17 December 2026 — common 35, batch-handoff 10.** `{{ArticleContents}}` had gone onto almost every new article: of 196 using it, 191 had under 900 words of prose and 115 only two or three sections. Section 4 now allows it only with at least 1,500 words of prose and at least five `##` sections, counting written prose only, and has editors remove it from articles below that. The batch example uses the new common version.

- **16 December 2026 — issue 35.** Documented multi-item side-by-side `{{Image}}` rows separated by `|~|` with shared and per-image captions and credits.
- **16 December 2026 — issue 34, write-issue 10.** Preserve thumbnail galleries, verify three-panel fold-outs in PDF order, mark each side on its File article and check both edge tabs and captions.
- **16 December 2026 — issue 33.** Lead with the issue’s subject and describe recurring formats in the publication article.

- **16 December 2026 — common 34, batch-handoff 9.** Section 4 places `{{ArticleContents}}` above the lead of long articles and explains how to check topics and subsections. The batch example uses the new common version.

- **14 December 2026 — issue 32, write-issue 9.** Many scans hold only the cover and the one to three articles the person scanning them wanted, such as 30 pages of an 80-page issue. Section 1's new "Fragmentary copies" rule says how to recognize a copy that is plainly a fragment, and has the writer use only its covers and write in cover-and-listing mode, without asking, and note the fragment for the editor so it is not offered as a download. A copy missing a few pages still follows the critical input exception, and a close call is not a fragment. Step 4 of the Antigravity procedure points to the rule.

- **13 December 2026 — common 33, batch-handoff 8.** Some pull quotes went up with nothing in bold, though section 6 asks for the phrase that carries the point to be bolded. Saving now warns about a pull quote with no bold; it is a warning, not an error, because a quote with no standout phrase may rightly stay unbolded, which the writer notes for the editor. The handoff example now declares `common=33`.

- **12 December 2026 — issue 31.** An agent uploaded the contents page (PDF page 3) of the June and September 2014 *Every Day With Rachael Ray* issues as their covers, probably because the cover page has no text and the contents page says "On the cover". Section 8 now says the front cover is PDF page 1 unless looking at page 1 shows otherwise, never to choose a page from its text, and that a contents page or advertisement is not a cover. `scripts/extract_cover.py` reminds the agent to check the image whenever `--page` is not 1. Both covers were replaced with page 1.

- **12 December 2026 — common 32, batch-handoff 7.** Writers played it too safe: they dropped or asterisked quoted profanity and left out sexual and sexual-health subjects. Section 4's new "Adult readers" says Magazedia is written for adults, quotations keep their language verbatim, and sexual subjects are covered plainly; the narrative voice stays neutral. The handoff example now declares `common=32`.

- **11 December 2026 — issue 30, write-issue 8.** A PDF's cover always comes from the new `scripts/extract_cover.py`, never from `pdfimages`, and is viewed before and after upload. The old rule (extract "when the page is a single image") let an agent upload one layer of *Vacation Magic* Volume 12, Issue 1, whose PDF cover is three images: the layer had no masthead, logo or date.

- **11 December 2026 — issue 29.** A save warning names each unresolved CoverCarousel slug. Check the exact File article address and verify that the cover renders after saving.

- **11 December 2026 — common 31, magazine 36, brand 3, issue 28, write-issue 7, batch-handoff 6, add-cover-grids 4.** Issue authors can link to confirmed immediate neighbors with `IssueNavigation` before Citations, including across a verified publication rename. The workflow checks each card after saving. Publication drafts and grid-only edits keep their existing scope.

- **8 December 2026 — issue 27.** MaggieTheBot wrote 40 multi-cover CoverCarousels with each cover on its own line and no `|~|` between them, or with an invented `|@|` separator, so each carousel parsed as one item: one image, another cover's caption, no arrows (27 of the 49 *Sneaker Freaker* issues, six *ZEITmagazin* issues and seven others). The multi-cover example now puts `|~|` on its own line, and section 8 says a line break does not separate covers and names `|~|` and `|#|` as the only separators. The API now warns about an item with more than one `CoverImage`, a Timeline event with more than one `Date`, and any other `|x|` separator in either block.
- **5 December 2026 — batch-handoff 5.** Gemini titled five magazines *Name (1995)* to avoid namesakes Magazedia has no article for, against common section 2. The handoff now says titles take no year unless the wiki already holds the plain slug, and `scripts/publish_unpublished_articles.py` drops the year when that slug is free (`DropFreeYearDisambiguator`). *Fit (1995)*, published before the check, moved to `/fit`.
- **4 December 2026 — common 30, batch-handoff 4.** Section 7 told the writer to judge the ShortDescription and TitleSuffix "after finishing the article", which reads as a first-draft step; an agent revising an article tended to keep both, though a revision can make either wrong (a count in the suffix that has grown, a frequency or status the ShortDescription no longer matches). A new paragraph, "Revising an article", and the matching check in the final list make every revision recheck both against the revised text. The outdated "once the site supports it" note about TitleSuffix is gone. The handoff example now declares `common=30`.
- **4 December 2026 — batch-handoff 3.** A Gemini batch of 50 was written in MediaWiki markup, with infobox keys the Publication schema lacks, and the API only warns about both after saving. `scripts/publish_unpublished_articles.py` now converts that markup and those keys before publishing (`NormalizeMarkup`), and the handoff asks for the site's syntax.
- **4 December 2026 — common 29, batch-handoff 2.** The masthead rule in section 7 no longer sends a heading to text whenever no artwork exists: the agent makes the logo by the [logo workflow](../doc/magazine-logo-workflow.md)'s sourcing order, through Tier 5, and uses text only when that fails, saying what was tried. This matches issue 26; the old wording let an agent skip making a logo the issue prompt now asks for. The handoff example now declares `common=29`.

- **4 December 2026 — issue 26.** Text is now the last resort for a historical issue logo, not the answer whenever no full-size scan exists. The [logo workflow](../doc/magazine-logo-workflow.md) adds Tier 5: clean third-party artwork (such as Logopedia's) registered against the period covers, then a geometric redraw from several covers, each recorded in the File article. Dealer photographs (eBay, Shopify and Amazon images) join Tier 4's scan sources. The owner asked for this after the issue 25 cleanup turned the *GQ*, *Popular Mechanics* and *Rolling Stone* headings it could not trace back into text; `gq-1974-logo` and `rolling-stone-1969-logo` were made under Tier 5, `popular-mechanics-2014-logo` from the 2009 trace and a measured dot, and `gq-1959-logo` from a 1600 px bookseller's photograph cleaned with Arrow.

- **4 December 2026 — common 28, batch-handoff 1.** *Samir Husni's Guide to New Consumer Magazines*, the source of `husni_magazines.json`, is an eligible source without a URL: a magazine it lists existed, and an article may rest on its entry alone as a stub (section 3, "Samir Husni's guide"). The owner decided this after a Gemini batch of 50 left 23 drafts with nothing cited, or cited only to pages that never named the magazine. Section 3 now names auction and marketplace listings, forums and enthusiasts' own index sites as ineligible; that batch had cited eBay and 99wspeedshop.com. `magazedia-batch-handoff.md` gives the JSON format for drafts handed over in bulk, and `scripts/publish_unpublished_articles.py` publishes a batch in one run, holding back drafts that fail its checks.

- **4 December 2026 — issue 25.** A historical issue logo must match that issue's own cover letter for letter; a file showing today's mark is the brand logo whatever its title says. New historical logos are traced with `scripts/trace_masthead.py` from full-size scans (masthead at least 600 px wide, such as the Internet Archive's), never from the site's own cover uploads; otherwise the heading is text. A Gemini batch that day traced five logos from 500 px covers and relabelled the modern *GQ* mark as 1957; see the [logo workflow](../doc/magazine-logo-workflow.md).

- **4 December 2026 — common 27.** In a color masthead, solid black or white lettering and symbols against the page take the site's heading color. Emblems and details that depend on their original contrast keep their fills. The [logo workflow](../doc/magazine-logo-workflow.md) explains how to find, review, and verify existing examples.

- **4 December 2026 — add-cover-grids 3.** Only an existing list of issues, such as `## List of issues`, makes the run skip a publication; prose sections such as `Notable covers` are left in place and the publication is processed. The worklist matches "issue" and "cover" as whole words, so `Editorial profile and coverage` is no longer reported.
- **3 December 2026 — add-cover-grids 2.** The worklist follows publication links to renamed articles (`/v-magazine` to `/v`) and reads the publication name from issues still titled in the older `Name (designation)` form, which go in the main grid instead of being taken for a former name.

- **3 December 2026 — add-cover-grids 1.** A one-time procedure, with `scripts/cover_grid_worklist.py`, for adding the issue CoverGrid to every publication article that has issue articles. It edits only the Issues section and checks that nothing else changed before each save. It stops after a five-publication pilot for review.

- **3 December 2026 — common 26, magazine 35, issue 24.** A test for significant and minor name changes (common section 2). Issues from before a significant renaming keep the former name in their title, display title and infobox `Publication` link text, which still points to the shared article. Issue grids go under `## Issues`, with a `###` grid per significant name; grids of more than 100 tiles fold and are divided into periods with `Group=` lines. The renderer drops a publication name shared by every caption in a grid.

- **3 December 2026 — issue 23, magazine 34, write-issue 6.** After publishing an issue, add it to the publication's CoverGrid or start a grid, then verify the rendered link. Reuse any existing tile for the issue.

- **3 December 2026 — magazine 33.** CoverGrid supports a caption override, a cover file with no issue article, and missing-cover tiles.

- **3 December 2026 — common 25, issue 22, write-issue 5.** The theme-colored mask is the default for mastheads. Choose an issue masthead using evidence from its period and keep the heading name and edition lines. The save warning checks those words independently of logo file or render mode. Title normalization preserves whether an existing issue uses text or artwork. See the [logo workflow](../doc/magazine-logo-workflow.md) for choosing and checking color exceptions.

- **3 December 2026 — common 24.** Topics. A subject is categorised only with the topic list in section 10, "Topics", the same list as the home page's topic buttons (`IndexModel.Categories`), which the owner made the single vocabulary on 3 December. The old genre categories ("Fashion magazines", "Men's magazines", "Automotive magazines" and about a hundred others) were replaced by topics on every article that day, and every publication and issue was given its topics; fact and group categories are unchanged. See doc/categories-plan.md, "Topic decisions".

- **2 December 2026 — common 23.** MediaWiki markup. From about 19:40 UTC on 2 December an agent wrote every new issue article with `[[Title|slug]]` links (in the infobox's `Publication=` too), `== Heading ==` headings and covers with no `AltText`, all of which the page showed as raw text; section 6 already asked for Markdown links, but nothing checked. Section 6 now says outright that the site renders no MediaWiki markup, and final check 3 checks for it. The API warns about MediaWiki links, headings and apostrophe emphasis, CoverCarousel covers with no `AltText`, side boxes above an issue article's first paragraph, an issue article with no citations, and an infobox `Issue` that differs from the title's designation (see doc/api.md).

- **2 December 2026 — issue 21, write-issue 4.** Cover uploads. On the morning of 2 December an agent uploaded 87 covers to `api/article/file:cover-of-…` and titled most of them "Front cover of …": it took the `file:` prefix, which only article text uses to point at a file, into the slug. The server stored the prefix, so none of the covers could be found until the slugs were repaired in the database; the API now strips it. Section 2 and step 3 of "Covers from the supplied copy" say the title begins "Cover of" and the path never contains `file:`, step 3 says to stop if the `GET api/file/…` check returns 404, final check 10 checks both, and write-issue step 8.1 repeats the path and title.

- **2 December 2026 — issue 20.** A publication's hidden `IssueNumbering` may keep a number sign its covers print before the number: `IssueNumbering=Issue #01` titles *Apartamento*'s first issue `Apartamento - Issue #01 - Spring/Summer 2008`. Set for DOG, SKIN and The Work Magazine (`Issue 01`) and Apartamento (`Issue #01`) after the owner checked their covers.

- **1 December 2026 — common 22, magazine 32, issue 19, write-issue 3.** Issue titles follow one convention: `Publication - № N - Vol. X Issue Y - Date`, parts in that order after spaced hyphens, with no parentheses, commas, en dashes, abbreviations or leading zeros. A running number is `№ N` whatever word the magazine prints ("Issue 02" is now `№ 2`); a volume is `Vol. X Issue Y` in one part; dates are day first in English (`12 January 2007`, `3-17 February 2019`, `January/February 2026`, `Spring/Summer 2017`) with full years, and the season that crosses New Year (winter in the north, summer in the south) takes both years when they can be established (`Winter 2006-2007`). The run of 1 December had titled hundreds of issues as "Variety (April 22, 2014)" and "Monocle (Issue 81, March 2015)". Slugs write `/` and a decimal point as hyphens, and `№` as `no`. `scripts/issue_titles.py` builds the title, slug and display title, and the API warns about issue titles that break the convention; write-issue uses both. A publication that brands its numbers in one printed form readers search for (*Outlander*'s "Issue 01") keeps it through the hidden infobox field `IssueNumbering`, which only an editor sets; the magazine prompt says to propose it, never add it.

- **30 November 2026 — common 21.** The slug rule drops accents from Latin letters, as the live slugs already do: *Vogue (España)* is `vogue-espana`.

- **30 November 2026 — common 20.** Slugs. Section 2 states the slug rule every article and file follows: the title lowercased, spaces and dashes as single hyphens, `&` as `and`, and every other punctuation mark dropped rather than hyphenated, so *Cook's Illustrated* is `cooks-illustrated`. An agent had created `mary-beth-s-bean-bag-world`, splitting the possessive. Final check 3 checks the article's own slug and any file slugs against it.

- **30 November 2026 — common 19.** Page titles use a bullet before the site name, including when the article has no title suffix.

- **30 November 2026 — common 18, issue 18.** Cover captions. On an issue article a single front cover takes no `Caption`: the title already names the issue, and labels such as "Front cover" (as on *Billboard*, August 4, 2012) add nothing. Captions are for telling versions of one issue apart or saying what the image cannot: split-run and edition covers, near-identical reprints and later printings (as with *Playboy* No. 1), flip-book covers, withdrawn or replaced covers, and digital-edition or proof covers. When one cover is captioned, all are. The issue prompt's example no longer captions a lone cover, and step 4 of "Covers from the supplied copy" and final check 10 match. Common section 4 adds the reverse case: a cover shown outside its own issue article, such as in a brand article, is captioned with its issue.

- **30 November 2026 — common 17.** Writers can add a verified reason to click with `{{TitleSuffix …}}`. Section 7 gives examples and a flexible length target for the complete search title.

- **29 November 2026 — common 16, issue 17, write-issue 2.** A registered issue download goes in the first side box after the opening paragraph, ahead of the cover. Edits and rewrites preserve existing registered downloads in that position.

- **29 November 2026 — common 15, issue 16.** Keep scan quality and research mechanics out of articles. Write from the evidence available in incomplete copies and omit an unverifiable contents block.

- **29 November 2026 — issue 15.** The Subtitle rule (section 8, "Eyebrow and Subtitle") closes two misreadings seen on *032c* № 14 and № 31, whose subtitles read "14th issue: 'Cecil Balmond'" and "31st issue: 'Helmut Lang'": an ordinal that merely restates the issue number is not a milestone (only a number the issue itself marks, such as a 100th issue), and a cover subject, main feature, dossier or contents-page section is not the issue's own name. A Subtitle must tell the reader something the display title and cover do not. Final check 11 matches. Version 14 carried only part of this change; version 15 adds the two clauses it lacked.

- **29 November 2026 — common 14, issue 14.** Remove zero-padding from page locators. Issue leads identify the issue once and introduce distinctive contents. Contents titles and groups follow language-appropriate title case, and verified author credits carry a byline prefix.

- **29 November 2026 — issue 13.** Cover image sourcing stays on the File article linked from the carousel. Cite cover evidence where it supports a claim in the prose or infobox.

- **29 November 2026 — common 13.** Restored version 11's guidance to cite the quotation in the section's prose after rolling back the pull-quote release.

- **29 November 2026 — common 12.** Optional citations on the line directly after a pull quote appeared beside its attribution in the release that was rolled back.

- **28 November 2026 — magazine 31.** The infobox `Website` of a closed title is an archive capture of its own former site, or the official place its issues now live; never an unofficial copy of its issues. Version 30 still said "wherever its issues now live" and gave `[archive.org](https://archive.org/details/theweeklystandard)` as its example, which the common rules' "Where to find copies" now forbids.

- **28 November 2026 — common 11, magazine 30, issue 12.** Common section 6 gains "Where to find copies": an article never tells readers where to get or read copies of a publication unless they come from the publisher or rights holder (its own site's archive, official reprints, licensed newsstands such as Zinio). Copies on the Internet Archive, scan and fan sites, galleries, file hosts and marketplaces are never named in prose, External links or the infobox. A Citation may still link the copy the writer read, as evidence. Wayback captures of dead websites are unaffected. The issue prompt's "later availability" research and External links row, the magazine prompt's External links row and issue-reading advice, and common final check 9 point to it.

- **28 November 2026 — issue 11.** `{{IssueContents}}` entries take a `Kind` property for a genre or department tag printed with the entry, such as the 1953 *Playboy*'s "MISS GOLD-DIGGER OF 1953—*article*". It renders as a small label above the title. Such tags previously went into `Description`, where they read as an odd lowercase subtitle. A translation line now starts with the kind and an em dash. Requires the release that adds the property; until it is deployed, a block using it shows as an error.

- **28 November 2026 — issue 10.** After *Playboy* (USA) Volume 1, Issue 1 read like a page-by-page inspection log, section 6 gains "Write for a reader": page numbers and evidence locations ("the page 5 imprint", "the masthead lists") stay in the citations unless the position matters; facts are stated, not the act of finding them; the cover gets a sentence or two on what it sold, with the element-by-element inventory left to the AltText; addresses, misprints, inks, colophon marks and full product lists are left out unless they tell the reader something; paragraphs lead with the point, not a category label or a string of participle openers. Section 5's cover rule and final check 7 match.

- **28 November 2026 — issue 9.** Section 8, "Eyebrow and Subtitle", now says when an issue gets a `{{Subtitle}}`: its own printed name (*Extra Fat Premier Issue*), its place in the run (first, final, first of a new edition or under a new name), a special or milestone issue (anniversary, 100th, double, annual, memorial), or what happened to it (recalled, banned, reprinted). It is a short cited label that never repeats the display title, a cover line or a tagline. Previously it was allowed only "when it adds useful identification, such as volume and number", which the display title already shows, so agents rarely used it. Sections 2 and 6, the article order and final check 11 point to the new rule.

- **28 November 2026 — write-issue 1.** The Antigravity procedure joins the prompts folder, reworked so that it points to sections of the common and issue prompts instead of copying their rules.
  - Pages render at a fixed size (`-scale-to 2000`), and the rendered count is checked against `pdfinfo`. Dense pages and spreads get larger rerenders and crops in their own `crops/` folder.
  - Before reading the issue, the agent checks that its file viewer (`view_file`) shows images. It stops if it cannot see them.
  - Batches go to `self` subagents with standalone briefs and a control page. Their ledgers record each item's subject and angle, and only say where to look: the main agent views every page it cites and copies quotations from the image.
  - The account, the publication's article (Title, DisplayTitle, Eyebrow) and the issue slug are checked before the pages are read. A `404` leads to `POST`, an authorized update and every later save use common section 11's `GET`/`PUT`, and an existing article is never `POST`ed again.
  - The research step follows issue section 7. Covers are uploaded under issue section 8, except in a draft.
  - Cleanup deletes only the run's own folder, after a clean save.

- **28 November 2026 — issue 8.**
  - Section 7 is now "Research beyond the issue" and no longer optional: every issue article searches online, in the issue's language and English, for coverage at the time and since: reviews, retrospectives, controversy, awards, print run and sales for that issue, rarity and collectibility (from guides, auction houses or reporting, never marketplace listings), and reprints or digital editions. Findings go in Reception and significance; a search that finds nothing is reported in the Notes for the editor.
  - The display title reuses the publication article's `DisplayTitle` when it carries a logo token or line breaks: `[[Playboy|#|playboy-logo]]\nMacedonia\n№ 1\nOctober 2010`.
  - The citations paragraph after an infobox, IssueContents or IssueCredits block now renders inside that box as a "Sources" footer, so it must hold only that box's citations.

- **28 November 2026 — issue 7.** `{{IssueContents}}` now has a `Translation` property on sections and entries. Translations of a foreign-language contents listing go there, one line per item (title, then a colon and the description, then a comma and the credit), instead of in parentheses inside the printed values, which now stay exactly as printed. Requires the release that adds the property; until it is deployed, a block using it shows as an error.

- **28 November 2026 — issue 6.** After the first full-scan article (*Playboy* (Macedonia) № 1):
  - IssueContents goes at the first natural break after the lead's first or second paragraph, normally at the end of the lead, instead of after the prose body. IssueCredits floats beside an early body section, after its first paragraph, away from the second infobox and pull quotes, instead of at the end.
  - Contents values not in the article's language keep their printed text and add a translation in parentheses; names in non-Latin scripts get their romanization.
  - When the supplied copy has a front cover, the writer uploads it (and any alternate or flip-book front covers) as "Cover of …" File articles with `--prompts skip`, then shows them in a CoverCarousel as the first box after the lead's first paragraph, above the infobox.
  - Numbers printed with a sign or abbreviation ("No. 001", "БР. 001", "#14") are written `№ 1`, unpadded, in the title, slug (`no-1`), display title, lead, infobox and citations (`issue=1`); designation words such as "Issue 02" keep their wording and padding.

- **27 November 2026 — common 10, magazine 29, brand 2.** Bold policy (common section 6, "Bold"): the lead bolds the subject at its first mention (`***Magazine Name***`, or the issue designation in an issue article) and its other names, each once, replacing the rule that never bolded the opening title; the body bolds only names the publication created, once each and about one per section at most; never people, companies, dates, figures, links or claims. Pull quotes bold one complete phrase that carries the point instead of one to three words. Final checks 3 and 7 cover it; the magazine and brand lead examples now bold the name.

- **26 November 2026 — common 9, magazine 28, brand 1.** Brand articles get their own add-on, `magazedia-brand.md`, read after the common and magazine prompts: it replaces the magazine prompt's structure and editorial-profile rules with a brand lead, an editions table, a brand infobox and the edition-hatnote backfill. Brand saves pass `--prompts common=N,magazine=N,brand=N`.

- **26 November 2026 — common 8, magazine 27.** A brand with several national editions gets an article under its bare name (*GQ* at `/gq`), never "(franchise)". Each edition article carries an edition hatnote pointing to it ("This article is about the US edition. For the magazine's other editions, see *GQ*."), added only once the brand article exists; until then the Notes for the editor name the missing brand article. Whoever publishes a brand article adds the hatnote to every existing edition article.

- **26 November 2026 — common 7.** Publishing passes `--prompts` with the prompt versions followed, and `wiki_api.py` refuses an article save when they are older than `main`, so drafts written under superseded rules are rechecked; read the prompts before each article, not once per batch. New save warnings: catalogue numbers in the text, and pull quotes whose words are not in the prose.

- **25 November 2026 — common 6.** Two pull quotes need at least four body paragraphs between them, normally in different sections; two lines from the same passage get one pull quote, not two. Final check 7 covers it, and saving warns when two pull quotes are closer.
- **25 November 2026 — common 5, magazine 26.** No catalogue data in prose (section 4 and final check 11): ISSNs, ISBNs, barcodes, catalogue and registration numbers, and legal-form suffixes such as Limited or LLC stay out of the lead and body, unless the identifier itself is the fact. A suffix stays when it is part of the familiar name (Time Inc., Future plc) or tells apart two otherwise identical company names; naming a USPS filing as a source is fine, but a postal-registration number is not. The magazine prompt's ISSN rule now points to it, so the rule covers issue articles too.
- **24 November 2026 — common 4.** Trusted domains (section 11): after publishing, propose each official domain the article links to (the publication's or publisher's site, libraries, archives, museums, government) that is not yet trusted or proposed, through `POST api/trusted-domains` with a reason; never open-publishing sites, shops or ordinary secondary sources; a `409` means nothing to do. The Notes for the editor list the domains proposed.
- **23 November 2026 — common 3.** `{{Hatnote}}`: when another Magazedia article shares the name, one line after the Eyebrow and any HeaderImage ("For …, see …." or "Not to be confused with …"), linking only to an existing article; propose the matching hatnote for the other article in the Notes for the editor. Final check 2 covers it.
- **23 November 2026 — common 2, issue 5, magazine 25.**
  - Pull quotes: two in an article with three or more body sections, one in a shorter one, none when nothing qualifies. Each is a verbatim passage of 10 to 40 words that also appears, cited, in the prose of its section; attributed; with one to three bold words; placed between body paragraphs away from other boxes. The issue prompt no longer says to omit them.
  - Paragraphs of 40 to 120 words; a section over about 500 words, or spanning several eras or themes, is divided into named `###` subsections of at least two paragraphs.
  - Common final checks 6 and 7 cover the two rules above.
  - Magazine prompt: the lead's second sentence states the most striking verified fact, plainly and cited. Small tables (editors, owners, cover price, circulation, format changes) when there are at least four cited rows, at most two per article, never repeating the timeline or infobox.
- **22 November 2026 — magazine 24.** Infobox `Website`: the link goes to the full URL with its protocol; the visible text is only the host name, without `www.` but with any other subdomain. Saving warns when a `Website` breaks the rule.
- **22 November 2026 — common 1, magazine 23, issue 4.** Moved the rules the magazine prompt (v22) and issue prompt (v3) shared into `magazedia-common.md`, and moved the prompts into this repository as the single copy. New or changed rules since v22 and v3:
  - Code formatting only for real code; escape Markdown punctuation (including `{…}`) in plain text.
  - Websites written as printed, `www.` included (bare `www.` no longer becomes a link); dead sites linked only to a working Wayback capture, at the first mention.
  - YouTube videos and channels named with `{{YouTubeLink}}`; it also works in infobox values and timeline descriptions.
  - Email addresses only when the address itself is notable; no private contact details.
  - The display title is plain text, never Markdown.
  - Agents publish through `scripts/wiki_api.py`, fix every save warning, and then report the Notes for the editor; the code-block output is the fallback.
  - Inspected scans, including the local archive, may be cited without a URL in magazine articles too (previously issues only).
  - Never cite a search-engine or grounding redirect URL; cite the destination page.
  - Propose a redirect from each former name in the Notes for the editor.
  - Articles are created with `wiki_api.py --form-file Text=article.md`, a new option, because article text is too long for a command line.
  - Magazine prompt: ISSNs belong in the infobox; errata only from the publication itself; length and sections follow the evidence, with no minimum.
  - Issue prompt: the display title is the title with each ` - ` replaced by a line break.
- **19 November 2026 — magazine 22, issue 3.** Infobox placement after the first paragraph and splitting of long infoboxes (previous versions were kept outside the repository).
