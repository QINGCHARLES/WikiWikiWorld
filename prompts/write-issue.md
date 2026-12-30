# Procedure: write a Magazedia issue article from scans or PDF

Version 16, 30 December 2026. How any agent with the scans (Antigravity, Muse, Codex, Claude or another; the tool names below are Antigravity's, so use your own equivalents) renders, inspects and publishes an issue article and updates the publication's CoverGrid. This procedure points to the article rules in `magazedia-common.md`, `magazedia-issue.md` and `magazedia-magazine.md`. This is procedure metadata, not article text.

Follow every step below in order for the PDF file or scan folder named in the user's message, with any metadata or instructions the user supplied. Never use extracted text in place of viewing the page images: that is the failure this procedure exists to prevent.

## 1. Read the prompts and check the account

1. Read `prompts/magazedia-common.md`, then `prompts/magazedia-issue.md`, each from start to finish. If a read stops early, keep reading from where it stopped until the end of the file.
2. Record the `Version N` in each header, for `--prompts common=N,issue=M` when saving.
3. The target is `prod` unless the user asked for `dev`. Run `python scripts/wiki_api.py status <prod|dev>` now, even for a draft only, because the article checks in step 4 use the token too. If there is no valid token, stop and tell the user: a production token needs their password (`token prod --user MaggieTheBot`), which you must never ask for or type (common rules, section 11).

## 2. Render the pages and check the count

1. Choose a short run id of letters, digits and hyphens, and create `.local/issue-work/<run-id>/pages/` and `.local/issue-work/<run-id>/crops/`. `.local/` is Git-ignored.
2. **If the user supplied a PDF:**
   - Read its page count with `pdfinfo "<pdf-path>"` (the `Pages:` line).
   - Render every page to JPEG at a fixed size: `pdftoppm -jpeg -jpegopt quality=85 -scale-to 2000 "<pdf-path>" ".local/issue-work/<run-id>/pages/page"`. Use `-scale-to`, not `-r`: scanned PDFs take their page size from the scan, so a resolution setting gives very different pixel sizes from one PDF to the next.
   - Check that `pdftoppm` exited with code 0. Then, in Python, compare the page count with the numbers in the rendered filenames: they must run from 1 to the page count with none missing. The zero-padding width follows the page count (`page-01.jpg` for 92 pages, `page-001.jpg` for 120), so parse the number rather than matching a fixed width. If they differ, render again or stop and tell the user; never inspect a partial set.
   - This is the count of PDF pages, not the issue's printed page count (issue prompt, section 2, "Account for the images").
   - `pdftotext "<pdf-path>" ".local/issue-work/<run-id>/ocr.txt"` may help you find a name or title, nothing more. Archive PDFs are usually image-only, so an empty result is normal.
3. **If the user supplied a folder of images:** list every image in sorted order and view them where they are. If the user gave a file count, compare it with the files found.
4. **Dense pages:** for small print, such as contents pages, credits, captions, tables, or furigana, and for two-page spreads, make crops in `crops/`, never in `pages/`, so that they are not counted as pages. For a PDF, rerender the page larger, for example `pdftoppm -jpeg -jpegopt quality=85 -scale-to 4000 -f 5 -l 5 -singlefile "<pdf-path>" ".local/issue-work/<run-id>/crops/page-005-large"`, then cut it into halves or columns with Pillow. For a scan folder, crop the original image. A crop of part of a page shows that part in more detail than the whole page can.
5. **If you need OCR:** follow the common rules, section 3, for `scripts/ocr_issue.py`. Use the original PDF or scan folder. Check the source filename in the page JSON when matching a scan to the image list. Keep extracted text out of the image-only review batches below.

## 3. Check that you can see the pages

Before reading the issue, open the front cover and one interior page with photographs and captions in the file viewer (`view_file`). Note a detail only the image can show, such as which photograph sits beside a particular caption, or what the cover illustration depicts.

- If the viewer returns text, metadata, or nothing for a JPEG, stop and tell the user that this agent cannot view images. Do not continue from `pdftotext` or other extracted text.
- If the page is visible but its small print cannot be read, use crops (step 2.4) for those pages.

## 4. Identify the issue and check the articles it touches

1. View the front and back covers, any spine or gatefold, every contents page, the masthead, colophon or imprint, and any editor's letter. Cross-check the user's metadata against them (issue prompt, section 2, "Establish identity").
2. If the copy is plainly a fragment of the issue, such as the cover and one or two articles from an 80-page magazine, use only its covers and write the article in cover-and-listing mode, without stopping to ask (issue prompt, section 1, Fragmentary copies). Otherwise, stop and ask before drafting when the critical input exception applies (issue prompt, section 1). Keep `.local/issue-work/<run-id>/` so you need not render again after the user replies. Do not stop for optional details that are merely absent (same section).
3. `GET` the publication's article: `python scripts/wiki_api.py request <prod|dev> GET api/article/<publication-slug>`. If the result is a redirect, follow it to the current publication article. Record its slug for the grid update in step 8.9, then take these five things from it:
   - its exact `Title`, which begins the issue title (issue prompt, section 2);
   - its `DisplayTitle`, which supplies the publication name, edition lines, and any candidate logo (issue prompt, section 2, "Logo");
   - its Eyebrow, which decides the issue Eyebrow: `ZINE` gives `ZINEISSUE` (common rules, section 7);
   - its infobox `Country`, which decides which season crosses New Year in the issue title (issue prompt, section 2);
   - its hidden infobox `IssueNumbering`, if it has one (such as `Issue 01`), which sets the printed form of the issue's running number (issue prompt, section 2, "The publication's own numbering"). The rendered page never shows it; read it from the article text.

   If it returns 404, the publication has no article yet. Use its current or final name and propose the article in the Notes for the editor (issue prompt, section 2, "Publication part"). Choose the Eyebrow from the publication type (common rules, section 7), and use no logo.
4. Choose the issue title and slug (issue prompt, section 2) with `python scripts/issue_titles.py "<publication Title>" "<designation as printed>" --country "<Country>" --display "<publication heading chosen for this issue>"` (adding `--numbering "<IssueNumbering>"` when the publication has one), which also prints the display title. Choose the heading with issue prompt section 2, "Logo", and pass it with real line breaks. Settle every problem the script lists before going on. Then `GET api/article/<issue-slug>`:
   - **404:** you will create the article in step 8.
   - **200, and the user asked to update or rewrite this article:** you will update it in step 8. Read its current text now, and keep any `{{HeaderImage …}}` line exactly where it is (common rules, section 7).
   - **200, and this is a retry of your own interrupted publish:** confirm the issue is the one you published and resume at step 8.8.
   - **200, and the user did not ask for an update:** stop and ask before doing more work.
5. Check the other articles the draft may link to: neighbouring issues, contributors, the publisher, categories, and existing cover `file:` articles. Link only to slugs that exist; never write an unverified `Image` or `DownloadsBox` reference. For `IssueNavigation`, confirm immediate neighbors and their current issue slugs in this site and language under issue prompt section 8, "Issue navigation." Record any unresolved direction for the Notes for the editor.

## 5. View every page

Account for every page image from first to last (issue prompt, section 2). Never sample the opening pages.

1. **Up to about 35 pages:** view every page yourself.
2. **More than about 35 pages:** split the pages into contiguous batches of 20 to 30, and give each batch to a `self` subagent through `invoke_subagent`. A `self` subagent has your own tools, so it can view images if you can; the `research` subagent is meant for codebase searches. Run batches in parallel where possible, otherwise one after another. If subagents cannot view images, view every batch yourself, one at a time.
3. Subagents do not see this conversation, so each brief must stand alone. It gives the folder and the exact list of files, says to view every file with the file viewer without skipping any, and forbids `pdftotext` and other extracted text. Add to each batch one page you have already viewed, without saying which. If a subagent's entry for that page does not match what you saw, it could not see its images: view that batch yourself.
4. Each brief asks for one ledger entry per file:
   - the filename; the printed page number or an unnumbered locator; whether it is a single page, a spread, a foldout or an insert. For a fold-out record the PDF positions and check both sides under issue prompt section 8, “IssuePages — thumbnail previews and fold-outs”;
   - its content type: cover, contents, masthead, editorial, ad, advertorial, insert, or blank;
   - for editorial matter: the printed title and section heading, bylines and credits, one or two sentences on the subject and the piece's angle, what its photographs, illustrations or comics show, and any "continued on" or "continued from" notice;
   - for an ad or a blank page: one short line;
   - where a passage would make a strong pull quote, its page and position only. The exact words are copied later from the image.

## 6. Reread what the article will rest on

The ledgers tell you where to look; they are never evidence. Before writing about a page, view it yourself.

1. Reconcile the ledgers into one page map (issue prompt, section 2). Check them against the contents pages you viewed: titles and printed page numbers should match. Where they do not, view those pages yourself.
2. View every page the article will cite or describe: the covers; the masthead and credits pages; every page, continuations included, of each feature, editorial, interview, review, story, comic or portfolio summarised in the prose; and any page behind a sentence about departments, letters or advertising.
3. Transcribe `{{IssueContents}}` from the contents page images and their crops. Check every group, title, description, credit, translation and page label character by character (issue prompt, section 8, "IssueContents").
4. Copy every quotation, including pull quotes, from the page image, not from a ledger (common rules, section 6). As you reread, write each fact and quotation you will use into `.local/issue-work/<run-id>/notes.md` with its printed page number, and draft only from those notes. Record a fact in the page's own words, not already paraphrased: a slip made in the notes passes into the article. Contact sheets are for finding pages; read at full size any page a sentence rests on.
5. Cite printed page numbers. For unnumbered pages, use a descriptive locator such as `(front cover)` or `(unnumbered masthead)`. Where a file name is needed (common rules, section 3), give the PDF page number, such as `(PDF page 4)`, because the rendered files are deleted at the end.

## 7. Research beyond the issue

Search the web (`search_web`) for what was written about this issue when it appeared and since, in the issue's language and in English, and read each source you would cite (`read_url_content` or the browser). Follow issue prompt section 7 for what to look for and where the findings go. Searching never replaces reading the issue.

## 8. Covers, draft, check, and publish

1. **Covers:** unless the user asked for a draft only, upload the front cover and any alternate or flip-book front covers before drafting the `CoverCarousel`, exactly as issue prompt section 8, "Covers from the supplied copy", describes: title "Cover of [issue title]", path `api/article/cover-of-[issue slug]` with no `file:`, then check the `GET api/file/…` result. From a PDF, make the image with `scripts/extract_cover.py` as that section says, never with `pdfimages` and never from `pages/`, which is resized; compare it with the same page in `pages/` before uploading. Otherwise use the supplied file. In a draft, propose the cover File articles under "Files" in the Notes for the editor instead (issue prompt, section 10).
2. Draft the article under both prompts, then silently run every final check in the issue prompt (section 9) and the common rules (section 13). Then run the page check described at the end of this section and correct what it finds. Do not save until it is finished.
   - **Count the words in each body paragraph,** leaving out directives. Over 120 words, split it where the topic turns (common rules, section 4). A paragraph covers one subject, or two or three closely related ones: an article put posing, hair, lava, water and clouds into a single paragraph of 205 words.
   - **When you update an article, compare its infobox with the stored one, field by field.** Keep every correct value. A value the issue does not print, such as an `ISSN`, may be established another way, so look before you remove it. List every field you removed or changed in the report, with the old value and the reason; a value that disappears without a word cannot be told from a mistake.
3. Write the files with Python, using `encoding="utf-8"` and `newline="\n"`, never PowerShell `Get-Content` or `Set-Content`:
   - `.local/issue-work/<run-id>/article.md`: the article;
   - `.local/issue-work/<run-id>/display_title.txt`: the display title under issue prompt section 2, "Display title" and "Logo", with real newlines and no trailing newline. For a new or retitled issue, use the display title `scripts/issue_titles.py` printed in step 4. For a prose-only update, use the stored display title.
4. **Draft only:** give the article in one `markdown` code block followed by the Notes for the editor (common rules, section 11), and skip to step 9.
5. **Create** (the issue slug returned 404 in step 4):
   `python scripts/wiki_api.py request <prod|dev> POST api/article/<slug> --form Title="<Title>" --form-file DisplayTitle=".local/issue-work/<run-id>/display_title.txt" --form Type=Article --form-file Text=".local/issue-work/<run-id>/article.md" --form RevisionReason="Create issue article" --prompts common=<N>,issue=<M>`
   A `409 Conflict` means the article has been created since step 4: stop and ask the user.
6. **Update** (the user asked to update an existing article), and **every later save**, including fixes for save warnings: follow "Update" in common rules, section 11. `GET` the article; write `.local/issue-work/<run-id>/update.json` with Python, holding `CanonicalArticleId`, `Title`, `DisplayTitle`, `Type`, `Text` and a `RevisionReason` that says what changed; run the page check on every sentence you added or changed; `GET` again just before saving and merge if the revision changed; then run
   `python scripts/wiki_api.py request <prod|dev> PUT api/article/<slug> --json ".local/issue-work/<run-id>/update.json" --prompts common=<N>,issue=<M>`
   Never `POST` to an existing slug, and never combine `--json` with `--form` or `--form-file`.
7. Read `Warnings` in every response and fix each one with another update (common rules, section 11, "Save warnings").
8. Load the published page and check that everything renders where the issue prompt places it (section 6, and section 8, "End matter and full article order"): the display title and any Subtitle, the order of the DownloadsBox (when present), CoverCarousel and infobox, `IssueContents` at the end of the lead with its translations, `IssueCredits` beside early body text, pull quotes, each box's Sources footer, IssueNavigation immediately before Citations when present, and citations and categories, with no raw directive text. Follow each navigation card to verify its full title and issue destination. If the issue has a preview, check the sheet, fold-out tabs and captions under the IssuePages instructions in section 8. Reconcile the stub against the source (issue prompt, section 1, "Stub is decided by the source, not by extraction trouble", and final check 14): a preview means interior pages were supplied, so the article must be written in full from them (issue prompt, section 1, "Read the issue; do not generate the article"), and a cover-only stub must have no preview. Before reporting a batch done, list every stub on the worklist and re-verify its source type.
9. **Publication grid for every newly published issue:** follow issue prompt section 9, “Update the publication's CoverGrid,” and magazine prompt section 4, “CoverGrid.” Fetch the publication again in the issue's environment. Update or start the correct grid with the issue's current slug. Use the publication update form of the API command with `--prompts common=<N>,magazine=<M>`, then check the saved publication page. If a retry starts here, reuse the published issue slug and the latest publication revision.
10. Propose the article's eligible official domains (common rules, section 11, "Trusted domains").

### Page check

The writer is the wrong person to check the draft, because the writer reads what they meant. Give the finished draft to a fresh subagent that has not seen your notes, the ledgers or this conversation, and can view images. Run the checker on the most capable image-reading model you can choose, never a smaller or faster one than the writer's: matching words is easy, and noticing that they answer a different question is not. If you cannot start one, do the check yourself after the draft is finished: open each cited page again, and use nothing from memory or `notes.md`.

1. The brief stands alone. It gives the path of `article.md`, the folder of page images, how printed page numbers match the filenames, and the instructions below. It forbids `notes.md`, the ledgers and extracted text, and says that the checker reports faults and does not edit the draft.
2. The checker opens every cited page at full size, with crops for small print, and goes through the lead, the section headings, the body, the pull quotes, the infobox, the credits and the ShortDescription one sentence at a time. A sentence that makes several claims is checked claim by claim.
3. For each claim it writes one line in `.local/issue-work/<run-id>/page-check.md`: the claim, the printed page, the words on the page that support it, copied exactly, and `supported` or `wrong`. A claim with no words to copy is `wrong`, even when it seems likely.
   - Finding the quoted words is not enough. Read the paragraph around them, and the question in an interview, and check that the sentence introducing the quotation describes what the speaker was talking about there. An article said a designer had thought a film of bricks would be easy, “only to discover” that “the geometry is … very complex”. The words were printed, but what the designer said turned out hard was the lighting and the building; the geometry remark came later, about rebuilding each brick.
   - A heading and the few words that lead into a quotation are claims too. An article headed a section “Disney's shift to CG”, when the page said only that the film was its two directors' first all-CG film, and said the lighters had “moved beyond photography”, when the page said they caricatured the colours because photographs can't capture them.
   - Copy the words that limit a statement: “sometimes”, “most”, “on a few occasions”, “in conjunction with”. When a caption, headline or display quote says more than the main text, the main text decides. A caption said animators worked on every third or fourth frame; the interview beside it said they “sometimes” did.
   - Check the verbs and nouns that seem too small to matter: a writer who was told something did not “visit”, and a plug-in is not a “toolset”.
   - Mark a value `other evidence`, not `wrong`, when it is an infobox value that no cited page prints but the issue prompt lets the writer establish another way, such as `Pages` from a complete copy or an `ISSN` verified elsewhere. The writer confirms it under that prompt's rule and removes it only if that fails. A capital letter changed to fit a quotation into its sentence is not a fault.
4. It looks especially for these faults, all found in published articles whose quotations were nearly all correct:
   - two separate statements joined into one, or given a cause, purpose or order the page does not give;
   - something said of one part applied to the whole, such as a matte painting of one object described as the whole set;
   - an action, tool or date moved to another step, such as “animated in” for “built in”;
   - the magazine's own statement credited to a person, or one person's to another;
   - a complaint made stronger, narrower or more general than the reviewer made it;
   - a quotation that merges the body text with a display quote, or drops words the page prints in square brackets;
   - a name, job or background worked out from an email address or from general knowledge;
   - a citation to a page that does not contain the fact.
5. Correct every `wrong` line in the draft from the page image, or remove the claim, then have the corrected sentences checked again, against the whole passage and the checker's own first note on them. A correction can bring in a new fault, or leave a quotation that no longer follows from the words before it. Check the same way any sentence or pull quote changed later, including for a save warning. Repeat until none is left.
6. In the report, list the infobox fields removed or changed (step 2), and give the number of claims checked, each fault found with its correction, any `other evidence` value with what established it, and who made the check: a separate agent, with its model, or the writer. If the check was not done, say so; never report it from memory.

## 9. Clean up and report

1. After the issue and publication grid checks are complete, or once a draft has been given, delete exactly `.local/issue-work/<run-id>`. Resolve the path first, and delete only if the run id is not empty and the path is inside `.local/issue-work/` but is not that folder itself. Never delete `.local/issue-work/` or `.local/`, which holds the API tokens. If a save, a warning or a page check blocked completion, keep the folder and say where it is.
2. Reply with the Notes for the editor (common rules, section 12; issue prompt, section 10).
