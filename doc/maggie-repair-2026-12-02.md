# MaggieTheBot audit and repair, 2 December 2026

The owner asked to fix the bot's instructions, have it reload them, and check its work again for errors. The owner then
chose to split the repair: mechanical fixes by script, judgment fixes by the bot.

## Instructions

Issue prompt 21 and write-issue 4 (`28f32de`) say that a cover File article is titled "Cover of [issue title]" and
uploaded to `api/article/cover-of-[issue slug]`, never with `file:` in the path. They also say to stop if the
`GET api/file/…` check after an upload returns 404. The version bump made `wiki_api.py` refuse the bot's article saves
until it reread the prompts, which it did by 19:27 UTC. Every cover it uploaded after that has the right slug and title.

## Audit (production, about 19:10 UTC)

1,034 articles and 869 files that MaggieTheBot created on 2 December were checked in two ways: with the site's own save
warnings, through a throwaway program calling `ArticleSaveWarnings`, and against the prompt rules the API does not
enforce. The bot fixes what the API warns about, so only 7 save warnings remained, all display titles missing the
publication's logo or styled name. It broke the rules that nothing checks:

| Problem | Articles or files |
| --- | --- |
| Cover file at `…-front-cover` (from 14:00 UTC) or another non-standard slug | 241 |
| Cover file at a pre-rename `cover-of-…` slug (the 2 December title renames moved issues, not their covers) | 61 |
| Cover file at the right slug but titled "Front cover of …" or similar | 86 |
| DownloadsBox, CoverCarousel or infobox above the first paragraph | 273 |
| Infobox `Issue` not in the title's form ("Issue 35" for "№ 35") | 225 |
| No `{{Citation}}` at all | 176 |
| Caption on a single cover | 77 |
| Link to a publication slug that does not exist | 13 |
| Unused uploads (logos, eight Playboy Argentina covers) | 22 |

## Mechanical repair (script)

`scripts/repair_issue_layout.py` planned all 720 issue articles the bot created on 2 December (read-only), then applied
the 473 that needed a change, through the API as MaggieTheBot, each as an ordinary revision:

| Change | Articles |
| --- | --- |
| Cover file moved to `cover-of-[issue slug]` (and titled "Cover of …"), article's `CoverImage` updated | 275 |
| Cover file retitled "Cover of [issue title]" at its existing slug | 84 |
| DownloadsBox, CoverCarousel and infobox moved below the first paragraph | 275 |
| Infobox `Issue` set to the title's designation (same numbers only) | 214 |
| Display title's first line set to the publication's display title (logo or styled name) | 12 |

Result: 473 repaired, 0 skipped, 0 failed (`.local/maggie-repair/apply.log`). Afterwards every repaired article was read
back: its text matched the plan, no box sat above the first paragraph, every `CoverImage` answered at `api/file/…`, no
old cover slug was still current, and every moved file had its new title.

Before production, the script ran on development against copies of five production articles under the bot's actual
slugs. A forced article failure confirmed that cover files already moved are put back. Running the plan a second time
on the repaired copies found nothing left to do.

Captions were left alone: about a dozen of the 77 are allowed (split-run, subscriber, flip-book and limited-edition
covers), and many carry photographer or artist credits found nowhere else in the article.

## Left for the bot

`.local/maggie-worklist-20261202.md` (Git-ignored) lists 450 articles:

- 176 with no citations;
- 77 single-cover captions to keep or remove under the Captions rules;
- 225 leads and citations to bring into line with the title's designation;
- 12 infobox `Issue` values the script would not settle ("Issue Seven", "Anno XXXVI, N°8");
- 13 broken publication links, 1 missing file and 22 unused uploads.

## MediaWiki syntax since about 19:40 UTC

After rereading the prompts, the bot uploaded covers correctly and put boxes in the right order. But every issue article
it created from about 19:40 UTC was written in MediaWiki syntax: `[[Title|slug]]` links (in the infobox's
`Publication=` too), `== Heading ==` headings, and covers with no `AltText`. The live pages showed the raw markup. The
common prompt already forbade it (section 6, "Markdown and formatting"), but nothing checked.

- **Warnings and prompt:** the API now warns about MediaWiki markup, covers with no `AltText`, boxes above an issue
  article's first paragraph, issue articles with no citations, and an infobox `Issue` unlike the title. Common prompt 23
  forbids MediaWiki markup outright ([release](release-mediawiki-warnings-2026-12-02.md), 22:13 and 22:21 UTC).
- **The bot's own fixes:** between 21:57 and 22:12 UTC, before the release, the bot fixed its MediaWiki articles and
  their cover files itself (113 revisions from 22:00). The owner reported it was doing so, and the planned bulk
  conversion was dropped so as not to overwrite its edits.
- **What it did not reach:** at 22:15 UTC, 16 live pages still held MediaWiki markup (plus `wiki:issue-credits`, which
  only mentions `[[...]]` inside code). `.local/maggie-repair/mw/convert_mw.py` converted them through the API as
  MaggieTheBot, checking that every link target exists and saving only pages unchanged since the plan. All 16 saved
  (`.local/maggie-repair/mw/apply.log`):
  - 7 cover and logo File articles: links became `[*Publication*](/slug)`, and one `[[Category:Magazine Covers]]` line
    was dropped, since no other cover file has a category;
  - `look-in` (a bot article from 30 November): headings became `##`, apostrophe emphasis became `*…*`, and the
    `== References ==` heading above `{{Citations}}` was removed;
  - *Playboy* (Argentina) № 84 to № 91 (17:01 UTC): the infobox link became `[*Playboy* (Argentina)](/playboy-argentina)`,
    the infobox got its missing `|#|` separators (it had rendered as one run-on field), and it moved below the first
    paragraph. These eight still lack their ShortDescription, Eyebrow, CoverCarousel and citations, which is on the bot's
    worklist.
- **Check at 22:30 UTC:** the deployed warnings were run over all 1,200 articles the bot created on 2 December. No
  MediaWiki markup, missing `AltText`, or box above the lead remains. Left: 361 issue articles with no citations (none
  lost any; the audit's 176 counted only the 720 on its slug list) and one infobox `Issue`. The worklist has a new first
  section for these.
