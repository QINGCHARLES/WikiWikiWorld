# Categories: plan (draft for the owner, 2026-12-02; updated 2026-12-03)

Written overnight at the owner's request ("come up with a plan for how we do that, both code and content — should
these categories be somewhat automated? can a user lay out a category into sections. should a category warn a user
that not all the category items are linked from a category?"). Each decision at the end has a default, so work can
start from the defaults if you agree.

## Status (3 December 2026)

Agreed with the owner on 3 December and built (see [category pages](category-members.md)):

1. **A category page is an ordinary article.** Write anything on it; `{{CategoryMembers}}` (renamed from
   `{{CategoryArticles}}`) lists the members, found by the page's own slug.
2. **Automatic pages:** a category with members but no written page shows its members, titled with the label editors
   use, with a "Write this page" link. Automatic pages are `noindex` until someone writes them (decided while building:
   about half of all categories have one member).
3. **"You forgot the list" save warning** on a category page with members and no marker.
4. **`{{CategoryMembers SkipLinked}}`** lists only the members the page does not link anywhere, for sectioned pages.
   The owner chose the name over "Unlisted" (which reads as "hidden") and "SkipAlreadyLinked" ("already" suggests
   only links above the marker). It replaces the automatic "Other" section in sections 3 and 4 below: nothing is appended
   to a written page, and notes beside entries are written on hand-listed links rather than with a note syntax.

Also discussed: facet categories accept written pages like any category (intro, notes, sections, footnotes), but an
editor never overrides facet membership on the page; a wrong membership is fixed in the member's data.

**Topics applied (night of 3 December).** The owner asked for the plan to be tested on development, applied to
production, every article moved to the right categories, and the home pills to filter the grid. Done as follows:

- **Vocabulary:** the 46 pill topics (`IndexModel.Categories`). About 100 genre categories were mapped onto them
  ("Fashion magazines" → Fashion & Beauty, "Erotic magazines" → Adult, "Gaming magazines" (tabletop) → Games &
  Puzzles, "Horror magazines" (film) → Film, TV & Radio, …) and **replaced** on every article, as the owner chose.
  Fact categories (country, language, frequency, founding and closing years, defunct), publication groups (Vogue, GQ,
  Playboy magazines) and maintenance categories were left alone. Genres with no fitting topic were also left alone:
  *Lifestyle magazines* (214), *Magazines* (24), *Digital magazines*, *Pop culture*, *Cultural*, *Entertainment*,
  *Enthusiast*, *City and regional*, *Online*, *Video* and *Fictional magazines*. The owner decided the next day
  (3 December, afternoon): the subject-like ones (Lifestyle, Magazines, Pop culture, Cultural, Entertainment,
  Enthusiast, City and regional) are removed, since every member already had topics; *Digital*, *Online*, *Video* and
  *Fictional magazines* stay as facts about the kind of publication.
- **Groups:** members of the Playboy groups get Men's Interest and Adult; GQ, Men's Interest and Fashion & Beauty;
  Vogue, Fashion & Beauty; Marie Claire, Women's Interest and Fashion & Beauty.
- **Publications with no genre category** (about 700) were given topics by reading each one's short description;
  city magazines and newspaper supplements went to General Interest, airline and city-guide titles to Travel &
  Outdoors, alumni magazines to Education & Careers. The owner chose to trust these picks rather than review them;
  fix any on the article itself.
- **Issues** take their publication's topics (the publication whose issue list or cover grid names the issue, else the
  one the issue's lead links to first). The 30 issues neither rule matched were matched by hand in the afternoon pass.
- Every change was saved through the API with a revision reason naming the topics added and the genres replaced. The
  mapping, the hand-chosen topics and the scripts are in `scripts/topic_migration/`.
- **Home pills filter the grid** (`/?category=<slug>`, swapped in place with JavaScript), instead of opening category
  pages. Category pages for topics work too, as automatic pages, once a topic has members.
- **Writers:** `prompts/magazedia-common.md` version 24 tells article writers to use only the topic list.

**Topic warnings for bots** (owner, 3 December): `scripts/wiki_api.py` warns, without blocking the save, when an
English Magazedia publication or issue has no topic, carries a retired genre category, or (an issue) lacks topics its
publication has. Fact, group and maintenance categories are never checked. Bot-only: the web editor shows no such
warning, by the owner's choice, and a cover stub with little information may rightly have no topic.

Not built: `Filter=` and `GroupBy=` options, covers grid, facets, maintenance categories, and a home pill for a topic only some sites use (pills are still the same on every site).

After the migration every one of the 46 topics has members (on the development copy of production: Fashion & Beauty
695 articles, General Interest 579, News & Politics 448, down to Law & Justice, Paranormal & Esoteric, True Crime and
Military & Defence with 2 each). The grid only shows articles with a cover or header image, so a small topic's pill can
still show a short grid or the "Nothing in … has a cover or header image yet" message. **All 46 pills stay** (owner,
3 December): the small topics are small only because the titles ingested so far lean toward fashion and culture.

### Topic decisions (3 December 2026)

Agreed with the owner while discussing the follow-up work:

- **One set of topics: the home pills are the source of truth** (confirmed by the owner, 3 December). Having the
  home pills and the article categories as two vocabularies is wrong. The pills' topics become the vocabulary, and a dry-run script maps the articles'
  topic categories onto them (Fashion magazines → Fashion & Beauty, Automotive → Transport & Vehicles, Erotic → Adult).
  Facts from the infobox, publication groups and maintenance categories are other kinds, not a second topic set.
- **Topic names carry no noun:** "Fashion & Beauty", not "Fashion & Beauty Publications". The site is about
  publications; topics also hold issues and, later, publishers and people; and the kind (Magazines, Zines,
  Newsletters) is its own generated category, combined with a topic through `Filter=`. A written category page may use
  a longer display title, and its first sentence can say "Magazines, zines, newsletters and other publications about …".
- **Topics are Title Case with "&"**, as on the pills; generated fact categories stay sentence case ("American
  magazines").
- **More than one topic per publication or issue** is allowed and expected (*Playboy*: Men's Interest and Adult).
- **Adult** is the audience topic for sexual content. It takes in erotic (the current *Erotic magazines* category
  merges into it), explicit and pornographic titles, glamour and pin-up, fetish and BDSM, contact and swingers'
  magazines, adult comics and manga, the adult industry's trade press (also Trade & Professional), gay and lesbian adult
  titles (also LGBTQ+), and **naturism and nudism** (the owner's call: readers expect to find them there; they may also
  carry Travel & Outdoors). Subtopics such as Erotic, Glamour & pin-up, Fetish, Contact & swingers and Naturism &
  nudism are added once there are enough titles. Sex education and sexual health go in Health & Medicine.
- **Category pages can have a header image** with `{{HeaderImage file:…}}` (checked on development, 3 December).

## Where we are (live English Magazedia, 2 December 2026)

| Fact | Number |
| --- | --- |
| Articles | 1,901 |
| Articles with at least one `{{Category}}` | 601 (5.2 categories each) |
| Category references | 3,144 |
| Distinct categories | 508 |
| Categories with exactly one member | 252 |
| Categories with 10 or more members | 46 |
| Category pages (written `category:` articles) | **2** (`fashion-magazines`, `publications-without-a-header-image`) |
| Publication articles with categories | 525 of 848 |
| Issue articles with categories | **30 of 635** |
| Home page category pills | 46; 43 have no members at all, and **all 46 return 404** because none has a page |

What already works: `{{Category Label}}` / `{{Category Label|#|slug}}` in article text, immutable slugs
([category-slugs.md](category-slugs.md)), membership indexed on save into `ArticleCategoryMemberships`
([category-membership-schema.md](category-membership-schema.md)), and `{{CategoryArticles}}` (now `{{CategoryMembers}}`) on a Category-type page,
which lists members 100 per page ([category-members.md](category-members.md)).

The three problems that matter most:

1. **Categories have no pages.** A category only has a page if someone writes a `category:` article, so 506 of 508
   categories are 404s, including American magazines (179 members) and every home page pill.
2. **The vocabulary is ad hoc.** The home pills use a curated taxonomy ("Fashion & Beauty", `fashion-beauty`); the
   articles use their own labels ("Fashion magazines", "Men's magazines" and "Men’s magazines" as two spellings). Half the
   categories are singletons.
3. **Most categories describe facts the infobox already holds** (country, language, frequency, founding decade,
   defunct, issue year), so they are typed twice and drift apart, and issues get almost none.

## Recommendation in one paragraph

Split categories into three kinds. **Topics** are a small curated taxonomy, written by people and the bot.
**Facets** are generated automatically from structured data (infobox, eyebrow, issue title), never typed. **Maintenance**
categories are generated automatically and shown only to editors. Every category that has members gets a page
automatically, even with nothing written; a written category article adds an introduction and, optionally, sections.
Sections are written in the category article; members that no section lists fall into an automatic "Other" section, so
nothing is ever hidden, and the page and its save warn editors how many members that is.

## 1. Three kinds of category

### Topics (curated, written)

What a publication is about. A fixed vocabulary: the 46 home page topics as the top level ("Fashion & Beauty",
"Music", "Computing"…), plus subtopics under them as they are needed ("Skateboarding" under "Sport & Fitness").

- Written as today: `{{Category Music}}` in the article. The save warns about a label that is not in the vocabulary
  ("'Music mags' is not a Magazedia topic; did you mean Music?") instead of silently creating category 509.
- The vocabulary lives in one place: a site-level list (like the infobox schema JSON), not in the home page code.
  The home pills become "the top-level topics", read from that list.
- Topic pages may have parents: a subtopic page says `{{ParentCategory Sport & Fitness}}`; the parent page shows its
  subtopics as pills above its members.

### Facets (automatic, generated)

Derived at save time from data the article already has, stored as ordinary memberships (so the existing listing and
indexes work unchanged), marked as generated so they never need writing:

| Facet | Source | Example categories |
| --- | --- | --- |
| Country | Publication infobox `Country` | American magazines, British magazines |
| Language | `Language` | English-language magazines |
| Frequency | `Frequency` | Monthly magazines, Quarterly magazines |
| Founded | `FirstIssue` year | Magazines founded in the 1990s |
| Status | `FinalIssue` present | Defunct magazines |
| Kind | Eyebrow | Magazines, Zines, Journals, Newsletters |
| Publication | Issue's infobox `Publication` link | 032c issues, GQ (USA) issues |
| Issue date | Issue title's date part (scripts/issue_titles.py rules) | Publication issues dated 2017, dated Summer 2017 |
| People | `{{IssueCredits}}` names, cover subjects | Issues referencing Will Welch, covers featuring Brad Pitt |

This is the part that brings issues in: today 30 of 635 issues have categories; with facets every issue gets its
publication, year and language for free.

The existing hand-written facet categories ("American magazines" in article text) are migrated: once a facet
generates them, a maintenance script removes the now-redundant `{{Category}}` lines through the API (one revision per
article, as MaggieTheBot, with a dry-run report first, like the issue-title rename).

### Maintenance (automatic, editors only)

"Publications without a header image", "Issues without a cover", "Articles with save warnings", "Stubs". Generated the
same way, listed on their pages, but not shown in an article's category list to readers (only to signed-in editors).

## 2. Every category gets a page

When `/category:<slug>` has no written article but has members, render an automatic page: the category's label as the
title, a one-line description from its kind ("Magazines published in the United States"), and the member list (covers
grid for publications and issues, the existing text list otherwise). When there are no members and no page, it is a 404
as now. A written category article replaces the automatic page and is where the introduction and sections go.

This one change fixes the missing pages of categories that have members, and it is small: the route already exists; the
fallback renders the existing member list component.

*Built 3 December as the text list only; the one-line description and covers grid are not built. It does not fix the
home pills: on production, 43 of the 46 pill categories have no members, so they are still 404s, and the other three
have one member each. The pills need the topic vocabulary (section 1) or a decision to hide empty ones.*

## 3. Sections on a category page

Yes, a person can lay a category out in sections, in the written category article:

```markdown
The magazines that defined London's 1990s club scene.

## The style press
[i-D](/i-d), [The Face](/the-face) and [Dazed](/dazed) …

## Club and dance titles
{{CategoryMembers Filter=Topic:Dance music}}

## Everything else
{{CategoryMembers SkipLinked}}
```

Two ways to fill a section, both optional:

- **By hand**, with ordinary links, when the order and selection are editorial. *Built.*
- **By filter**, `{{CategoryMembers Filter=…}}` (*not built*), which lists the members that also have another category or facet
  (`Country:United Kingdom`, `Decade:1990s`, `Topic:Dance music`), so a big category can be split without curating
  hundreds of links. A `GroupBy=Decade` (or `Country`, `Publisher`, `Letter`) option makes one heading per value
  automatically.

## 4. "Not every member is listed" warning

Recommended: **never hide members, and tell editors.**

*Decided 3 December: `{{CategoryMembers SkipLinked}}` lists the members the page does not link anywhere, and a category
page with members but no marker gets a save warning. There is no automatic "Other" section; the two bullets below
describe the original proposal, kept for the record.*

- `{{CategoryArticles Unlisted}}` lists the members not linked or listed anywhere else on the page. If the written page
  has sections but no `Unlisted` marker, the renderer appends an "Other" section automatically, so readers always reach
  every member.
- Saving a category article returns a save warning: "12 members of this category are not in any section; they appear
  under Other." Editors see the same count in a small note at the top of the page; readers do not.
- A member linked by hand but no longer in the category (its category line was removed) gets the opposite warning on
  save: "the page links The Face, which is not in this category."

## 5. Content workflow

1. **Settle the topic vocabulary** (you): confirm the 46 top-level topics, then a first list of subtopics. I can draft
   the subtopics from the 508 existing labels and the archive's folder names.
2. **Map the existing 508 categories** (script, dry run for your review): facet-like ones → their facet (removed from
   text after the facet ships); topic-like ones → a topic or subtopic ("Fashion magazines" → Fashion & Beauty);
   duplicates merged ("Men's" / "Men’s"); singletons reviewed in a list.
3. **Change the prompts**: the bot adds topics only (from the vocabulary), never facets; the common prompt's
   categories section is rewritten around the vocabulary.
4. **Write the top-level pages**: a short introduction for each of the 46 topics (bot, one per agent, reviewed), with
   sections only where a topic is big enough to need them.
5. **Backfill topics on issues** only where an issue's subject differs from its publication's (a music special of a
   general magazine); otherwise issues inherit nothing and rely on facets.

## 6. Build order (code)

| Phase | What | Size |
| --- | --- | --- |
| 1 | Automatic category pages when a category has members (fixes their 404s; 43 of the 46 home pills have no members and stay 404). **Built 3 December**, with the `{{CategoryMembers}}` rename, `SkipLinked` and the missing-list warning | small |
| 2 | Topic vocabulary file, save warning for unknown topics, pills read from it, parent/subtopic pills | medium |
| 3 | Generated facet and maintenance memberships at save time (+ backfill command), editors-only maintenance | medium–large |
| 4 | Migration script and dry run for the 508 existing categories | medium |
| 5 | `{{CategoryMembers Filter=… / GroupBy=…}}` (`SkipLinked` replaced `Unlisted` and the automatic "Other", and is built) | medium |
| 6 | Covers grid for publication and issue members on category pages | small |

Phase 1 is safe to ship alone and should go first. Phases 3 and 4 change what readers see on 600 articles, so they go
through a dry run and your review, like the issue titles.

## Decisions for you (default if you do not answer)

| Decision | Default |
| --- | --- |
| Three kinds (topics written, facets and maintenance generated) | Yes |
| Top-level topics = the 46 home pills | **Decided:** yes, all 46 kept (owner, 3 December) |
| Automatic pages for every category with members | **Decided:** yes, built 3 December; unindexed until written |
| Facet categories removed from article text once generated | Yes, after a dry run you review |
| Maintenance categories hidden from readers | Yes |
| Members never hidden on a sectioned page | **Decided:** `{{CategoryMembers SkipLinked}}` plus a missing-list save warning, not an automatic "Other" |
| Bot stops adding facet categories | From the next prompt change |
