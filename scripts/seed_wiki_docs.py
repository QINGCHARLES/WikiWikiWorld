import sqlite3
import uuid
from datetime import datetime, timezone
import os
from pathlib import Path

DB_PATH = os.environ.get("DB_PATH", os.path.join(os.path.dirname(__file__), "..", "data", "app.db"))
USER_ID = "7240be61-df81-46f9-8152-6a48b96abc40"  # QINGCHARLES
SITE_ID = 1
CULTURE = "en"
TYPE_INFO = 4  # ArticleType.Info

ARTICLES = [
    {
        "slug": "wiki:issue-credits",
        "title": "Wiki: Issue Credits Directive",
        "display_title": "Wiki: Issue Credits Directive",
        "text": (Path(__file__).resolve().parents[1] / "doc" / "issue-credits.md").read_text(encoding="utf-8"),
    },
    {
        "slug": "wiki:article-contents",
        "title": "Wiki: Article Contents",
        "display_title": "Wiki: Article Contents",
        "text": """{{ArticleContents}}

Use `{{ArticleContents}}` to help readers jump around a long article. The topics above come from the headings on this page. See [Playboy](/playboy) for a longer example.

## Reading an article

Choose a topic to jump to its section. If it has subsections, choose the topic to reveal a row of links. The first takes you to the start of the section. The others go straight to the named subsections.

### Seeing every topic

If the second row fades out, select **All sections**. The full list stays open for the rest of this page view. Without JavaScript, all the links appear together.

## Adding topics

Put this line after the article metadata and any hatnote, before the opening paragraph. Leave a blank line on each side.

```markdown
{{ArticleContents}}
```

### Choosing headings

Use short `##` headings for topics and `###` headings for their subsections. For example, under `## Editions`, add `### Active editions` and `### Defunct editions`. The links update whenever the headings change. Populated footnotes and citations appear automatically.

## Instructions for bots

Insert the exact marker once at the top level. Preserve existing metadata, headings and prose when adding navigation to an existing article. Skip short articles and stubs. Leave out manual links, extra headings and parameters. Only the first marker renders. An article with no destinations shows no navigation.

After saving, check that the links match the rendered heading IDs. If the page wraps, activate **All sections** before checking later topics. Check a subsection and its parent separately.

## Printed contents

To transcribe the contents of a magazine issue, use [Issue Contents](/wiki:issue-contents). Both directives can appear in the same article and serve different purposes.

*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:issue-contents",
        "title": "Wiki: Issue Contents Directive",
        "display_title": "Wiki: Issue Contents Directive",
        "text": """The `{{IssueContents}}` directive displays a publication issue's table of contents, transcribed by hand from the printed issue. Entries are grouped into sections such as features and regular departments, and the block appears under the heading **In This Issue**.

For jump links to the sections of the wiki article itself, use [Article Contents](/wiki:article-contents).

The directive only shows what you type. It does not build contents from the article's headings, look anything up, or link entries to other articles. Every section stays visible, and no JavaScript is needed.

## Example

```markdown
{{IssueContents
Group=Features |#| Featured=true
|~| Title=Wild at Heart |#| Description=The Trinity in the fall collections |#| Credit=Photographs by Steven Meisel |#| Pages=212
|~| Title=American Anthem |#| Description=Seventh Avenue's new guard |#| Credit=Photographs by Peter Lindbergh |#| Pages=230–241
|~| Group=Fashion & Beauty
|~| Title=Grunge & Glory |#| Credit=Styling by Carlyne Cerf de Dudzeele
|~| Title=Bare Essentials |#| Description=The new face, with François Nars
|~| Group=Regular Features
|~| Title=Letter from the Editor |#| Credit=Anna Wintour |#| Pages=24
|~| Title=Last Look |#| Description=The back page
}}
```

This example is illustrative. Check every title, credit, and page number against the actual issue before publishing.

## Delimiters

* **`|~|`:** Separates items. An item is either a section header or an entry.
* **`|#|`:** Separates properties within an item.

Place the directive on its own line. Single-line and multiline blocks both work; line breaks are treated as spaces.

## Sections

Start a section with its own `Group=` item. Every entry that follows belongs to that section until the next `Group=` item.

| Property | Required | Description |
| :--- | :--- | :--- |
| **`Group`** | Yes | Section title as printed, such as `Features` or `Departments`. |
| **`Featured`** | No | `true` or `false` (default `false`). A featured section spans the full width; other sections flow into columns where space allows. |
| **`Translation`** | No | The section name in the article's language, for a contents page printed in another language. Shown under the printed name. |

Any section can be featured, and several can be. Section names may repeat. Sections appear in the order you write them, so put a featured section first if it should be shown first. Every section needs at least one entry.

## Entries

| Property | Required | Description |
| :--- | :--- | :--- |
| **`Title`** | Yes | Title as printed. |
| **`Kind`** | No | A genre or department tag printed with the entry, such as `fiction` or `interview`. Shown as a small label above the title. |
| **`Description`** | No | Descriptive text or subtitle. |
| **`Credit`** | No | Attribution with its wording, such as `Photographs by Jane Doe`. |
| **`Pages`** | No | Printed page number or range, such as `42`, `120–143`, `iv`, or `12, 46–48`. Shown with a `p.` prefix. Use the page numbers printed in the magazine, not the PDF viewer's page index. |
| **`Translation`** | No | The whole entry (kind, title, description and credit) translated into the article's language, for a contents page printed in another language. Shown on its own line after the printed text. |

For an issue without sections, write entries only:

```markdown
{{IssueContents Title=Editor's Letter |#| Pages=3 |~| Title=Feature Story}}
```

Entries before the first `Group=` item form an unnamed, full-width list.

## Contents in Another Language

Keep every title, description and credit exactly as printed, and add `Translation=` to each section and entry a reader of this wiki could not read. Romanize names rather than translating them. Entries already in the article's language need nothing.

```markdown
{{IssueContents
Group=ВО ФОКУСОТ |#| Translation=In focus
|~| Title=ИНТЕРВЈУ |#| Description=ГОРАН ПАНДЕВ |#| Translation=Interview: Goran Pandev |#| Pages=42
|~| Title=ВИНО |#| Description=колумна |#| Credit=Мишко Аниќ |#| Translation=Wine: column, Miško Anić |#| Pages=38
|~| Title=PLAYBOY PROMO |#| Pages=21
}}
```

## Rules and Troubleshooting

* All values are plain text. Markdown, links, and images are not interpreted, and HTML is escaped. Commas, ampersands, and equals signs are kept as written.
* Leave out an optional property you don't know rather than writing it with an empty value.
* The directive name `IssueContents` is case-sensitive. Property names and `true`/`false` are not.
* Section items accept only `Group`, `Featured`, and `Translation`; entries accept only `Title`, `Kind`, `Description`, `Credit`, `Pages`, and `Translation`.
* An unknown property, a property repeated within one item, a missing title, an empty value, an invalid `true`/`false` value, or an empty section makes the whole block invalid. Invalid blocks are shown as an error box containing the source, so no entries are silently lost.
* The delimiters `|#|`, `|~|`, `{{`, and `}}` cannot appear inside values. Nested directives are not supported.
* Close every block with `}}`. An unclosed block takes in the rest of the article until a `}}` appears.
* Cite the contents page in a paragraph of citations alone, directly after the closing `}}`. The article page shows those citations at the foot of the contents as a **Sources** strip.

## Transcribing with an AI Assistant

To transcribe a contents page with an AI assistant, give it a scan of the page together with this prompt:

> Transcribe the magazine's table of contents into one `{{IssueContents ...}}` block using the authoring contract on this page. Preserve the printed titles, section names, genre or department tags, ordering, descriptions, credits, and page labels. Use `Group=` items for sections and separate entries with `|~|`. Separate properties with `|#|`. Every entry needs `Title`; `Kind`, `Description`, `Credit`, `Pages`, and `Translation` are optional. Put a genre or department tag printed with one entry, such as `fiction`, in `Kind`. If the contents page is not in English, add `Translation=` to each section and entry that needs it: an English rendering of the whole printed entry, with names romanized, leaving the printed values unchanged. Mark the main feature section `Featured=true` when clearly identifiable; otherwise omit that flag. Do not invent sections, attribution, page numbers, summaries, or links. Omit unknown optional fields. If a title or section is unreadable, report the uncertainty outside the block for human review rather than guessing. Use plain text without HTML or Markdown links, and close the block with `}}`.

Always check the result against the printed page before saving.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:formatting",
        "title": "Wiki: Formatting Guide",
        "display_title": "Wiki: Formatting & Extensions Guide",
        "text": """{{ArticleContents}}

This guide documents the formatting features and wikitext extensions available on Magazedia. Articles are authored in CommonMark Markdown, enriched with GitHub-style alerts, pipe tables, auto-linked headings, and custom `{{...}}` wikitext directives designed for magazine archiving and documentation.

## Wiki Tools

* [Header Image Helper](/wiki:header-helper) — Prepares a hero image for an article header.
* [Create a File article](/create:) — Choose **File** as the article type to upload media. Sign-in required.
* [Submit a Publication](/wiki:upload) — Send editors a download link for a publication scan. Sign-in required.
* [Trusted Domains](/wiki:trusted-domains) — View trusted link domains or propose a new one. Sign-in required.
* [API Reference](/wiki:api-docs/) — Explore the endpoints for working with the wiki programmatically.

## Mention someone on Talk

Type `@` followed by a contributor's username in the message of a new topic or reply. Choose a suggestion or type the full name. **Preview** lets you check that the name links to the right profile before you post. Quoted text, code, links and email addresses don't send alerts.

When you post, up to ten other contributors can receive a mention notification. Repeating a name sends only one alert. If someone qualifies for both a reply and a mention, they get the reply alert. You can review mentions under **Notifications → Mentions**, mute a thread or turn off mention alerts in notification settings.

## Directive Syntax Conventions

Magazedia wikitext directives follow consistent syntax patterns:

| Syntax Pattern | Meaning | Example |
| :--- | :--- | :--- |
| `{{Name}}` | Parameterless marker | `{{Stub}}`, `{{Footnotes}}`, `{{Citations}}`, `{{Categories}}` |
| `{{Name VALUE}}` | Single positional parameter separated by space | `{{Subtitle ...}}`, `{{Eyebrow ...}}`, `{{ShortDescription ...}}`, `{{HeaderImage ...}}`, `{{Redirect ...}}` |
| `|#|` | Separates properties within a single item | `{{Citation author=... |#| title=...}}` |
| `|~|` | Separates repeating items in a container block | `{{Timeline Title=... |~| Title=...}}` |
| `Key=Value` | Named property assignment (case-insensitive keys) | `Layout=breakout`, `StartSeconds=30` |
| `file:slug` | References a media/file article | `{{HeaderImage file:wired-issue-1-cover}}` |

> [!NOTE]
> Directive names are case-sensitive. Unless explicitly documented, directive values are plain text; unescaped delimiter strings `|#|`, `|~|`, and `}}` terminate values and cannot be escaped.

---

## Extension Catalog

Explore the dedicated documentation for each extension:

### Header & Metadata Directives
Directives placed near the top of an article to define page metadata and headings:

* [**Display Titles & Logo Tokens** `[[Fallback|#|file-slug]]`](/wiki:display-title) — Multi-line page headings and monochrome, multi-color (`|#|color`), or light/dark (`|~|` / `,`) publication logos.
* [**Eyebrow Label** `{{Eyebrow}}`](/wiki:eyebrow) — Displays a classification badge above the title (`MAGAZINE`, `MAGAZINEISSUE`, `FRANCHISE`, `ZINE`, `ZINEISSUE`, `JOURNAL`, `JOURNALISSUE`, `NEWSLETTER`, `NEWSLETTERISSUE`, `PERSON`, `PUBLISHER`, `ORGANIZATION`).
* [**Subtitle** `{{Subtitle}}`](/wiki:subtitle) — Adds an explanatory subtitle beneath the main title heading.
* [**Title Suffix** `{{TitleSuffix}}`](/wiki:title-suffix) — Add a phrase to the browser title that gives readers a reason to open the article.
* [**Short Description** `{{ShortDescription}}`](/wiki:short-description) — Summary snippet used for search engines and social cards.
* [**Header Hero Image** `{{HeaderImage}}`](/wiki:header-image) — Sets the full-width hero header image referencing a file article.
* [**Source Attribution** `{{Source}}`](/wiki:source) — Records the origin, scanner, or archive URL for media file articles.

### Media & Embeds
Directives that embed interactive or rich media into article content:

* [**Embedded Images** `{{Image}}`](/wiki:images) — Embeds single or side-by-side file articles with placement, width, size, and frame options, plus alt text, captions, and credits.
* [**Uploaded Video** `{{Video}}`](/wiki:video) — MP4 upload requirements and inline playback from a File article.
* [**YouTube Video Player** `{{YouTube}}`](/wiki:youtube) — Privacy-preserving click-to-load responsive video player.
* [**YouTube Link** `{{YouTubeLink}}`](/wiki:youtube#linking-to-youtube-in-text) — Names a YouTube video, channel or handle in running text.
* [**Instagram Post** `{{Instagram}}`](/wiki:instagram) — Click-to-load embed of a public Instagram post or reel.
* [**Instagram Link** `{{InstagramLink}}`](/wiki:instagram#linking-to-instagram-in-text) — Names an Instagram post or account in running text.
* [**Downloads Box** `{{DownloadsBox}}`](/wiki:downloads) — Digital issue download card with file size and SHA-256 hash lookup.

### Publication Displays
Components specifically tailored for magazine archives:

* [**Infobox** `{{Infobox Publication}}` / `{{Infobox PublicationIssue}}`](/wiki:infobox) — Sidebar facts box for a publication or one of its issues.
* [**Cover Carousel** `{{CoverCarousel}}`](/wiki:cover-carousel) — Standalone multi-cover slide carousel.
* [**Cover Grid** `{{CoverGrid}}`](/wiki:cover-grid) — Gallery on the publication article. Add each new issue or start a grid when publishing.
* [**Issue Navigation** `{{IssueNavigation}}`](/wiki:issue-navigation) — Links from an issue to its previous and next issues, with their full titles and covers.
* [**Issue Pages** `{{IssuePages}}`](/wiki:issue-pages) — Preview an issue from one thumbnail sheet, including interactive three-panel fold-outs.

### Content & Layout Directives
Stylistic elements for editorial presentation:

* [**Article Contents** `{{ArticleContents}}`](/wiki:article-contents) — Topic links for long articles, with instructions for editors and bots.
* [**Timelines** `{{Timeline}}`](/wiki:timeline) — Chronological vertical milestone timeline with hollow nodes and connectors.
* [**Issue Credits** `{{IssueCredits}}`](/wiki:issue-credits) — Featured and collapsible contributor groups with roles and linked names.
* [**Issue Contents** `{{IssueContents}}`](/wiki:issue-contents) — Hand-transcribed issue table of contents with featured and regular sections, credits, and page numbers.
* [**Pull Quotes** `{{PullQuote}}`](/wiki:pull-quote) — Stylized quote callout with optional attribution.

### Taxonomy, References & Maintenance
Directives for wiki organization and references:

* [**Hatnote** `{{Hatnote}}`](/wiki:hatnote) — One italic line above the lead pointing to another article with the same name.
* [**Stub Notice** `{{Stub}}`](/wiki:stub) — Incomplete article alert with a quick link to the editor.
* [**Redirects** `{{Redirect}}`](/wiki:redirects) — Forwards an alternate title or earlier publication name (`Redirect` article type) to a canonical article.
* [**Footnotes** `{{Footnote}}` / `{{Footnotes}}`](/wiki:footnotes) — Inline numeric superscript notes and collected notes list.
* [**Citations & Bibliography** `{{Citation}}` / `{{Citations}}`](/wiki:citations) — Bibliographic references (`†N`) and aggregated bibliography.
* [**Categories** `{{Category}}` / `{{Categories}}` / `{{CategoryMembers}}`](/wiki:categories) — Article topic tags, the category navigation button bar, and category pages.

---

## Article contents

Put `{{ArticleContents}}` on its own line after the metadata and any hatnote, before the opening paragraph. This guide uses it above. Topics come from `##` headings. A topic with `###` subsections reveals links to the parent and its subsections. Select **All sections** to reveal any faded rows for the rest of the page view.

See [Article Contents for editors and bots](/wiki:article-contents) or [Issue Contents](/wiki:issue-contents) for a printed magazine listing.

## Standard Markdown Features

Articles also support full CommonMark syntax with Markdig advanced features:

* **Alert Blocks:** `> [!NOTE]`, `> [!TIP]`, `> [!IMPORTANT]`, `> [!WARNING]`, and `> [!CAUTION]`.
* **Pipe Tables:** Standard Markdown tables with aligned headers and cells.
* **Abbreviations:** Defined with `*[ABBR]: Expanded Name` anywhere in the article.
* **Auto-generated Heading Links:** Heading text automatically generates anchor IDs for linking."""
    },
    {
        "slug": "wiki:eyebrow",
        "title": "Wiki: Eyebrow Directive",
        "display_title": "Wiki: Eyebrow Directive",
        "text": """The `{{Eyebrow}}` directive adds an article classification label above the primary title.

## Syntax

Place the directive on its own line near the top of the article:

```markdown
{{Eyebrow TYPE}}
```

## Supported Types

The `TYPE` parameter must match one of the following recognized values. Case, spaces, hyphens and underscores are ignored, so `MAGAZINE ISSUE` reads as `MAGAZINEISSUE`, but write the value as shown:

| Type Value | Rendered Label | Description |
| :--- | :--- | :--- |
| `MAGAZINE` | **Magazine** | Used for publication brand or series articles. |
| `MAGAZINEISSUE` | **Magazine Issue** | Used for specific individual issues (e.g. Month/Year). |
| `FRANCHISE` | **Franchise** | Used for franchises spanning related publications or media. |
| `ZINE` | **Zine** | Used for independently produced zine publications. |
| `ZINEISSUE` | **Zine Issue** | Used for individual zine issues. |
| `JOURNAL` | **Journal** | Used for scholarly, professional, or literary journals. |
| `JOURNALISSUE` | **Journal Issue** | Used for individual journal issues. |
| `NEWSLETTER` | **Newsletter** | Used for newsletter publications distributed to subscribers or members. |
| `NEWSLETTERISSUE` | **Newsletter Issue** | Used for individual newsletter issues. |
| `PERSON` | **Person** | Used for people associated with publications or their creation. |
| `PUBLISHER` | **Publisher** | Used for companies or organizations that publish publications. |
| `ORGANIZATION` | **Organization** | Used for associations, institutions, and other organizations. |

`MAGAZINEFRANCHISE` is no longer supported. Use `FRANCHISE` instead.

## Behavior and Rules

* **Block Placement:** Must appear on its own line as a standalone block.
* **First Occurrence Wins:** Only the first valid eyebrow directive in the document is used. Duplicate tags are silently ignored.
* **Unknown Types:** Any unrecognized type string is consumed with no HTML output, so the page shows no label. Saving such an article returns a warning that lists the valid values.
* **Issue Articles:** Saving an article that has an `{{Infobox PublicationIssue}}` but no issue Eyebrow returns a warning to add one, such as `{{Eyebrow MAGAZINEISSUE}}`.
* **Metadata Output:** Stores the display label in the document's `Eyebrow` metadata key, which the article template renders directly above the `<h1>` heading.

## Example

```markdown
{{Eyebrow MAGAZINEISSUE}}
{{Subtitle Volume 1, Issue 1}}

# BYTE Magazine September 1975
```

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:subtitle",
        "title": "Wiki: Subtitle Directive",
        "display_title": "Wiki: Subtitle Directive",
        "text": """The `{{Subtitle}}` directive specifies an explanatory subtitle displayed directly beneath the main article heading.

## Syntax

```markdown
{{Subtitle Your subtitle text goes here}}
```

## Rules and Guidelines

* **Single-value Form:** A single space separates `Subtitle` from the text.
* **Whitespace:** Leading and trailing whitespace is automatically trimmed.
* **Plain Text:** Subtitles are rendered as plain text within an HTML `<p class="subtitle">` element inside the article header `<hgroup>`.
* **First Block Wins:** The first `Subtitle` directive is used. Subsequent occurrences are ignored. If the first directive has an empty value, no subtitle is displayed.
* **Single Line:** The directive must be contained on a single line.

## Example

```markdown
{{Eyebrow MAGAZINE}}
{{Subtitle The small systems journal that defined the microcomputer revolution}}

# BYTE
```

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:title-suffix",
        "title": "Wiki: Title Suffix Directive",
        "display_title": "Wiki: Title Suffix Directive",
        "text": """Use `{{TitleSuffix}}` to give someone scanning search results a specific reason to open your article. The wiki adds your phrase to the HTML title, which also appears in the browser tab. The article heading uses its [display title](/wiki:display-title). Search engines may choose their own wording.

## Example

For an article titled *Omni* that covers the magazine’s science fiction and publishing history, add this line among the article’s top metadata, before the lead:

```markdown
{{TitleSuffix Science Fiction and Publishing History}}
```

The browser title reads **Omni • Science Fiction and Publishing History • Magazedia**. With an empty or omitted suffix, it reads **Omni • Magazedia**. The wiki supplies the article title, separators and site name. Enter only your phrase as plain text on one line. The first top-level directive in the displayed revision supplies the suffix.

## Choosing a phrase

Read the title alongside the [short description](/wiki:short-description). Choose one detail the article delivers, such as a distinctive cover story or an index a collector can browse. “Index of the First 40 Issues” earns its place when readers can actually browse those 40 issues. If the phrase fits a dozen other magazines, look for a more specific detail. An issue title that already answers the likely search can stand alone.

For English, aim for roughly **50–60 characters for the complete title**, including spaces, separators and the site name. This is a flexible editing target. Put the most useful words early and keep the identifying edition, date and issue number even when the title runs longer.

---

*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:short-description",
        "title": "Wiki: Short Description Directive",
        "display_title": "Wiki: Short Description Directive",
        "text": """The `{{ShortDescription}}` directive defines a concise one-line summary for the article.

## Syntax

```markdown
{{ShortDescription A concise summary of this article under 160 characters.}}
```

## Purpose and Usage

* **SEO & Social Sharing:** Stored in the `ShortDescription` document metadata and rendered into page `<meta name="description">` and Open Graph tags.
* **Search Results:** Displayed in article cards, search listings, and link previews across the site.
* **No Direct Body Output:** As a metadata directive, it does not print directly into the visible article body text.

## Rules

* **Length:** Keep descriptions concise—ideally between 80 and 160 characters.
* **First Block Wins:** Only the first occurrence in the document is used.
* **Single Line:** Must be written on a single line.

## Example

```markdown
{{ShortDescription September 1975 inaugural issue of BYTE, covering microcomputer kits and early software.}}
```

Pair the description with an optional [title suffix](/wiki:title-suffix) when the title would benefit from a specific detail.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:header-image",
        "title": "Wiki: Header Image Directive",
        "display_title": "Wiki: Header Image Directive",
        "text": """The `{{HeaderImage}}` directive specifies the full-width hero image displayed at the top of an article above the title.

## Syntax

Reference an uploaded file article by its slug:

```markdown
{{HeaderImage slug-of-file-article}}
```

or explicitly using the `file:` namespace prefix:

```markdown
{{HeaderImage file:slug-of-file-article}}
```

## Focus

The hero frame is wider than most photos on large screens, so part of the image is cropped. By default the top stays in view and the bottom is cut. Add `Focus` to keep a different part in view:

```markdown
{{HeaderImage file:slug-of-file-article |#| Focus=center}}
```

* `top` (default): keeps the top edge; crops from the bottom.
* `center` (or `centre`): keeps the middle; crops top and bottom equally.
* `bottom`: keeps the bottom edge; crops from the top.

Other values are ignored and the default applies.

## Rules and Resolution

* **Target Article:** The slug must correspond to an existing `File` article (`ArticleType.File`) that has an active canonical file revision.
* **Prefix Handling:** The `file:` prefix is optional and is stripped during database lookup.
* **Site and Culture Matching:** The file article must exist in the same site and culture as the current article.
* **First Resolved Image Wins:** The first valid, resolved header image becomes the page hero. If the referenced file cannot be found, no hero image is rendered.
* **Uploads** — [Create an article](/create:) and choose **File** as the article type to upload a new header image.

## Choosing a header image

### Source

1. **Use imagery from the issue itself.** Where possible, the header image should come from the publication issue the article describes. A photograph or illustration commissioned for that issue is also suitable, including outtakes and promotional material from the same shoot.
2. **For articles about a whole publication,** choose an image from a representative or notable issue, not one from an unrelated source.
3. **Avoid repeating the front cover.** The cover already appears in the article's cover carousel, and repeating it as the header adds nothing new. A clean copy of the cover image, without the masthead or coverlines, is acceptable when the cover is especially significant or no suitable alternative exists.
4. **Do not use advertising.** Images must not be taken from advertisements that appear in the publication, even when they are visually striking.
5. **Record where the image came from.** The file article should carry a `{{Source}}` naming the issue and, where known, the photographer or illustrator.

### Text in the image

6. **Avoid editorial text.** Where possible, the image should not include the issue's own text: headlines, coverlines, captions, page numbers or the masthead.
7. **Text within the scene is acceptable.** Lettering that is part of the photographed scene, such as signs, product branding or clothing, may remain.
8. **Light retouching is permitted to remove editorial text.** Conventional or AI-assisted editing tools may be used sparingly for this. Edits must not add, alter or reinterpret the subject matter.
9. **Note any edits.** If an image has been retouched, say so in the file article's revision reason or source note, so readers and editors know it differs from the printed page.

### Fit and framing

10. **Prefer landscape images.** On wide screens the header is roughly twice as wide as it is tall, so portrait images lose most of their height.
11. **Keep the subject out of the lower third.** The bottom half of the header fades out, and the article title sits over it. Faces and key detail belong in the upper or middle part of the frame. Use `Focus=center` or `Focus=bottom` when that isn't possible.
12. **Check the crop at several widths.** Look at the page at phone, laptop and wide desktop sizes before saving. Phones trim the sides; wide screens trim the bottom.
13. **Avoid busy compositions and collages.** A single clear subject reads best behind the title.

### Quality

14. **Upload the highest resolution available.** Use the original file rather than a resized or recompressed copy; the site handles resizing and optimization for readers. Avoid low-resolution scans, visible upscaling, moiré patterns and heavy compression artifacts.
15. **No watermarks, borders or overlays** from other websites, scanners or archives.
16. **Preserve the original look.** Don't apply filters, color grading or stylization beyond what's needed to correct a poor scan.

## Example

```markdown
{{HeaderImage file:header-for-gq-style-usa-summer-2016}}
{{Eyebrow MAGAZINEISSUE}}
{{Subtitle Summer 2016}}

# GQ Style (USA)
```

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:source",
        "title": "Wiki: Source Directive",
        "display_title": "Wiki: Source Directive",
        "text": """The `{{Source}}` directive records provenance, scanner attribution, or source repository details for a file article.

## Syntax Forms

Three syntax variations are supported:

### 1. Plain Text Description
```markdown
{{Source Original print scan by QINGCHARLES}}
```

### 2. URL Only
```markdown
{{Source https://archive.org/details/byte-magazine-1975-09}}
```
When a URL starting with `http://` or `https://` is supplied without text, it is used as both the display text and the outbound hyperlink.

### 3. Text and URL Combined
```markdown
{{Source Internet Archive Scan |#| https://archive.org/details/byte-magazine-1975-09}}
```
Use `|#|` to separate the display label from the outbound link.

## Display and Behavior

* **File Info Panel** — The File details card shows the source alongside the preview of an image or video.
* **Approved Domain Policy:** External URLs linking to approved domains receive standard `rel="noopener"`, while unverified external domains receive `rel="nofollow noopener"`.
* **Metadata Keys:** Stored in `SourceText` and `SourceUrl` document metadata keys.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:images",
        "title": "Wiki: Image Directive",
        "display_title": "Wiki: Image Directive",
        "text": """The `{{Image}}` directive embeds an image from an existing file article into an article. Placed on its own line, it renders a semantic figure with optional framing, caption, and credit. Written inside a paragraph, it renders a plain inline image: `Alt` and `Link` still work, but the layout, size, frame, caption, and credit options have no visible effect.

The file article must be on the same site and in the same language as the article that uses it.

To upload an image, [create an article](/create:) and choose **File** as the article type. For MP4 files, see the [uploaded video guide](/wiki:video).

## Syntax

```markdown
{{Image file:slug-of-file |#| Layout=aside |#| Size=small |#| Frame=paper |#| Alt=Descriptive text |#| Caption=Caption text |#| Credit=Artist / Publication}}
```

or simply by slug:

```markdown
{{Image file:slug-of-file}}
```

## Parameters

| Parameter | Required | Description |
| :--- | :--- | :--- |
| **Slug** (Positional) | Yes | The URL slug of the target file article. Accepts bare slug or `file:` prefix. |
| **`Layout=`** | No | Placement and width: `center` (default), `aside` (floated right in LTR), `start` (floated left in LTR), `full`, `breakout`, or `max`. |
| **`Size=`** | No | Width preset for `center`, `aside`, and `start`: `small`, `medium` (default for `aside`/`start`), or `large`. Ignored on `full`/`breakout`/`max`. |
| **`Frame=`** | No | Surface treatment: `none` (default), `border` (hairline edge), `paper` (light specimen mat), or `dark` (dark mat for white/light logos). |
| **`Alt=`** | No | Alternate text for screen readers and accessibility. Defaults to the file article title. |
| **`Caption=`** | No | Caption text rendered with the image. Supports inline Markdown (italics, bold, links). |
| **`CaptionPosition=`** | No | `bottom` (default) or `top` (places `Caption` above the image while `Credit` stays at the bottom). |
| **`Credit=`** | No | Attribution line rendered beneath the image in muted text. Supports inline Markdown. |
| **`Link=`** | No | `file` (default; links to the file article page) or `none`. |

## Layout Options

* **`Layout=center`** — Centered figure at natural size up to the reading column width (default).
* **`Layout=aside`** — Floats to the inline-end margin so prose wraps beside it; stacks centered on narrow screens.
* **`Layout=start`** — Floats to the inline-start margin so prose wraps beside it; stacks centered on narrow screens.
* **`Layout=full`** — Matches the full width of the reading column.
* **`Layout=breakout`** — Extends wider than the prose column on both sides for visual emphasis.
* **`Layout=max`** — Expands to the maximum hero container width, ideal for double-page spreads.

## Side-by-Side Image Rows

Place two or three related images side by side by separating them with `|~|` inside a single-line or multi-line `{{Image}}` block. The site sizes each image proportionally to its aspect ratio so all images in the row match height without cropping, and stacks them vertically on narrow screens.

You can put row-level options (`Layout`, `Size`, `Frame`, shared `Caption`, `CaptionPosition`, `Credit`, and default `Link`) before the first `|~|`, and per-image `Alt`, `Caption`, `CaptionPosition`, `Credit`, and `Link` on each item:

```markdown
{{Image Layout=breakout |#| Frame=border |#| Caption=Front and back sleeves of the promotional cassette. |#| Credit=Archive scan
|~| file:front-sleeve |#| Alt=Front sleeve |#| Caption=Front sleeve
|~| file:back-sleeve |#| Alt=Back sleeve |#| Caption=Back sleeve
}}
```

When using defaults, omit the leading options line and start directly with the first file slug:

```markdown
{{Image
file:front-sleeve |#| Alt=Front sleeve |#| Caption=Front sleeve.
|~|
file:back-sleeve |#| Alt=Back sleeve |#| Caption=Back sleeve.
}}
```

* Multi-image rows support `Layout=center`, `full`, `breakout`, and `max` (not `aside` or `start`).
* Keep rows to 2 or 3 images so they stay readable.

## Example

```markdown
{{Image file:byte-1975-circuit-board |#| Layout=breakout |#| Frame=border |#| Alt=Close-up of wire-wrapped circuit board |#| Caption=**WIRE-WRAPPED PROTOTYPE** — Prototyping board from the *Byte* construction article. |#| Credit=Byte, September 1975}}
```

> [!TIP]
> If a referenced file article does not exist or has no file attached, the site renders a graceful `missing-image.png` placeholder.

Saving an article shows a warning for an unknown property, an unsupported value, `Size` combined with `full`, `breakout`, or `max`, `CaptionPosition=top` without a `Caption`, `Layout=aside` or `start` on a multi-image row, more than 3 images in one row, stray separators, empty items around `|~|`, or row-only options (`Layout`, `Size`, `Frame`) placed on a later item.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:video",
        "title": "Wiki: Video Directive",
        "display_title": "Wiki: Video Directive",
        "text": """The `{{Video}}` directive embeds an MP4 from a File article.

> [!NOTE]
> When video uploads are available on your site, the File editor lists MP4 among the accepted formats and shows the video size limit.

## Upload a video

1. Sign in, [create an article](/create:), and choose **File** as the article type.
2. Choose an MP4 with one H.264 video track and AAC audio if the clip has sound. Each side can be up to 4,096 pixels. The File editor shows the site's size limit.
3. Save the File article and copy its `file:slug` from the page address. The server generates a thumbnail from the first decoded frame.

## Embed the video

Place the directive on its own line in an article on the same site and in the same language as the File article.

```markdown
{{Video file:printing-press-demo |#| Caption=The press in *operation* |#| Credit=© The Printing Museum}}
```

The video uses the same caption and credit formatting as an [embedded image](/wiki:images).

* **`Caption=`** adds a description. Use inline Markdown for emphasis or links.
* **`CaptionPosition=top`** puts the caption above the video. The default is `bottom`.
* **`Credit=`** adds a line for attribution or a copyright notice below the video. It also supports inline Markdown.

Select the thumbnail to play the original file inline. With JavaScript disabled, the thumbnail opens the original file directly. The **File info** link in the player header opens the File article, where you can play the video, see its format, size and any recorded source, and browse earlier uploads in **File History**. The header slides away during inline playback and comes back when playback pauses or ends, or when the link receives keyboard focus.

To replace the video, edit its File article and upload the new MP4. The embed picks up the new revision and thumbnail automatically. For a video hosted on YouTube, use the [YouTube directive](/wiki:youtube).

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:youtube",
        "title": "Wiki: YouTube Directive",
        "display_title": "Wiki: YouTube Directive",
        "text": """The `{{YouTube}}` directive embeds a responsive, privacy-preserving player for a YouTube video. For a local MP4, see the [uploaded video guide](/wiki:video).

## Syntax

```markdown
{{YouTube VIDEO_REF |#| Title=Descriptive title |#| StartSeconds=45 |#| Caption=Optional caption}}
```

## Parameters

| Parameter | Required | Description |
| :--- | :--- | :--- |
| **Video Reference** | Yes | 11-character YouTube video ID or accepted YouTube URL. |
| **`Title=`** | Yes | Plain text title used for the video banner and accessibility label. |
| **`StartSeconds=`** | No | Playback start offset in seconds (e.g. `90`). |
| **`Caption=`** | No | Optional caption rendered in a `<figcaption>` beneath the player. |

## Accepted URL Formats

* **Bare ID:** `M7lc1UVf-VE`
* **Short URL:** `https://youtu.be/M7lc1UVf-VE`
* **Standard Watch URL:** `https://www.youtube.com/watch?v=M7lc1UVf-VE`
* **Shorts URL:** `https://www.youtube.com/shorts/M7lc1UVf-VE`
* **Embed URL:** `https://www.youtube-nocookie.com/embed/M7lc1UVf-VE`

## Privacy & Performance Design

* **Zero Upfront Tracking:** No external iframes, YouTube scripts, or tracking cookies are loaded when the page opens.
* **Click-to-Load:** The video poster and play button render entirely from local markup and CSS. The embedded iframe is generated only when the reader clicks play.
* **No-Cookie Domain:** When loaded, the player uses `www.youtube-nocookie.com`.
* **Accessible Fallback:** Without JavaScript, the component acts as a direct link to the canonical YouTube video.

## Example

```markdown
{{YouTube https://youtu.be/M7lc1UVf-VE |#| Title=Byte Magazine Retrospective |#| StartSeconds=30 |#| Caption=A documentary retrospective on early computing periodicals.}}
```

## Linking to YouTube in text

To name a video, channel or handle in a sentence, use `{{YouTubeLink}}` instead of pasting a YouTube address or a raw channel ID. It renders an ordinary link with a small YouTube play mark.

```markdown
The publisher posted the {{YouTubeLink Video=M7lc1UVf-VE |#| Label=launch trailer}} on its
{{YouTubeLink Channel=UCxNu4IGHko2yxmagLfqHtxw |#| Label=official channel}}, later {{YouTubeLink Handle=@example |#| Label=@example}}.
```

| Parameter | Required | Description |
| :--- | :--- | :--- |
| **`Video=`** | One of these three | 11-character video ID or any accepted YouTube video URL (a timestamp is kept). |
| **`Channel=`** | One of these three | Channel ID: `UC` followed by 22 characters. |
| **`Handle=`** | One of these three | Handle, with or without `@`. |
| **`Label=`** | Yes | The text readers see, usually the video's title or the channel's name. |

It works in paragraphs, tables, infobox values (such as `Website=`) and timeline descriptions. If a value is invalid the directive shows as text, and saving reports why. Cite a YouTube source with `{{Citation ... |#| url=...}}`.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:instagram",
        "title": "Wiki: Instagram Directive",
        "display_title": "Wiki: Instagram Directive",
        "text": """The `{{Instagram}}` directive embeds a public Instagram post, reel or video. Nothing loads from Instagram until the reader asks for it. To name a post or account in a sentence instead, use [`{{InstagramLink}}`](#linking-to-instagram-in-text).

## Syntax

```markdown
{{Instagram POST_URL |#| Title=Descriptive title |#| Caption=Optional caption}}
```

## Parameters

| Parameter | Required | Description |
| :--- | :--- | :--- |
| **Post Reference** | Yes | The post's instagram.com address, or its bare shortcode. |
| **`Title=`** | Yes | Plain text shown on the placeholder and used as the frame's accessible title. |
| **`Caption=`** | No | Optional caption rendered in a `<figcaption>` beneath the post. |

## Accepted URL Formats

* **Post:** `https://www.instagram.com/p/DgqQpN8GCOh/`
* **Reel:** `https://www.instagram.com/reel/DhGk5h5NZun/` (also `/reels/`)
* **Older IGTV video:** `https://www.instagram.com/tv/CODE/` (shown as a `/p/` post)
* **From a profile grid:** `https://www.instagram.com/instagram/reel/DhGk5h5NZun/`
* **Shared links:** sharing parameters such as `?igsh=…` and `utm_…` are accepted and dropped.

## Which posts can be embedded

Instagram embeds only **public posts from public accounts that allow embedding**. Private, deleted, age-restricted and region-restricted posts show Instagram's "may be broken, or the post may have been removed" notice instead, and that is what readers would see. Before embedding, open the post in a logged-out private window. If it does not open there, name it with `{{InstagramLink}}` instead.

## Privacy & Performance Design

* **Zero Upfront Tracking:** No Instagram frames, scripts, images or cookies load when the page opens. Instagram's `embed.js` is never used.
* **Click-to-Load:** The placeholder renders from local markup and CSS. Instagram's embed frame is created only when the reader clicks it, and then sizes itself to the post.
* **Accessible Fallback:** Without JavaScript, the placeholder opens the post on Instagram in a new tab.

## Example

```markdown
{{Instagram https://www.instagram.com/reel/DhGk5h5NZun/ |#| Title=Skiing with a husky |#| Caption=A reel from Instagram's own account.}}
```

## Linking to Instagram in text

To name a post, reel or account in a sentence, use `{{InstagramLink}}` instead of pasting an Instagram address. It renders an ordinary link with a small Instagram mark, and it works for every post, including ones Instagram will not embed.

```markdown
Playboy posted a {{InstagramLink Post=https://www.instagram.com/reel/DZp4Z49Ap6R/ |#| Label=reel of her Bunny-suit fitting}} from
{{InstagramLink Account=@playboy |#| Label=its official account}}.
```

| Parameter | Required | Description |
| :--- | :--- | :--- |
| **`Post=`** | One of these two | Any post address or shortcode `{{Instagram}}` accepts. |
| **`Account=`** | One of these two | Username, with or without `@`. |
| **`Label=`** | Yes | The text readers see. |

It works in paragraphs, tables, infobox values and timeline descriptions. If a value is invalid the directive shows as text, and saving reports why. Cite an Instagram source with `{{Citation ... |#| url=...}}`.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:downloads",
        "title": "Wiki: Downloads Box Directive",
        "display_title": "Wiki: Downloads Box Directive",
        "text": """The `{{DownloadsBox}}` directive renders an official digital issue download card (e.g. for complete PDF or CBZ magazine scans).

## Syntax

```markdown
{{DownloadsBox SHA256_HASH}}
```

## Parameters

* **SHA-256 Hash (Positional):** The 64-character hexadecimal SHA-256 hash of the download file registered in the Magazedia downloads database.

## Rendered Output

When a valid hash is supplied and verified in the database, the extension renders a download box containing:
* File icon and verified filename
* Human-readable file size (e.g. `42.5 MB`)
* Download button linking to the verified file URL with `rel="noopener noreferrer"`

> [!NOTE]
> If the hash is unverified or not found in the database, the box renders an informational message: *“Download file not available.”*

## Uploading Publication Downloads

To contribute a magazine download scan or link, visit the [Upload Tool](/wiki:upload).

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:infobox",
        "title": "Wiki: Infobox Directive",
        "display_title": "Wiki: Infobox Directive",
        "text": """The `{{Infobox}}` directive renders a facts box at the side of the page. The word after `Infobox` says what kind of facts it holds, and that sets which fields it has, their order and their labels. Use a separate `{{CoverCarousel}}` block for cover images.

Magazedia has two infobox types:

* `{{Infobox Publication}}` for an article about a whole publication: magazine, zine, journal, newsletter or mook. The eyebrow says which kind it is.
* `{{Infobox PublicationIssue}}` for an article about one issue.

## Where to put it

Write the infobox after the first paragraph, never before it. On a wide screen the box sits at the side of the text that follows it. On a phone it appears exactly where you wrote it, so an infobox written first would open the article with a box instead of text.

If an infobox runs to more than about a dozen rows, split it into two boxes of the same type: the first after the first paragraph, the second after a later paragraph. Keep the fields in the order of the tables below, the earlier ones in the first box, and don't write a field in both. On a phone the article then reads text, box, text, box.

## Publication

```markdown
{{Infobox Publication
Publisher=Petersen Publishing (1963–1996) |#|
Publisher=Source Interlink (1996–2014) |#|
Editor=[Jane Smith](/jane-smith) |#|
Frequency=Monthly |#|
FirstIssue=No. 1 (March 1980) |#|
Country=United States |#|
Language=English |#|
ISSN=0198-1056 (print)
}}
```

| Key | Label | Repeats | What goes in it |
| :--- | :--- | :--- | :--- |
| `Publisher` | Publisher | Yes | Publisher or parent company. Repeat for successive publishers, with years. |
| `Founder` | Founder | Yes | Person or company that founded the publication. |
| `Editor` | Editor | Yes | Current editor, or the final editor of a closed title. Earlier editors go in the article text. |
| `Frequency` | Frequency | | Current or final schedule in plain words: *Monthly*, *Every two months*, *Quarterly*. |
| `PublicationFormats` | Publication Formats | | Formats currently or last published: *Print, Digital*. |
| `FirstIssue` | First Issue | | The first issue's designation as printed. |
| `FinalIssue` | Final Issue | | The final issue's designation. Leave out unless closure is established. |
| `Country` | Country | | Country of publication. |
| `IssueNumbering` | *(hidden)* | | Never shown on the page; set by an editor. When a publication brands its issue numbers in one printed form readers search for, the word and an example number whose digit count is the padding: *Issue 01*, or *Issue #01* when the covers print a # before the number. Its issue titles then use that form (*Outlander - Issue 02*) instead of *№ 2*. |
| `BasedIn` | Based In | | City where the editorial office is or was. |
| `Language` | Language | Yes | Language of the editorial content. |
| `Circulation` | Circulation | | A cited figure with its year and what it measures. |
| `ISSN` | ISSN | Yes | With the medium when there are several: *0198-1056 (print)*. |
| `Website` | Website | | Official website as a link to the full URL, showing only the host name without `www.`: `[bfi.org.uk](https://www.bfi.org.uk/sight-and-sound)`. Keep any other subdomain: `[dnd.wizards.com](https://dnd.wizards.com/)`. |

## PublicationIssue

```markdown
{{Infobox PublicationIssue
Publication=[*Cinefex*](/cinefex) |#|
Issue=No. 1 |#|
CoverDate=March 1980 |#|
CoverPrice=US$4.95 |#|
CoverPrice=£3.50 |#|
UPC=0 74470 01234 5
}}
```

| Key | Label | Repeats | What goes in it |
| :--- | :--- | :--- | :--- |
| `Publication` | Publication | | Link to the publication's article. |
| `Issue` | Issue | | Number and volume as the issue's title writes them: *№ 1*, *Vol. 3 Issue 2*, or the publication's own form such as *Issue 01*. |
| `CoverDate` | Cover Date | | Date printed on the cover, kept as printed: *Winter 1984–85*. |
| `PrintPublicationDate` | Print Publication Date | | On-sale date of the print edition, only when a source gives it. |
| `ElectronicPublicationDate` | Electronic Publication Date | | Release date of the digital edition, only when a source gives it. |
| `Editor` | Editor | Yes | Editor credited in this issue's masthead. |
| `CoverSubject` | Cover Subject | Yes | Person or subject on the cover. Repeat for alternate covers. |
| `CoverPhotographer` | Cover Photographer | Yes | Cover photographer or artist as credited. |
| `Pages` | Pages | | Printed page count including covers. |
| `CoverPrice` | Cover Price | Yes | Price printed on the cover. Repeat for each currency. |
| `PublicationFormats` | Publication Formats | | Formats this issue appeared in. |
| `ISSN` | ISSN | | ISSN printed on this issue. |
| `PrintEAN-13` | Print EAN-13 | | 13-digit barcode number. |
| `PrintEAN-2` | Print EAN-2 | | 2-digit add-on to the EAN-13 barcode. |
| `UPC` | UPC | | UPC barcode number (North American issues). |

## Other keys and mistakes

Leave out any field you can't support with a source; every field is optional. Fields appear in the order of the tables above, whatever order you write them in. Any other `Key=Value` pair still appears, after the listed fields and with the key as its label, but it is reported as a problem.

When you save, the wiki points out an infobox with no type, a type that doesn't exist, a key the type doesn't define, a field that doesn't repeat but is written twice, a Website that isn't a link showing just the host name, and an infobox that isn't closed. Saving still succeeds. The message appears once on the saved article, and only you see it.

If the wiki warns that one field appears inside another, check for a missing `|#|`. A line break alone leaves both facts in the first field. For example, write `Publication=Vogue (UK) |#| CoverDate=June 1990` to keep the date out of the journal name in citations.

## Formatting and Notes

Values support inline Markdown: `*italic*`, `**bold**`, combined emphasis, links, and inline code. Labels remain plain text. Use ordinary article content for headings, lists, and other block layouts.

```markdown
{{Infobox PublicationIssue
CoverDate=*January* **1993**{{Footnote Released in **December 1992**.}} |#|
Editor=[Jane Smith](/jane-smith)
}}

{{Footnotes}}
```

Custom notes share the article's numbering and backlinks in rendered fact order. Standard `[^label]` notes and reference links also work with definitions elsewhere in the article; standard notes retain their separate Markdig list. Citations join the article bibliography.

Only outer `|#|` tokens split facts, so notes and citations can contain their own properties. Put literal delimiter text inside an inline code span or escape its punctuation with backslashes. Unclosed infoboxes remain visible as escaped source.

## Citing Facts

Cite where each fact came from, such as the print edition cover for a cover price or barcode. Identical citations merge into one bibliography entry with a back-link for every use, so repeat the same citation on each fact it supports:

```markdown
{{Infobox PublicationIssue
CoverDate=Fall/Winter 2014 |#|
CoverPrice=$12.99 (US){{Citation title=GQ Style (USA), Fall/Winter 2014: print edition front cover |#| publisher=Condé Nast |#| year=2014}} |#|
UPC=0 75490 08758 9{{Citation title=GQ Style (USA), Fall/Winter 2014: print edition front cover |#| publisher=Condé Nast |#| year=2014}}
}}
```

Add a `{{Citations}}` block to the article so the bibliography is rendered.

To cite the whole box at once, put a paragraph of citations alone on the line directly after the closing `}}`. The article page shows those citations inside the infobox as a **Sources** footer. A paragraph that also contains other text stays where it is written.

## Interactive Cover Carousel

Place cover images in a separate `{{CoverCarousel CoverImage=file:front-cover |~| CoverImage=file:back-cover}}` block.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:cover-carousel",
        "title": "Wiki: Cover Carousel Directive",
        "display_title": "Wiki: Cover Carousel Directive",
        "text": """The `{{CoverCarousel}}` directive renders an interactive cover image gallery without the full fact sheet of an infobox.

## Syntax

```markdown
{{CoverCarousel
CoverImage=file:wired-issue-1-cover |#| AltText=Front cover |#| Caption=Standard newsstand edition
|~|
CoverImage=file:wired-issue-1-variant |#| AltText=Variant cover |#| Caption=Subscriber variant
}}
```

## Structure & Delimiters

* **`|~|` (Item Delimiter):** Separates each slide in the carousel.
* **`|#|` (Property Delimiter):** Separates properties within a single slide item.

## Slide Properties

| Property | Required | Description |
| :--- | :--- | :--- |
| **`CoverImage=`** | Yes | File article slug (e.g. `file:cover-slug`). |
| **`AltText=`** | No | Screen reader description. Defaults to the file article title. |
| **`Caption=`** | No | Caption text reserved for slide descriptions. |

## Single vs. Multiple Covers

* **Single Cover:** Renders cleanly as `<aside class="cover-carousel single">` with no carousel arrows or dots.
* **Multiple Covers:** Renders a full interactive slide carousel with previous/next buttons and indicator dots.

Each cover links to its file article, so clicking or tapping a cover opens its file page. On a touch screen, a swipe moves between covers without opening the link, and the arrows and dots are separate buttons. A cover whose file is missing is shown as a placeholder without a link.

If a cover has no current image in this site and language, the save warning names its File slug. Check the slug against the File article's address and fix the reference or upload the cover.

The publication's [CoverGrid](/wiki:cover-grid) uses the first `CoverImage=` from the issue's carousel unless the grid entry supplies its own cover. Add the issue to that grid after publishing it.

[IssueNavigation](/wiki:issue-navigation) also uses the primary cover for each neighboring issue.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:cover-grid",
        "title": "Wiki: Cover Grid Directive",
        "display_title": "Wiki: Cover Grid Directive",
        "text": """The `{{CoverGrid}}` directive renders a responsive grid of issue covers and placeholders.

## Syntax

Write one entry per line:

```markdown
{{CoverGrid
wired-issue-1
wired-issue-2 |#| Title=Issue 2
Title=Issue 3 |#| CoverImage=file:cover-of-wired-issue-3
Title=Issue 4
}}
```

## How It Works

An issue slug uses that article's title and primary `CoverCarousel` cover. Add `|#| Title=...` to give the tile its own caption. `CoverImage=` points directly to an uploaded cover and takes precedence over the issue's cover.

Each tile links to the issue article when there is one, or to the cover's file article when only the cover exists. A missing cover displays **Cover unavailable**. A title by itself creates an unlinked placeholder.

When every caption in a grid starts with the same publication name, as in *Intelligent Life - Autumn 2007*, the grid shows only what follows the name: *Autumn 2007*. The full title stays in each image's description. If even one caption is different, every caption is shown in full.

## Long grids

A grid with more than 100 issues folds. Readers see the first row of covers and a **Show all** button that opens the rest. Divide a long grid into periods with `Group=` lines. Each one goes on a line of its own, and the issues after it belong to that period:

```markdown
{{CoverGrid
Group=1950s
playboy-december-1953
playboy-january-1954
Group=1960s
playboy-january-1960
}}
```

Each period gets its own label, first row and **Show all** button. Use decades for a monthly, years for a weekly, or volumes for a publication numbered by volume.

## Keeping the issue grid current

Saving an issue checks for its link in the publication's grids. Saving a publication checks the current issues that link to it through their publication field. Warnings appear in the editor and the API response. They do not change either article. Old importer rows with `Image=file:... |#| Link=... |#| Caption=...` still link to the issue using its title and primary cover. Replace them with the current issue slug and remove `|~|` separators.

After publishing an issue article, open the article for its publication or edition and add the issue's current URL slug to the appropriate grid. A publication whose name changed significantly has one grid per name, so use the grid for the name the issue appeared under. A change such as dropping "The" or a possessive keeps one grid. Put the issue in its place in publication order, in its period's group when the grid has groups.

If there is no grid, start one under the publication's issue heading. If it has no issue heading, add `## Issues` before External links or the end matter. Start the grid with the new issue's slug even if it has no cover.

If the issue already has a title-only or cover-only tile, add the slug at the start of that line followed by `|#|`. This keeps the caption and any explicit cover and makes the tile link to the issue. For example, change `Title=Issue 4` to `wired-issue-4 |#| Title=Issue 4`.

After saving the publication article, check that exactly one tile in the correct grid links to the issue and shows the cover or **Cover unavailable**.

Use [IssueNavigation](/wiki:issue-navigation) on the individual issues to connect confirmed neighbors. The grid can help you find candidates, and a confirmed sequence can continue across a publication name change.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:issue-navigation",
        "title": "Wiki: Issue Navigation Directive",
        "display_title": "Wiki: Issue Navigation Directive",
        "text": """Use `{{IssueNavigation}}` on an issue article to help readers move to the preceding or following issue. Each card shows the issue's full title and its primary [cover](/wiki:cover-carousel).

## Syntax

```markdown
{{IssueNavigation Previous=cinefex-no-21-april-1985 |#| Next=cinefex-no-23-august-1985}}

{{Citations}}
```

Use the bare slugs of the issue articles, without a leading slash. Put the directive on a line by itself immediately before `{{Citations}}`. After an External links list, start the directive at the left margin. If a stub has no bibliography, place it at the end of the body before the end matter. The directive adds a **Continue in this series** heading.

## Choose the neighbors

Follow the order in which the issues appeared in that edition. Confirm the intended issue articles or stubs in the same site and language. The sequence can continue across a magazine name change, and the cards show the full title as it appears on each issue's article. When the run ends, an immediate neighbor has no article, or the sequence is uncertain, omit that side. For example:

```markdown
{{IssueNavigation Next=cinefex-no-23-august-1985}}
```

An issue with no available cover still gets a text link. A former article slug follows the renamed article until another article claims that slug. Use current slugs when adding a link.

## Check after saving

Follow each card to confirm it opens the intended issue. Save warnings identify syntax problems, placement, and links the cards cannot use. Fix those warnings on the issue you edited. Changes to the other issue or to the publication's [CoverGrid](/wiki:cover-grid) are separate edits.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:issue-pages",
        "title": "Wiki: Issue Pages Directive",
        "display_title": "Wiki: Issue Pages Directive",
        "text": """The `{{IssuePages}}` directive shows every page of an issue, small, on mats: the front cover on its own, the inside pages in facing pairs or on fold-out mats, and the back cover on its own.

## Syntax

```markdown
{{IssuePages file:pages-of-gq-1998-03}}
```

Name the File article that holds the issue's page sheet. The `file:` prefix is optional.

## The page sheet

The pages come from one image, a *page sheet*, that holds every page of the issue 200 pixels high. It is made from the issue's PDF with the PdfToSprite tool, which also writes a line describing where each page is in the sheet:

```markdown
{{IssueThumbnailsData Hash=… |#| HeightPixels=200 |#| RowWidths=… |#| Positions=…}}
```

1. Upload the sheet (an `.avif` file) as a File article, such as `pages-of-gq-1998-03`.
2. Paste the tool's line, exactly as written, into that File article's text. It shows nothing on the file page.
3. Add `{{IssuePages file:pages-of-gq-1998-03}}` to the issue article where the pages should appear.

If you upload a new sheet for the same File article, paste the new line too: the pages are not shown when the image and the line do not match.

## Three-panel fold-outs

Tap the double chevron or anywhere on its mat to unfold the sheet. Tap again to close it. With a keyboard, focus the mat and press Enter or Space. The mat widens as far as the gallery allows. If it already fills the row, the thumbnails shrink to fit. The gallery uses the same small images throughout. Print and browsers without JavaScript show the sheet open.

On the **File article**, add ` |#| Foldouts=67-69,70-72` just before the closing `}}` of the generated `{{IssueThumbnailsData}}` line. Substitute the three consecutive PDF pages for each verified side. Count the front cover as 1, even if printed page numbers differ. Leave the facing page out of the range.

- **67–69** starts on an odd page. Page 66 stays on the left while the sheet unfolds to the right over the top.
- **70–72** starts on an even page. The panels pull out to the left from underneath page 72. Page 73 stays on the right.
- **70–72,73–75** pairs an even range immediately followed by an odd range into one six-page mat closed on pages 72–73. The left tab pulls out pages 70–72 and the right tab pulls out pages 73–75 independently.

A single side can be listed alone. Each fold-out mat needs unshared inside pages (four for a single side, six for a paired double side) and cannot overlap another group or include a cover. A panorama scanned as one PDF page is already one thumbnail. Leave it out of the list. Check the ranges again whenever you replace the sheet.

## How it looks

Ordinary pages are paired in the order of the PDF, so its first page is the front cover and its last page the back cover. Each mat is labeled *Front cover*, *Pages 2–3* and so on, and each page has its own description for screen readers.

## Captions

To describe a mat in place of its page label, add a line for it after the file, with the page or pair of pages and the caption:

```markdown
{{IssuePages file:pages-of-gq-1998-03
1 |#| Caption=Liam Neeson
2-3 |#| Caption=Ralph Lauren Purple Label
360 |#| Caption=Calvin Klein
}}
```

Number pages as the mats do, from the front cover as page 1. Either page of a spread names the whole spread, so `2`, `3` and `2-3` all mean the same mat. For a fold-out, caption the whole mat once using one page, such as `66 |#| Caption=Centerfold`. Remove any second caption for the same mat. Mats without a line keep their page label.

Captions are written in the issue article, not the file, so each language's article has its own. Keep them short: a caption is one line, and at most about 17 characters fit under a single page and 33 under a spread. Longer captions are cut short on the page, and saving warns about them.

An issue with more than ten mats initially shows a row and a half. If a fold-out wraps, the preview keeps the open mat above the fade. **Show all** reveals the rest.

## When nothing shows

Readers see nothing when the File article does not exist, has no line, or has a line that does not match its image. Saving warns about a line that cannot be read, about `{{IssuePages}}` with no file, and about caption lines it cannot use. A caption for a page past the end of the issue, or for a mat that already has one, is left out. The reason for anything else is noted in the page source, as `IssuePages:` followed by the problem.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:timeline",
        "title": "Wiki: Timeline Directive",
        "display_title": "Wiki: Timeline Directive",
        "text": """The `{{Timeline}}` directive creates a stylized vertical milestone timeline with circular nodes and dotted connectors.

## Syntax

```markdown
{{Timeline
Title=Magazine Inception |#| Date=January 1985 |#| Description=Founded by **Example Publishing** in San Francisco.
|~|
Title=Major Format Overhaul |#| Date=Fall 1991 |#| Description=Switched to perfect binding and expanded coverage to consumer hardware.
|~|
Title=Renamed *Example Monthly* |#| Date=1995 |#| Description=*Example Magazine* becomes *Example Monthly*.
|~|
Title=Digital Transition |#| Date=2001 |#| Description=Ceased regular print run; archive migrated to digital distribution.
}}
```

## Delimiters

* **`|~|`:** Separates each milestone entry.
* **`|#|`:** Separates properties within a milestone.

## Supported Properties

| Canonical Property | Required | Accepted Aliases | Description |
| :--- | :--- | :--- | :--- |
| **`Title`** | Yes | `Heading`, `Header`, `Name` | The headline of the milestone event. Supports `*italics*` (for publication names) and `**bold**`; other formatting shows as typed. |
| **`Date`** | No | `Time`, `Period`, `Year` | Date, year, or timeframe displayed in italics. |
| **`Description`** | No | `Body`, `Content`, `Text`, `Desc` | Narrative explanation. Supports Markdown formatting (bold, italics, links). |

## Styling

Timelines render as a semantic `<ol class="timeline">` list with CSS styles defined for clean typography, hollow circular markers, and dashed vertical connecting lines.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:pull-quote",
        "title": "Wiki: Pull Quote Directive",
        "display_title": "Wiki: Pull Quote Directive",
        "text": """The `{{PullQuote}}` directive renders a large typographical pull quote with optional author attribution.

## Syntax

```markdown
{{PullQuote "The print magazine is an enduring cultural medium." |#| Jane Doe, Founder}}
```

or without attribution:

```markdown
{{PullQuote "A bold step forward in typography and design."}}
```

## Features

* **Quotation Marks:** Surrounding straight double quotes (`"..."`) are automatically removed and styled using CSS quotes.
* **Attribution:** Any text after the `|#|` separator renders as a styled `<cite>` attribution line beneath the quote.
* **Placement:** Can be placed inline or as a standalone block between paragraphs to highlight key takeaways.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:hatnote",
        "title": "Wiki: Hatnote Directive",
        "display_title": "Wiki: Hatnote Directive",
        "text": """The `{{Hatnote}}` directive puts one short italic line at the top of an article, above the lead, pointing readers to another article with the same name.

## Syntax

Write it on a line of its own among the top lines, after the eyebrow and any header image:

```markdown
{{ShortDescription American women's magazine first published in 1973}}
{{Eyebrow MAGAZINE}}
{{Hatnote For the 1955–1957 men's magazine, see [*Playgirl* (1955–1957)](/playgirl-1955-1957).}}
```

The text can hold links and *italics*. Italic words show upright, because the hatnote itself is italic.

## When to use it

* Only when two Magazedia articles share a name: two unrelated magazines, or national editions such as *GQ (USA)* and *GQ (UK)*.
* One hatnote per article, and one sentence: "For …, see …." or "Not to be confused with …."
* Link only to an article that exists.

When you save, the wiki points out a hatnote written below the lead, where it would no longer sit at the top of the page.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:stub",
        "title": "Wiki: Stub Directive",
        "display_title": "Wiki: Stub Directive",
        "text": """The `{{Stub}}` directive marks an article as an incomplete stub that needs additional information, research, or citations.

## Syntax

Place the directive on its own line, typically at the end of the article:

```markdown
{{Stub}}
```

## Banner Output

The directive generates a prominent callout banner:
* Includes an informational stub icon.
* Identifies the current site by name.
* Links to **`/wiki:stub`** (this guide).
* Generates a direct link to the article editor (`/slug/edit`) inviting contributors to expand the page.

## Best Practices

* Place `{{Stub}}` near the bottom of the article, after the main text and before `{{Footnotes}}`, `{{Citations}}`, and `{{Categories}}`.
* When an article is sufficiently expanded with complete sections, remove the `{{Stub}}` marker.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:footnotes",
        "title": "Wiki: Footnotes Directive",
        "display_title": "Wiki: Footnotes Directive",
        "text": """The `{{Footnote}}` and `{{Footnotes}}` directives provide inline explanatory notes and a collected footnote list.

## Syntax

### 1. Inline Footnote Reference
Insert `{{Footnote ...}}` directly adjacent to the text being annotated:

```markdown
The inaugural run was printed on recycled paper.{{Footnote Confirmed by the production manager in a 1995 interview.}}
```

### 2. Collected Footnotes Block
Place `{{Footnotes}}` where you want the collected notes list to appear (typically under a `## Notes` heading):

```markdown
## Notes

{{Footnotes}}
```

## How It Works

* **Automatic Numbering:** Footnotes are automatically assigned sequential numbers (`¹`, `²`, `³`...) in document order.
* **Bidirectional Navigation:** Clicking the inline marker jumps down to the corresponding note. Clicking the return arrow (`↩`) in the note jumps back to the exact reading position.
* **Rich Markdown Support:** Footnote content supports full Markdown, including italics, bold, code, and external links.

> [!IMPORTANT]
> Always include a single `{{Footnotes}}` block near the end of your article if you have placed inline `{{Footnote}}` markers. Without it, inline references will render but no notes list will be displayed.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:citations",
        "title": "Wiki: Citations Directive",
        "display_title": "Wiki: Citations & Bibliography Directive",
        "text": """The `{{Citation}}` and `{{Citations}}` directives create professional academic / Wikipedia-style inline bibliographic citations (`†N`) and an aggregated, deduplicated reference list.

## Syntax

### 1. Inline Citation
```markdown
Early computing publications emerged from amateur radio circles.{{Citation author=Brand, Stewart |#| title=Spacewar |#| journal=Rolling Stone |#| volume=7 |#| issue=11 |#| pages=50-58 |#| year=1972 |#| url=https://rollingstone.com/spacewar}}
```

### 2. Bibliography List
Place `{{Citations}}` where the collected bibliography should be rendered:

```markdown
## References

{{Citations}}
```

## Recognized Citation Properties

| Property | Repeatable | Description |
| :--- | :--- | :--- |
| **`author`** | Yes | Author name(s). Multiple authors are joined with commas and “and”. |
| **`title`** | No | Article or chapter title (rendered in italics). |
| **`journal`** | No | Magazine or periodical name. |
| **`publisher`**| No | Publishing house (used if `journal` is absent). |
| **`volume`** | No | Volume number (rendered as `vol. X`). |
| **`issue`** | No | Issue number (rendered as `no. Y` when volume is present). |
| **`pages`** | No | Page range (rendered as `pp. 12-24`). |
| **`year`** | No | Publication year. |
| **`doi`** | No | Digital Object Identifier (automatically linked to `https://doi.org/...`). |
| **`url`** | No | Direct outbound link. Links the title or displays the hostname. |

## Deduplication

If the identical citation payload appears multiple times in an article, it is de-duplicated into a single bibliography entry with multiple return back-links, lettered a, b, c under the entry.

## Long Lists

A long bibliography opens folded on the article page, with a **Show all citations** button below it. Following a citation mark in the text to an entry that is folded away opens the list automatically.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:categories",
        "title": "Wiki: Categories Directive",
        "display_title": "Wiki: Categories Directive",
        "text": """The `{{Category}}` and `{{Categories}}` directives manage article categorization and render a bottom category navigation button bar. A category's own page lists its members with `{{CategoryMembers}}`.

## Syntax

### 1. Tagging Categories
Tag an article by placing `{{Category ...}}` directives anywhere in the document:

```markdown
{{Category Technology}}
{{Category American magazines}}
{{Category Magazines founded in the 1970s}}
```

### 2. Rendering the Category Bar
Place `{{Categories}}` at the very bottom of the article:

```markdown
{{Categories}}
```

## Behavior and Navigation

* **Silent Inline Markers:** `{{Category ...}}` produces no direct inline output where it is written; it registers the article in the specified category.
* **Styled Category Buttons:** `{{Categories}}` aggregates all tags and outputs a list of button badges linking to `/category:<slug>` (e.g. `/category:technology-magazines`).
* **Slug Generation:** Category names are trimmed, lowercased, and converted to kebab-case (spaces replaced by hyphens, punctuation removed). To keep a category's address when you change its name, give the slug explicitly: `{{Category Fashion periodicals|#|fashion-magazines}}`.

## Topics

What a publication or issue is about is recorded with **topics**, the buttons at the top of the home page. Pressing one shows only the covers in that topic. Use the topic names exactly as written below, and add every one that fits, usually one to three. An issue takes its publication's topics.

```markdown
{{Category Fashion & Beauty}}
{{Category Men's Interest}}
```

News & Politics, General Interest, Ideas & Criticism, Business & Finance, Law & Justice, Science & Nature, Computing, Technology, Video Games, Games & Puzzles, History, Military & Defence, Art & Design, Photography, Architecture, Music, Film, TV & Radio, Performing Arts, Celebrity & Royalty, Literature & Fiction, Comics & Manga, Humour & Satire, True Crime, Women's Interest, Men's Interest, LGBTQ+, Fashion & Beauty, Home & Garden, Food & Drink, Travel & Outdoors, Health & Medicine, Sport & Fitness, Hunting, Shooting & Angling, Transport & Vehicles, Hobbies & Crafts, Collecting & Antiques, Pets & Animals, Farming & Rural Life, Children & Youth, Family & Relationships, Education & Careers, Religion & Belief, Paranormal & Esoteric, Consumer & Shopping, Trade & Professional, Adult.

Other categories record facts rather than subjects: country (*American magazines*), language, how often it comes out, when it was founded or closed, and the group a title belongs to (*Vogue magazines*). Subject categories such as "Fashion magazines" are no longer used; write the topic instead.

## Category Pages

A category's page is at `/category:<slug>`. Until someone writes it, a category that has members gets a page listing them automatically, with a **Write this page** link; a category nothing belongs to has no page until one is written.

A written category page is an ordinary article of type **Category**. Write an introduction, headings, notes and footnotes as you like, and put `{{CategoryMembers}}` on a line of its own where the list of members belongs:

```markdown
Fashion magazines cover clothing, beauty and the people who make them.

{{CategoryMembers}}
```

### Sections

To group members, list some by hand with ordinary links, adding a note after any of them, and finish with `{{CategoryMembers SkipLinked}}`. It lists only the members the page does not already link, so nobody appears twice:

```markdown
## The style press

- [i-D](/i-d), which started as a stapled fanzine in 1980
- [The Face](/the-face)

## Everything else

{{CategoryMembers SkipLinked}}
```

* **What counts as linked:** an ordinary link such as `[i-D](/i-d)` anywhere on the page, above or below the list. A name mentioned without a link does not count.
* **Headings:** `{{CategoryMembers}}` prints its own "Articles in this category" heading; `{{CategoryMembers SkipLinked}}` prints none, so write your own above it.
* **One list per page.** Saving warns about a second list, a misspelt option, the old name `{{CategoryArticles}}`, and a category page that does not list its members at all.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    },
    {
        "slug": "wiki:display-title",
        "title": "Wiki: Display Titles & Logo Tokens",
        "display_title": "Wiki: Display Titles & Logo Tokens",
        "text": """An article's **Display Title** (set in the editor's **Display Title** field, or as `DisplayTitle` through the API) customizes only the main `<h1>` heading at the top of the article and on its `/links` page. Everywhere else — browser tabs, search results, sitemaps, and category lists — the article is named by its canonical **Title**.

Leave **Display Title** empty (or equal to **Title**) unless the heading needs explicit line breaks or a publication logo token.

## Plain Text & Line Breaks

**Display Title** is plain text, never Markdown or HTML. Characters such as `*`, `_`, and `<br>` appear literally in the heading, so do not wrap publication names in asterisks.

* **Multi-line headings:** Enter a real line break to split a heading across lines — typically in place of ` - ` separators between a publication name and an issue designation:

```text
Outlander
Issue 01
```

* **Slash breaks:** Forward slashes (`/`) automatically gain optional word-break opportunities (`SPRING/SUMMER` can wrap cleanly after `/`) without changing the stored text.

## Logo Tokens

A logo token replaces visible heading text with the current image from a `File` article in the same site and culture, while keeping `Fallback Text` for screen readers and falling back to `Fallback Text` if a referenced file is missing:

```text
[[Fallback Text|#|file-slug]]
```

Both bare slugs (`outlander-logo`) and `file:`-prefixed slugs (`file:outlander-logo`) are accepted. A token placed on a line by itself renders as a centered block logo above or below adjacent lines:

```text
[[Outlander|#|outlander-logo]]
Issue 01
```

### 1. Monochrome Mask (Default)

```text
[[Outlander|#|outlander-logo]]
```

By default, a single-file token uses the file's alpha channel as a CSS `mask` painted in `currentColor`, so single-color wordmarks automatically match the heading color in both light and dark themes.

### 2. Multi-Color & Shaded Logos (`|#|color`)

```text
[[GQ|#|gq-logo|#|color]]
```

Adding the `|#|color` option (or `|#|mode=color`) renders the logo as an unmasked `<img>` instead of a silhouette mask. Use this for:

* Multi-color brand marks,
* White-on-color rectangular badges whose outer canvas is transparent, and
* Multi-tone shaded vector artwork.

Unmasked logos still receive the heading's 3D extrusion shadow along their outer alpha silhouette. Do not make a single SVG adapt to dark mode with an inline `<style>` block (`color-scheme`, `@media (prefers-color-scheme: dark)` or `light-dark()`): Safari and iPhone browsers resolve those from the device's dark mode setting, not the page's, so the dark-mode colors show on the light page. When part of a logo needs different colors in each theme, use a light/dark pair (below).

### 3. Separate Light & Dark Logos (`|~|` or `,`)

When a publication needs two distinct logo files for light and dark backgrounds, list the light slug first and the dark slug second inside the file slot, separated by `|~|` or `,`:

```text
[[Mojo|#|mojo-logo-light|~|mojo-logo-dark]]
```

or:

```text
[[Mojo|#|mojo-logo-light, mojo-logo-dark]]
```

* **Delimiters:** Use `|~|` or `,` between the two file slugs. `|#|` separates whole token options, not lists of values.
* **Default mode:** Light/dark pairs render unmasked (`color`) by default and switch automatically with the active `color-scheme`. Append `|#|mask` (`[[Brand|#|brand-light|~|brand-dark|#|mask]]`) if both files are monochrome silhouettes.
* **Resolution:** Both the light and dark `File` articles must exist and be active; if either slug is missing or an unknown `|#|` option is given, the token falls back cleanly to `Fallback Text`.

## Rules and Backlinks

* **Site and culture scope:** Referenced `File` articles must exist in the same site and culture as the article using the token.
* **Accessibility:** The graphic is marked decorative (`aria-hidden="true"`) while `Fallback Text` remains in the `<h1>` for assistive technologies and plain-text extraction.
* **File backlinks:** Visiting `/file:<slug>/links` lists articles referencing that file in `DisplayTitle`, including `|#|color` logos and either side of a `|~|` or `,` light/dark pair.

---
*Return to the [Formatting Guide](/wiki:formatting).*"""
    }
]

def main():
    conn = sqlite3.connect(DB_PATH, timeout=10.0)
    cursor = conn.cursor()

    cursor.execute("PRAGMA busy_timeout = 5000;")
    now_utc = datetime.now(timezone.utc).isoformat()

    print(f"Connecting to database: {DB_PATH}")
    print(f"Author User ID: {USER_ID}")

    inserted_count = 0
    for article in ARTICLES:
        slug = article["slug"]
        title = article["title"]
        display_title = article["display_title"]
        text = article["text"]

        # Check if already exists
        cursor.execute("SELECT Id FROM ArticleRevisions WHERE UrlSlug = ? AND IsCurrent = 1", (slug,))
        existing = cursor.fetchone()
        if existing:
            print(f"Article {slug} already exists (Id={existing[0]}), skipping.")
            continue

        canonical_id = str(uuid.uuid4())

        cursor.execute("""
            INSERT INTO ArticleRevisions (
                CanonicalArticleId,
                SiteId,
                Culture,
                Title,
                DisplayTitle,
                UrlSlug,
                IsCurrent,
                Type,
                Text,
                CanonicalFileId,
                RevisionReason,
                CreatedByUserId,
                DateCreated,
                DateDeleted
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
        """, (
            canonical_id,
            SITE_ID,
            CULTURE,
            title,
            display_title,
            slug,
            1,          # IsCurrent
            TYPE_INFO,  # Type = 4 (ArticleType.Info)
            text,
            None,       # CanonicalFileId
            "Initial documentation page creation",
            USER_ID,
            now_utc,
            None        # DateDeleted
        ))
        inserted_count += 1
        print(f"Created: {slug} ('{display_title}')")

    conn.commit()
    conn.close()
    print(f"\nSuccessfully created {inserted_count} articles in app.db.")

if __name__ == "__main__":
    main()
