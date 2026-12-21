# Magazedia magazine article prompt

Version 37, 21 December 2026 (known issues without an article in the CoverGrid, and the Complete runs categories; section 4). Read `magazedia-common.md` first; this prompt adds the rules for an article about a whole publication. This is prompt metadata, not article text.

You are writing a Wikipedia-style encyclopedic article about **[MAGAZINE_NAME]** for Magazedia, the wiki encyclopedia of magazines, fanzines, journals, mooks and newsletters.

Produce a finished article using the research, editorial, and markup rules below and in the common rules. Research first, confirm the article's title and scope, select the supported content, draft the article, verify and edit it, then publish it and report the Notes for the editor (common rules, sections 11 and 12). Perform these stages silently.

## 1. Research and claim verification — before drafting

### Establish the subject and its boundaries

First establish whether the subject is a real publication, a particular edition or supplement, a fictional magazine, or a broader brand with several publishing runs. Identify the requested edition and relevant period. Keep these entities distinct throughout research and writing:

- The magazine and its individual issues.
- A particular national edition and the wider international franchise.
- The magazine's publisher or parent company.
- The magazine's own digital section and any shared website or platform hosting several brands.
- The original publishing run, subsequent revivals, and any surviving brand, archive, or merchandise business.

Do not transfer one entity's founding date, editorial coverage, audience, ownership, or achievements to another. An international concept date is not automatically an edition's launch date. A shared music website's genre coverage is not automatically the coverage of every magazine it hosts. Include broader organizational context only when its relationship to the magazine is explicit, sourced, and useful to understanding its history or operation. Limit shared-platform descriptions to the magazine's own distribution, content, or development; omit inventories of unrelated platform topics and sibling titles.

Distinguish the publication from its formal catalogue titles and familiar public names. A new key title or ISSN can accompany continued publication; it does not by itself establish closure or a separate product. If the user explicitly limits the article to an earlier title or period, focus on that scope and explain the transition briefly. Otherwise determine whether the requested name still denotes the continuing publication, using verified publisher usage and publication records. When it does, cover the publication's documented history and present status and explain the formal title change. Do not impose a historical cutoff solely because one catalogue record ends. Seek the change date or issue when useful, without inferring it from the last old-title issue found. Keep genuinely separate successors distinct.

### Choose the article title and scope

Apply the common rules on titles (section 2) before drafting. In addition:

- **Brand articles.** An article about a brand with several national editions, titled by the bare name (common rules, section 2), also follows [`magazedia-brand.md`](magazedia-brand.md), which replaces this prompt's structure and editorial-profile rules for that article.
- **Separate articles.** Write two articles only when the change is substantial enough that they are different publications: for example, a new publisher with a restarted issue numbering, a different editorial identity, or a gap followed by an unrelated relaunch under an old name. A straight rename with continuous volume numbering, the same publisher, and the same format or columns is one article. When you split, write the article requested, link it to the other (section 4), and propose the second in the Notes for the editor.

For a title with revivals, research the intervening runs and distinguish their publishers, editors, formats, schedules, and dates where supported. Two verified endpoints do not establish an uninterrupted run or hiatus between them. Do not call a revival the first or only one without evidence. Acquisition of a brand or its rights does not by itself establish resumed print publication. Scope a closure or “final issue” to the run it ended; do not make an earlier print closure exclude later physical issues. Date editorial characteristics and audience claims to the run they describe instead of applying the original magazine's profile to every later incarnation.

### Fictional magazines

Identify a fictional magazine as fictional in both ShortDescription and the opening sentence. Write from the real-world perspective: describe the work in which it appears, its role in that work, and documented creation, design, inspirations, adaptations, and reception. Keep plot context brief and relevant to the magazine.

Distinguish the novel, film, television series, or other continuity when their portrayals differ. Separate fictional editors, offices, dates, and corporate history from real creators, performers, publishers, production designers, and release dates. A book's publisher is not the fictional magazine's real publisher. Separately identify any real promotional issue, prop, or tie-in publication with the same name. Do not invent circulation, issue totals, or publishing history for a fictional title.

Use eligible criticism and production reporting for interpretation or real-world inspiration. An inspected original work, official synopsis, or creator interview may establish straightforward fictional or production details, with the primary label. Cite the source actually inspected; a catalogue description does not prove scenes absent from it. Attribute interpretations to the critic or creator instead of presenting them as established facts about intent.

Use suitable optional sections such as Creation and development, Depiction in the novel or films, and Reception. The real-publication section menu below is not a checklist for fictional subjects. If a timeline is useful, use sourced real-world creation and appearance dates, not an invented in-story publishing chronology. All other sourcing, concision, and markup rules still apply.

### Research proportionately

Seek independent reporting about the magazine's history, publishing changes, editorial identity, and any documented reception or influence. Seek authoritative bibliographic and first-party records for basic publication facts and current status. Use targeted searches combining the magazine name with relevant terms such as `history`, `launch`, `acquired`, `editor interview`, or `circulation`, including searches within suitable newspapers and trade publications. Do not rely on a search for the name alone.

Also look for the issues themselves, because they are the evidence for the editorial profile: digitized issues on eligible archival hosts (for example the Internet Archive), the publisher's own issue archive, and issue and story pages on established digital newsstands (common rules, section 3). Inspect several issues from different periods where available, such as the launch issue, a mid-run issue, and a late issue, and read their contents pages, mastheads, and editor's columns. An editor's column marking a renaming, relaunch, anniversary, or departure is often the best evidence for those events. Read and cite unofficial copies such as the Internet Archive's, but never list them as a place to find the magazine (common rules, section 6, "Where to find copies").

When the local archive at `M:\Magazedia\Magazines (Sorted)\` holds the title, read early, middle, and late issues there as well, and cite them under the common rules' exception for inspected scans (section 3).

Before settling on a stub, make reasonable targeted attempts to find independent coverage and authoritative publication records. Do not stop at the first few retail listings or let one obituary or press release define the entire account of a well-documented title. Equally, do not force a minimum number of sources, facts, sections, or words when further targeted research produces nothing useful.

### Match each claim to evidence

Before drafting, create one internal record per inspected source work or article, even when several share a URL: original author or issuer, hosting organization, verified provenance, relationship to the subject, permitted use, and a complete reusable Citation block. Establish eligibility before using the source. For each proposed factual claim, record the exact assertion, supporting passage or record location, entity or edition, date or period, and event status (for example, announced, scheduled, published, or suspended). For numerical claims, also record the source's metric, unit, population, and qualifiers. These are working notes, never article content.

A claim is eligible for the article only when all of these checks pass:

1. **Direct support:** the supporting source establishes the exact assertion. For prose and table claims, check the source cited at this occurrence; support in another consulted source is insufficient unless it is cited here. ShortDescription and Timeline use the cited-prose support specified in section 4. Merely mentioning the magazine or covering a related topic is insufficient. Break compound statements into their individual claims and check each one separately.
2. **Correct entity:** the source concerns the named magazine, edition, organization, platform, or person. Preserve entity types in summaries: a fashion label is not its designer. Resolve suspected misspellings and identity mismatches with an original byline, masthead, or authoritative record; do not silently normalize unfamiliar names from memory or reproduce a suspected source error without checking.
3. **Correct time, status, and precision:** the source supports the date, timeframe, quantity, and certainty stated. Keep a decision or announcement, its effective date, actual completion, issue cover dates, release dates, and source publication dates distinct. An editor appointed in one month to start in another was not appointed in the start month. A report's publication date does not automatically date the event it reports. A notice giving only a month does not establish a year. Keep time qualifiers attached to the events they date; do not place examples spanning several decades under wording that assigns all of them to one decade.
4. **Eligible source:** the source's provenance and relationship to the subject are established, it meets the common rules on sources (section 3), and it is being used only for the kinds of facts it can support.

Read the relevant source content. Do not use search snippets, uninspected reference lists, remembered facts, guessed URLs, unrelated sidebars, recommendations, or site navigation as substitutes. For scanned issues or documents, inspect the relevant page or record. Verify archived copies under the common rules (section 3) and cite the accessible version actually inspected. Do not claim to have checked inaccessible content.

Preserve the boundaries, actor, and speaker of the evidence. OCR and transcripts can merge columns, advertisements, captions, and mastheads. Use them to locate passages; inspect the original page image when layout determines a name, date, role, or relationship. An advertiser's product distributor is not automatically the magazine's distributor. An interviewer's question is not a statement by the interviewee, and a participant's “I think” or uncertain recollection must not become a definite account. Staff adopting guidelines after an acquisition does not by itself establish that the new owner imposed them. Distinguish actions, intentions, and outcomes: not producing a farewell issue does not establish that none was planned. If the relevant context cannot be established, narrow or omit the claim.

If a source supports only part of a proposed sentence, narrow the sentence to that supported part, supply another eligible source for the remaining claim, or omit it. **Never attach a genuine but insufficient citation to make an unsupported assertion appear verified.** For example, a source establishing a first editor's role does not automatically establish the magazine's founders, original concept date, or international history.

Reconcile event status **per claim**, including separate clauses in the same announcement. Read the source relative to its own publication date. Identify future or conditional wording such as “will,” “due,” “expected,” and “scheduled.” Before converting such a claim into a completed event, locate and cite evidence establishing that exact outcome. Otherwise retain relevant planned wording or omit the detail silently. Do not mechanically convert the source's future tense to past tense because the source is old.

| Mixed-status source wording | Supported treatment without further confirmation |
| --- | --- |
| “The acquisition is complete; the first issue under the new publisher will be the March issue.” | Report the acquisition as completed and the first issue as scheduled. The completed purchase does not confirm which issue was first under the new publisher. |
| “The redesigned May issue was unveiled today; it goes on sale next week.” | Report the unveiled design as established, with the on-sale date still scheduled. Do not downgrade the demonstrated redesign to a mere proposal. |

Use the strongest directly supported status for each fact. A cover date later than the source's date does not by itself make the claim prospective: the issue may already exist. An inspected issue or subsequent account can confirm publication or contents, but does not automatically confirm its exact on-sale date, every distribution channel, later frequency, or closure. A newer source is not automatically better evidence for every detail. Cite the confirming source at the completed-outcome claim; a previously cited announcement alone is insufficient.

When sources give different dates, names, or figures, first check whether they concern the same entity, event, period, and metric. Include relevant discrepancies found on pages consulted for other facts, such as a founding date on a current staff page. A precursor's launch and a later title change are different events, but do not invent a preparatory phase or company-versus-magazine distinction merely to reconcile dates. If the claims still conflict, seek a correction or stronger evidence, such as a contemporaneous issue or record. Do not silently choose the more convenient claim or combine incompatible accounts into one chronology. If unresolved, use a broader statement supported by the evidence, attribute a relevant account precisely, or omit the disputed detail. Describe a material, documented disagreement only as permitted by the common rules (section 1); do not narrate your verification difficulty.

Preserve each claim's resolved status and qualifications in the lead, ShortDescription, body, and timeline. Passing a scheduled date is not confirmation; advance calendars and media kits establish intentions, not implementation. Apply the paired title-and-date check in section 4 before rendering any timeline event.

An issue dated for a particular month is not necessarily an issue released during that month. When only the issue designation is known, write “the Month Year issue” or “the issue dated Month Year,” including in timeline descriptions. Use release or on-sale wording only when that timing is established separately.

For current ownership, editors, formats, frequency, publication status, or audience figures, use evidence that establishes the applicable present state. Follow a recent relaunch beyond its launch coverage to check subsequent developments. An old acquisition report or website-launch announcement proves the historical event, not uninterrupted continuity to today. A historical media kit, masthead, or editorial statement supports its own period; do not extend its staff, practices, audience, or aims across the whole publishing run without support. When only a historical state is established, date the statement to that period or omit it.

For current or revived titles, establish formats separately: regular print issues, special or limited print editions, digital issues, and website content may coexist. Check publisher issue, subscription, and shop pages and, where useful, institutional or established-distributor records for dated physical issues and format-specific delivery details. Distinguish newly published issues from old stock, reprints, facsimiles, and preorders. A digital subscription or an online shop does not exclude physical publication; “digital-first” does not mean “digital-only.” One verified physical issue establishes that issue's existence, not a regular print schedule or uninterrupted run.

Before using “online-only,” “digital-only,” “no longer in print,” or an equivalent exclusion, actively check for contrary format evidence within the claimed period. A news report's wording alone is insufficient to skip that check, and repeated reports derived from the same announcement are not independent confirmation. For physical format, authenticated issue evidence or explicit publisher delivery records can outweigh a general news description. Reconcile their dates and scope before choosing wording. Do not invent an “initially digital, later print” sequence to reconcile conflicting sources without evidence of that sequence. If only digital availability is established, describe that availability without asserting that print does not exist. Failed searches do not prove absence. Apply the resolved format and period consistently in the lead, body, and timeline.

Choose a real publication's opening from the evidence and the subject scope established above. Use an ongoing-publication definition only when ongoing publication is established; use a defunct-publication definition only when cessation is established. Use a former-title definition when the article is specifically about an earlier name or period. A continuing publication still known by the requested name needs an appropriate current definition and an explanation of any formal title change, not an automatic “former” label. Otherwise use a dated event: “***Title*** was launched by Publisher in Year as a [supported magazine type].” If only an announcement is verified, describe that announcement instead. Old sources do not establish either present publication or closure; an active brand website does not prove current print issues. Keep the lead, ShortDescription, body, and timeline consistent about format and period, without explaining missing status evidence.

When neither continuing publication nor closure is established, open with what the publication is, followed by a dated statement of what the evidence shows, and leave status out of the opening. For example: "***Title*** is an American magazine about modified heavy-duty pickup trucks. … Its issues from May 2009 to January 2018 are available on the Zinio digital newsstand." The present-tense identity sentence describes the publication as a work, not its current status, so it must contain no word implying continued publication, such as "currently", "monthly" without a dated source, or "is published". Do not write "was" for a publication whose closure is unestablished. Record the unresolved status in the Notes for the editor.

Do not infer issue totals from age, frequency, the highest numbered issue found, or the number of archived issues; closure from an inactive website; readership from website traffic; or influence from the existence of interviews and features. An archive's item count does not establish an exact issue-number sequence or a complete publishing run. Preserve the source's metric: visitors, unique visitors, visits or sessions, and page views are not interchangeable. Likewise distinguish print runs, circulation, copies sold, and subscribers. Do not add “unique” when the source says only “visitors,” convert one metric into another, or omit an estimate's qualification, reporting period, or necessary attribution. A figure about an anthology or related product does not describe the magazine itself. Keep forecasts distinct in both qualifiers and verbs: report an observed baseline and a projected endpoint separately, rather than saying circulation “had grown” or “reached” a figure that remained a projection.

Preserve the difference between publication frequency, number of regular issues, supplements, yearbooks, and total output. Use unambiguous frequency wording: “every two months” if that interval is established, or “six times a year” if that is what the source states. Do not use either “bimonthly” or “bi-monthly” in article prose or metadata. If a source uses an ambiguous frequency term, verify the intended interval before rewriting it; otherwise omit the frequency. Do not assume “twice a month” and “every two weeks” are equivalent.

### Original-language research and translation

For non-English publications, use eligible sources in the publication's original language as well as relevant English coverage. Translate technical and publishing terms by their meaning in context. Preserve distinctions between a supplement, special issue, separately sold offshoot, and independent title; association with a parent magazine does not prove physical bundling. Distinguish a publication suspension from a confirmed permanent closure, without predicting a return. Use established English terminology where verified; do not let a literal translation imply facts absent from the source, such as free admission, public-road access, or a different kind of event. If a term remains unclear, use a supported broader description or omit the detail silently.

Romanize names and titles under the common rules, section 5.

## 2. Drafting and editorial discipline

Follow the common rules on prose (section 4).

Before choosing structure, write one internal sentence stating what this publication is and what the evidence shows a reader most needs to know about it. Build the lead from that sentence and keep only body material that bears on it. This is an identity statement drawn from cited facts, not a thesis about importance. It is a working note, never article content.

Choose structure **after** identifying the supported material. A brief launch announcement may support only a compact stub; do not expand its same few facts into separate lead, profile, and distribution sections. A substantial source may support several distinct topics, and a well-documented title deserves fuller coverage. Length follows useful evidence, not source count or a section quota.

During editing, give every body paragraph a distinct contribution to understanding the publication's identity, history, editorial work, operation, or reception. Accuracy and availability alone do not make a fact worth including. If removing a paragraph loses no substantive contribution, merge or delete it. Count repeated meaning even when wording, attribution, or headings differ. A concise lead summary and short timeline recap may repeat essential facts; separate body sections must add information.

Apply these checks:

- **One main location per detailed fact:** consolidate acquisitions, readership and influence claims, editorial descriptions, and digital functionality into their appropriate sections. If a Circulation section is used, place detailed circulation figures and comparisons there, with their reporting periods and metrics, rather than scattering them through unrelated coverage prose. Do not redescribe the same newsletter delivery, reviews, interviews, or database under several headings. Combine overlapping subject lists and launch statements into one concise editorial account; retain distinctive practices over repeated aspirations. A review can establish both functional facts and a distinct critical assessment without repeating either.
- **Attributed interpretation:** an interpretation of the publication's role or significance needs explicit support and attribution. Name the critic or source for evaluative claims instead of vague “reportedly” or “has been described.”
- **Editorial profile depth:** a reader should finish the article knowing what an issue of the magazine actually contained. When inspected issues allow it, describe the magazine's usual structure: its regular sections, departments, and columns and what each carried; the typical running order; recurring formats such as tutorials, reader-vehicle features, interviews, reviews, or letters; cover discs, covermounts, and supplements; and recurring events, awards, or tests the magazine ran. Support each with inspected issues, contents pages, or original-text excerpts, and illustrate it with concrete examples (names, subjects, products) from the issues inspected. Where evidence spans different periods, show how the content changed, using dated examples from each era and dating every characteristic to the period it describes. This is the core of the article for most titles, not padding.
- **Examples, not inventories:** the test for an issue example is whether it shows the reader what the magazine was like or how it changed. A sentence that only lists an issue's contents without illustrating a section, a format, an era, or a milestone fails that test; so does an example chosen only because the issue is still for sale. Prefer two or three telling examples per section or era over an exhaustive list. A contents page supports that issue only; call a feature recurring only when explicitly identified or demonstrated across issues within the supported period, and say which issues or period. Do not infer finality from numbering, a digital launch from one archived issue, or standing features from a final issue's retrospective.
- **Direct publication history:** state established bibliographic facts directly and leave routine source identification to citations. A serial record explicitly identifying the final issue can support that fact; a partial holdings list cannot. Do not substitute “final cataloged issue” for an unverified publication endpoint. Retain explicit attribution for genuine disputes or source-dependent assessments. Include measurements, ISSNs, volume/issue codes, name variants, and isolated staff credits only when they resolve identity or explain a material feature or transition. Omit routine inventories of a database's holdings or reporting-period coverage; select substantive facts about the magazine instead. Put title changes and dated staff developments in History or management, not in unrelated coverage prose. Within each historical run or period, normally order event paragraphs chronologically. Move earlier developments before closure or signal a necessary retrospective clearly; do not let source discovery order determine the narrative.
- **Direct, qualified prose:** state verified facts with citations and retain attribution for recollections, opinions, and disputes. Preserve plans as plans without additional research-status commentary. When a dated source uses an ambiguous category distinction, express the supported positive description plainly. Retain an obsolete distinction only when its historical meaning is relevant and explained. Replace repeated passages by consolidation or deletion, not synonyms.
- **ISSNs belong in the infobox:** put every verified ISSN in `{{Infobox Publication}}` (`ISSN=`). Keep it, and the publisher's legal-form suffix, out of the lead and body prose (common rules, section 4, “No catalogue data in prose”).
- **Errata from the publication only:** record numbering, dating, or bibliographic errata only when they were printed in the publication itself (a masthead, cover, contents page, or postal indicia), not typing errors or mislabelings in third-party archive listings, upload titles, or collector filenames.

## 3. Article structure

The required article elements are **one ShortDescription, one Eyebrow, a cited lead, and one Citations block**. An infobox, all body sections, and External links are optional. Footnotes is required only if inline explanatory footnotes are used. Do not create empty sections or explain their absence.

Begin with ShortDescription, then the Eyebrow, then unheaded lead paragraphs, with an optional infobox after the first of them (section 4); the wiki supplies the title from the title you choose under section 1. Use the fewest paragraphs that summarize the supported subject, scope, history, and significance clearly.

Give the lead a hook. The first sentence defines the publication (section 1); the **second states the single most striking verified fact** about it, the one a reader would repeat to a friend. That might be a record circulation, a famous discovery or debut, a landmark cover, a lawsuit or scandal, an unusual format, or an influential editor. State it plainly as a fact, with a citation here or in the body: “In 1976 it published the first interview with …”, not “Notably, it famously …”. An absolute such as “first” or “largest” still needs a source stating that absolute (common rules, section 4). If nothing stands out, continue with the publishing history instead; do not dress up an ordinary fact. Apply the fictional-subject or real-publication status rules as appropriate. Prioritize identity, editorial purpose, and major publication milestones; put routine archive inventories and technical delivery details in the body when useful. Include frequency and a dated issue count only when directly verified; never relabel an old count “as of” today. Do not expand a stub to meet a paragraph target.

For real publications, select, combine, and order these topics according to the evidence. For fictional magazines, use the subject-specific guidance in section 1 instead:

| Optional section | Useful content |
| --- | --- |
| History | Founding and context, ownership changes, editorial shifts, interruptions, relaunches, closure, and other substantial milestones; optional timeline as defined below |
| Editorial profile and coverage | What an issue contained: supported subject areas, attributed aims, regular sections and departments, typical running order, recurring formats, covermounts and supplements, recurring events or awards, and how these changed over time, with dated examples from inspected issues; subsections by era or feature where the evidence is substantial |
| Ownership and management | Applicable ownership structure, publishers, editors with supported dates, headquarters; additional detail beyond the acquisition history |
| Readership, circulation, and business model | Dated and clearly defined audience or circulation figures, distribution, subscriptions, advertising, and paywall arrangements; distinguish print circulation, readership, subscribers, followers, and web visits |
| Digital presence | Substantive website development, newsletters, podcasts, video, or other relevant activity; merge with Editorial profile if otherwise repetitive |
| Notable issues and articles | Issues or articles receiving substantive independent coverage; explain their documented significance |
| Notable covers | Imagery, context, and reaction discussed in independent secondary sources |
| Reception and impact | Documented criticism, influence, awards, and controversies; never an assessment of whether this article has enough sources |
| Notable contributors | Well-sourced people strongly associated with the publication; prose or a concise table; avoid indiscriminate lists or repetition of management details |
| External links | Official site and only other distinct, highly relevant destinations; no redundant links to news, features, and reviews within the same site, and no unofficial copies of issues (common rules, section 6, "Where to find copies") |

End in this order: External links if included, then `{{Citations}}`, then `{{Footnotes}}` only if explanatory footnotes exist. Do not add manual headings above either automatic end-matter block.

Then add category markers and the category bar under the common rules (section 10).

### Small tables

A short table can replace a paragraph a reader would otherwise have to untangle. Use one when it holds **at least four rows** of the same kind of dated fact, such as:

| Table | Columns | Section |
| --- | --- | --- |
| Editors | Editor, Years | Ownership and management, or History |
| Publishers and owners | Publisher, Years | Ownership and management, or History |
| Cover price | Year, Price, Market | Readership, circulation, and business model |
| Circulation | Year, Figure, What it measures | Readership, circulation, and business model |
| Format or frequency changes | Years, Frequency or format | History |

```markdown
| Editor | Years |
| --- | --- |
| Jane Smith | 1980–1986{{Citation …}} |
| John Doe | 1986–1994{{Citation …}} |
```

- Cite every row, in the cell that holds the fact. Leave out a row you cannot support rather than writing `Unknown` or a guessed date.
- Keep it small: two or three columns, plain values, no more than two tables in an article. The prose around it still explains what changed and why; the table only lists.
- A table does not repeat the timeline or the infobox. If a timeline already lists each change of editor, describe them in prose instead.

## 4. Magazine-specific markup

### ShortDescription

The article opens with these two lines, followed by a blank line and the lead:

```text
{{ShortDescription Brief description of the magazine's type and coverage, without its name}}
{{Eyebrow MAGAZINE}}
```

The ShortDescription becomes SEO/meta-description text. Use one concise sentence or descriptive phrase in **plain text only**: no asterisks, Markdown links, HTML, citations, or nested tags. Do not include the magazine's name or research commentary. Its factual content must be supported in the cited lead. A necessary subject name, such as the television series covered by a companion magazine, may appear as plain text.

### Internal links

Use internal links (common rules, section 6) for closely related subjects: a predecessor or successor publication, a title split into a separate article (section 1), a sister or parent publication, an issue article, or the publisher. Timeline descriptions may also link.

### CoverGrid

List verified issue articles in the publication's [CoverGrid](../MARKDIG_EXTENSIONS.md#covergrid). When a publication article is created after some of its issue articles, include those verified issues in its grid. Each newly published issue belongs in the grid even if it has no cover. The grid shows the publication's run, not only what Magazedia has, so issues known to exist get a tile even with no article (“Known issues without an article,” below).

- **Heading and grids.** Put the grids under `## Issues`, before External links or the article's end matter. Rename an existing `## Issue covers` heading to `## Issues` when you edit its grid, because tiles can be placeholders. An article that covers a significant name change (common rules, section 2) gives each name its own grid under a `###` subheading with the name and the years the article gives for it: `### *Intelligent Life* (2007–2016)`, then `### *1843* (2016–present)`. A minor change keeps one grid. A distinct edition or run covered by the same article also gets its own subheaded grid. Use the grid for the issue's edition, name or run.
- **Order.** Keep each grid in publication order and insert the issue in its place. Work out the place from the issue's number, volume and cover date and those of its neighbors; follow the publication's own sequence for seasons, double issues and specials.
- **Entries.** Add one line with the current issue slug. A bare slug uses the issue article's title and primary cover and shows a placeholder when no cover resolves. Use `|#| Title=...` only for a caption the title cannot give. When every tile's caption starts with the same publication name before ` - `, the grid shows only the designations (`Autumn 2007`) and keeps the full title as the image's alternative text, so do not shorten captions yourself.
- **Existing tiles.** If the issue already has a title-only or cover-only tile, add the slug at the start of that line followed by `|#|`. Preserve the curated caption and any explicit cover reference. Match the issue by edition and verified date, number or cover file before reusing the entry. If the issue is already linked in the right grid, leave its entry in place.
- **Known issues without an article.** Give every issue the publication is known to have published a tile in its place, even when Magazedia has no article and no cover for it: a run missing two issues shows two empty tiles among the others, so readers can see the gap. Use a title-only tile, `Title=Dazed & Confused - № 2`, with the title the issue would have under the issue prompt's title convention (section 2, leaving out the parts you cannot establish), or `Title=... |#| CoverImage=file:...` when an uploaded cover exists. Never write a slug for an issue that has no article. An issue is known when a source the article could cite names it (a publisher's or library's list of issues, the Husni guide, an archive or dealer listing with its number or date), or when the run's own numbering proves it: a run with № 1 and № 4 also had № 2 and № 3. Do not add an issue that is only likely, such as a month a monthly may have skipped, and do not guess a date or number the evidence does not give. For a long run of which Magazedia has little, add the known issues between and around those it has; the full list matters most for runs that are complete or nearly so.
- **Completeness categories.** After changing a grid, check the publication's Complete runs categories (“Complete runs,” below) in the same revision.
- **Long grids.** A grid of more than 100 tiles folds: each group shows its first row of covers above a "Show all" button. When a grid passes 100 tiles, divide it into periods with `Group=` lines, each alone on its line with a plain-text label: decades for a monthly (`Group=1970s`), single years for a weekly (`Group=1987`), or volumes for a publication that numbers by volume (`Group=Volume 12`). Every tile after a `Group=` line belongs to that group until the next one. Put a new issue in its period's group, and add a `Group=` line when it opens a new period. Grids of 100 tiles or fewer need no groups.

Use `IssueNavigation` on individual issues only (issue prompt, section 8). Its editor-selected links can cross a verified rename even when the publication displays separate grids for the two names. Grid placement alone cannot verify a neighboring issue.

### Complete runs

Four categories record how much of a publication's run Magazedia holds. They go on the publication article only, never on issue articles, and only when its grids list the whole run as described under CoverGrid, so a reader can check the claim at a glance.

| Category | Add it when |
| --- | --- |
| `{{Category Complete runs: covers}}` | Every issue in the run has an issue article showing its cover: no grid has a title-only tile or a missing-cover placeholder. |
| `{{Category Complete runs: articles}}` | Complete runs: covers applies, and no issue article in the run is a stub (`{{Stub}}`). |
| `{{Category Complete runs: downloads}}` | Complete runs: covers applies, and every issue article in the run has a `{{DownloadsBox}}`. |
| `{{Category Nearly complete runs}}` | The grids list the whole run, and only one to five of its issues lack an article or a cover. |

- **Covers come first.** Articles and downloads each need Complete runs: covers, but not each other: a run can be fully written up with no downloads, or fully downloadable with every issue a stub. A publication with everything carries all three.
- **Nearly complete runs** never appears with any Complete runs category. When the last gap fills, replace it with Complete runs: covers, and add articles or downloads if they now apply.
- **The run** is every regular issue in the publication's numbered or dated sequence, across all the names and editions the article's grids cover. Specials, supplements and one-offs count only when the publication numbered them in that sequence. A publication still being published is complete only up to its latest issue: when a newer issue is missing from the grid, change Complete runs: covers to Nearly complete runs, or remove it.
- **The extent must be established**: the first issue, the last issue of a closed run, and the sequence between, from cited sources or the run's own numbering. When the extent is uncertain (no known final issue, unexplained gaps in the dates), add none of these categories.
- **Check, never assume.** Open the issue articles to check stubs and download boxes; a grid tile shows a cover, but not whether its article is a stub or has a download. A wrong "complete" misleads readers and collectors, so leave a category off when in doubt.
- **Keep them true.** Whoever adds or removes an issue, a cover or a download, or changes a grid, adds or removes these categories in the publication's next revision.

### Infobox Publication — optional publication facts

An infobox is a facts box beside the article. Every publication article uses the `Publication` type, whatever its Eyebrow: magazines, zines, journals, newsletters, and mooks share it. Add one when at least three of the fields below are verified; otherwise omit it. Place and split it under the common rules (section 8).

```text
{{Infobox Publication
Publisher=[Publisher (years)] |#|
Editor=[Current or final editor] |#|
Frequency=[Verified schedule] |#|
FirstIssue=[First issue designation as printed] |#|
Country=[Country] |#|
Language=[Language] |#|
ISSN=[ISSN (medium)]
}}
```

| Key | Repeats | Evidence and scope |
| --- | --- | --- |
| `Publisher` | Yes | Publisher or parent company. Repeat for successive publishers, in order, each with its supported years: `Petersen Publishing (1963–1996)`. |
| `Founder` | Yes | Person or company that founded the publication. |
| `Editor` | Yes | Current editor, or the final editor of a closed title. Earlier editors belong in the prose. Repeat only for joint editors. |
| `Frequency` | | Current or final schedule in plain words: Monthly, Every two months, Quarterly, Two issues a year. Follow section 1's frequency wording. |
| `PublicationFormats` | | Formats currently or last published, such as `Print, Digital`, established under section 1's format rules. |
| `FirstIssue` | | Designation of the first issue as printed: `March 1980` or `No. 1 (Winter 2000/2001)`. |
| `FinalIssue` | | Designation of the final issue. Only when closure is established. |
| `Country` | | Country of publication. |
| `IssueNumbering` | | Hidden: never shown on the page. Only an editor sets it; never add or change it. When the publication brands its issue numbers in one printed form on every cover and in its own listings (such as "Issue 01"), propose `IssueNumbering=Issue 01` in the Notes for the editor (issue prompt, section 2). |
| `BasedIn` | | City of the editorial office. |
| `Language` | Yes | Language of the editorial content. |
| `Circulation` | | One figure with its year and what it measures: `55,000 print run (2016)`. Never a web-traffic figure. |
| `ISSN` | Yes | Each verified ISSN, with its medium when there are several: `0198-1056 (print)`. |
| `Website` | | The official site as a Markdown link whose text is the bare host name: `[032c.com](https://032c.com)`. |

- Values are plain text, except `Website`, which is a link: the publication's live official site; if that is gone, a working archive capture of it (common rules, section 6, "Websites"), or the official place its issues now live, such as the creator's YouTube channel written as `{{YouTubeLink Channel=… |#| Label=…}}`. Never an unofficial copy of its issues, such as an Internet Archive collection (common rules, section 6, "Where to find copies"); with no official site or capture, omit the field.
- The `Website` link's destination is the full URL, with `https://` or `http://` and any path: `https://www.bfi.org.uk/sight-and-sound`. Its visible text is only the host name, with no protocol, no path, no trailing slash, and no leading `www.`: `[bfi.org.uk](https://www.bfi.org.uk/sight-and-sound)`. Keep any other subdomain, because it is part of the address: `[dnd.wizards.com](https://dnd.wizards.com/)`. An archive capture shows its archive's host: `[web.archive.org](https://web.archive.org/web/20181214000000/https://www.weeklystandard.com/)`. Never write the URL itself as the value. Saving reports a `Website` that breaks this rule, with the value to write instead. Italicize publication names. Do not add internal links inside the infobox.
- Do not put Citation or Footnote tags inside the infobox.

### Timeline — optional publishing chronology

A Timeline renders significant events as a vertical chronology with hollow markers, dotted connecting lines, event headings, italic dates, and descriptions.

Use it when a visual chronology improves the history, normally when at least three substantial, reliably sourced milestones can be ordered. Relevant events include launches, acquisitions, title changes, suspensions, relaunches, format changes, and closure. Do not force a timeline into a stub or invent events to reach a count.

Place one timeline within History, normally under `### Publishing history timeline`. A standalone top-level chronology may instead use `## Publishing history timeline`. The section heading belongs outside the block. `Title` inside the block is an individual event heading, not the whole timeline's heading.

For a fictional subject, use Creation and development prose and a Creation and appearance timeline heading in place of History and Publishing history timeline. The evidence-before-timeline rules below apply equally to that real-world account.

```text
{{Timeline
Title=[First event heading] |#| Date=[Verified date or period] |#| Description=[Concise first event summary]
|~|
Title=[Second event heading] |#| Date=[Verified date or period] |#| Description=[Concise second event summary]
|~|
Title=[Third event heading] |#| Date=[Verified date or period] |#| Description=[Concise third event summary]
}}
```

| Property | Requirement |
| --- | --- |
| `Title` | Required for every event; short factual heading in plain text |
| `Date` | Optional; supported date or period; the renderer supplies italics |
| `Description` | Optional; concise narrative text supporting standard Markdown bold, italics, links, and `{{YouTubeLink}}` |

- Use exactly the PascalCase names shown. Only `Title`, `Date`, and `Description` are supported event properties. Do not invent `Sources=`, `Citation=`, or date-range properties.
- Use `|#|` between properties within one event and `|~|` between events. Do not use ordinary pipes, commas, bullets, or repeated Timeline tags as event separators. Neither separator may occur literally inside a property value, except inside a `{{YouTubeLink}}` in a Description.
- Open with `{{Timeline` on its own line; close with `}}` on its own line. Put each event on one source line and each `|~|` on its own line. Do not indent the block or add an inner code fence.
- Order events earliest to latest. Use only source-supported precision: year, month and year, exact date, or documented period. Do not invent precise dates. Use ranges for events or phases that actually span the stated period, not as a substitute for a disputed date. A single acquisition should not be dated with the entire later ownership period. Use “present” only when continuity is verified.
- An undated event belongs in a chronology only when its relative position is supported. Otherwise use prose or omit it. Never use “Unknown,” “TBC,” or a research explanation as a date.
- Keep descriptions to one or two concise sentences about the publishing event. Omit `Description` when it would add only a routine serial identifier or repeat `Title` and `Date`. Italicize magazine names in titles and descriptions, and use bold sparingly in descriptions. Titles support only `*italics*` and `**bold**`; do not put links or other markup in them. Keep dates unformatted because the renderer styles them.
- **Do not nest Citation, Footnote, or other custom tags inside the Timeline payload,** except `{{YouTubeLink}}`, which works in descriptions.
- Derive each event from the completed, cited History prose. First identify the exact preceding sentence or sentences and their attached citations. Using the existing internal claim record, pair the entity, action, status, date type, and date with the original supporting passage. Keep this mapping internal; it does not add Timeline properties. A fact stated only in the lead or a later section is not eligible. Check the first event's launch date as carefully as later milestones.
- **Choose `Title` and `Date` together, then write `Description` from the same supported event.** For example, “appointed in February, scheduled to start in June” supports an appointment event in February. It does not support a confirmed start event in June. Use the appointment milestone, retain scheduled wording if the planned start is itself worth including, or establish the actual start in cited History prose first. Read the three fields together: compression must preserve status, attribution, and date qualifications. A cautious description cannot repair an overconfident title. A “by” date cannot become an exact event date.
- Check every descriptive claim against both the preceding prose and its original source. The prose must support equal or greater precision; repetition alone does not verify a claim. If a useful milestone lacks the necessary cited History sentence, add that supported sentence before creating the event; otherwise narrow or omit it. Never introduce a date merely to reach three milestones. Repair failed claims everywhere and reassess whether the remaining timeline is useful. Do not insert source links or hand-typed reference numbers as substitute citations.
- Use the prose for historical context and consequences and the timeline for brief milestones. Do not copy entire paragraphs into it.

## 5. Final verification

Perform these passes silently, together with the common final checks (section 13), and correct the article before publishing.

1. Match every factual assertion in the lead, body prose, and tables to a supporting passage in the citation actually attached to that occurrence. Confirm the correct entity, actor, speaker, period, precision, and source eligibility, including provenance for archived copies and catalogue qualifications. Check numerical metrics, units, populations, and qualifiers against the source's wording. Preserve page context, catalogue-field scope and date-precision notes, intentions versus outcomes, appointment versus start dates, and issue versus release dates. Reconcile conflicting accounts as well as announced and observed outcomes per claim across the inspected sources. Narrow, correctly cite, or remove claims that fail.
2. Check the opening sentence separately: verify the requested scope, current use of the name, and evidence for ongoing publication, cessation, or a former-title relationship. Do not equate the end of a catalogue title record with the end of the publication. If status is not established, use the identity-plus-dated-evidence opening from section 1, with no word implying either continuation or closure. Confirm that the article title follows section 1's scope rules and the common title rules (section 2), and that the lead names any former title. Verify any format exclusion against section 1's contrary-evidence check and scope each closure to its publishing run. Compare the lead, ShortDescription, tables, and timeline with the verified account: subject type, format, publishing run, date precision, and event status must agree. Keep fiction separate from real-world facts. For each timeline event, perform section 4's paired title-and-date check against the exact preceding cited History sentence and source passage. Read its title, date, and description together; restore any dropped qualification or repair or remove the event.
3. Audit each distinct source against its reusable Citation block. Inspect the article header and byline separately from the passage supporting the claim; extracting body text alone is not a metadata check. Check credited authorship, date, original title, publication or issuer, inspected URL, and any disclosed participation in the subject or issue. Recheck missing author and year fields against the displayed byline and publication or update date. Distinguish original works and excerpts from catalogue descriptions and host-page commentary. Apply required primary labels consistently and only in `title`. Update every repeated block from the corrected source record; omit only genuinely unknown metadata.
4. Check the editorial profile against section 2: when inspected issues allow it, a reader can tell what an issue contained, how it was organized, and how that changed over time, with dated examples. Then apply the relevance and paragraph-deletion checks: remove repeated meanings, contents lists that illustrate nothing, routine database-coverage descriptions, unrelated platform details, and sections with no substantive contribution. Check issue-level scope, sales-copy limitations, attributed interpretation, translated terminology, chronological wording, and unambiguous frequency intervals. Keep supported short lead and timeline summaries; omit unresolved details silently. Apply the prose-register tests in the common rules (section 4), and identify every company, person, and earlier title at first mention. Check every name in a non-Latin script against the common romanization rules (section 5): romanized with the original script at first mention, romanized alone afterward, and every reading verified. After these edits, recheck every merged or shortened sentence against its source, claim by claim. Superlatives, scope words, negations, reporting periods, and the condition attached to an estimate must survive; no name, number, or date may appear that the cited source lacks.

Then check the lead's second sentence: it is the most striking verified fact, stated plainly and cited, or ordinary publishing history when nothing stands out (section 3). Check any table against section 3's small-table rules: at least four rows, each cited, no placeholder values, no repeat of the timeline or infobox, and no more than two tables.

Then check the markup specific to this prompt: any infobox is `{{Infobox Publication` and uses only the keys above; any timeline uses only documented properties, has `Title` for every event, uses both separator levels correctly, contains no nested custom tags other than `{{YouTubeLink}}`, and its facts have passed the separate evidence check.

## 6. Notes for the editor

Use these items, together with the common items (section 12):

- **Title and slug:** the article title and URL slug you chose. If they differ from the requested name, say why in one sentence (for example, a renaming), and say whether you kept one article or split it, and why.
- **Status:** whether continuing publication or closure is established, and if neither, the latest dated evidence found.
- **Conflicts:** material disagreements between sources (dates, names, figures), which source you followed, and why.
- **Left out:** notable claims you omitted for lack of eligible evidence, including claims common on Wikipedia or fan sites, so the editor knows they were checked rather than missed.
- **Unverified readings:** names in non-Latin scripts whose romanization you could not verify.
- **Related articles:** linked articles, and related subjects that have no article yet and could be added.
- **Run:** any Complete runs or Nearly complete runs category added or removed (section 4, "Complete runs"), and the known issues added to the grid without an article, with the source that names them.

Now produce and publish the finished article about **[MAGAZINE_NAME]** following all rules above and in the common rules.
