# Markdig Extension Reference

This document describes the Markdown features configured by WikiWikiWorld. It is verified against the application pipeline in `src/WikiWikiWorld.Web/Services/MarkdownPipelineFactory.cs`, the custom extensions in `src/WikiWikiWorld.Web/MarkDigExtensions`, and Markdig 0.42.0.

## Pipeline overview

WikiWikiWorld has two Markdown pipelines:

| Pipeline | Used for | Features |
| --- | --- | --- |
| Full article | Article revisions and article-derived metadata | CommonMark, all custom WikiWikiWorld extensions, and Markdig's advanced extensions except media links |
| User content | Short discussions, private messages and notes | CommonMark, automatic links, extra emphasis, extended lists, pipe tables, and hard line breaks |

Raw HTML is disabled in both pipelines. An author-written `<script>`, `<iframe>`, or other HTML element is displayed as text rather than executed. The full article pipeline removes Markdig's built-in media-link extension. Use `{{Video file:slug}}` for an uploaded clip, `{{YouTube ...}}` for a YouTube video or `{{Instagram ...}}` for an Instagram post.

Both pipelines apply `MarkdownSafetyExtension` to parsed destinations, including nested custom footnotes, infobox facts, timeline descriptions and issue-credit names. Ordinary links allow relative/internal URLs, HTTP, HTTPS, FTP, `mailto:` and `tel:`. Images allow relative/internal URLs and HTTP/HTTPS. Unsupported schemes (including `javascript:`, `data:` and `file:`) and control characters clear the destination while preserving visible text or image alt text; an angle-bracket autolink such as `<javascript:…>` becomes plain text. Citation URLs have their own narrower HTTP/HTTPS-only policy below.

Custom `{{...}}` directives are available only in the full article pipeline. The user-content pipeline displays them literally.

## Custom directive conventions

| Syntax | Meaning |
| --- | --- |
| `{{Name}}` | A marker with no parameters |
| `{{Name VALUE}}` | A directive with one positional value |
| `|#|` | Separates properties within one item |
| `|~|` | Separates repeating items in a container |
| `Key=Value` | Assigns a named property |
| `file:slug` | Refers to a file article; accepted only where documented |

Directive names are case-sensitive. Named properties are generally case-insensitive. Unless a directive explicitly supports Markdown in a value, treat its values as plain text. Delimiter escaping is directive-specific: infobox values support nested directives, backslash-escaped punctuation, and literal delimiters inside inline code; other structured directives retain their documented delimiter restrictions.

## Custom directive index

| Directive | Extension class | Kind | Purpose |
| --- | --- | --- | --- |
| `Subtitle` | `SubtitleExtension` | Block metadata | Subtitle beneath the article title |
| `TitleSuffix` | `TitleSuffixExtension` | Block metadata | Optional phrase after the article title in the HTML head |
| `ShortDescription` | `ShortDescriptionExtension` | Block metadata | SEO and summary description |
| `Eyebrow` | `EyebrowExtension` | Block metadata | Article-type label above the title |
| `Source` | `SourceExtension` | Block metadata | File or image provenance |
| `IssueThumbnailsData` | `IssuePagesExtension` | Block metadata | Page layout of an issue's sprite sheet, in the sheet's File article |
| `HeaderImage` | `HeaderImageExtension` | Block metadata | Article hero image |
| `ArticleContents` | `ArticleContentsExtension` | Block | Jump links to the current article’s sections |
| `Hatnote` | `HatnoteExtension` | Block | Top-of-article pointer to another article sharing the name |
| `Stub` | `StubExtension` | Block | Incomplete-article notice |
| `Image` | `ImageExtension` | Inline | Wiki-hosted image |
| `YouTube` | `YouTubeExtension` | Block | Controlled click-to-load YouTube video |
| `YouTubeLink` | `YouTubeLinkExtension` | Inline | Text link to a YouTube video, channel or handle |
| `Instagram` | `InstagramExtension` | Block | Controlled click-to-load Instagram post |
| `InstagramLink` | `InstagramLinkExtension` | Inline | Text link to an Instagram post or account |
| `DownloadsBox` | `DownloadsBoxExtension` | Block | Download information and link |
| `PullQuote` | `PullQuoteExtension` | Inline | Display pull quote |
| `Footnote` / `Footnotes` | `FootnoteExtension` | Inline + block | Inline notes and collected note list |
| `Citation` / `Citations` | `CitationExtension` | Inline + block | Bibliographic references and bibliography |
| `Category` / `Categories` | `CategoryExtension` | Inline + block | Article categories and category link list |
| `CategoryMembers` | `CategoryMembersExtension` | Block | On a category page, the list of the category's members |
| `Infobox` (legacy `PublicationIssueInfobox`) | `InfoboxExtension` | Container block | Facts box whose fields, order and labels come from the site's infobox schema |
| `CoverGrid` | `CoverGridExtension` | Container block | Publication issue grid with linked covers and placeholders |
| `IssueNavigation` | `IssueNavigationExtension` | Block | Editor-selected previous and next issues with full titles and primary covers |
| `CoverCarousel` | `CoverCarouselExtension` | Container block | Standalone cover carousel |
| `IssuePages` | `IssuePagesExtension` | Block | An issue's pages on mats: covers alone, inside pages as open spreads |
| `Timeline` | `TimelineExtension` | Container block | Chronological milestone list |
| `IssueCredits` | `IssueCreditsExtension` | Container block | Featured and collapsible contributor groups |

### Issue credits

`{{IssueCredits ...}}` groups contributor entries beneath author-defined titles. Group-header items use `Group=Title`, optional `Featured=true` (always visible), and optional `Open=true` (initially expanded). Other groups start closed. Separate items with `|~|` and properties with `|#|`. Each credit entry accepts an optional plain-text `Role=` and one or more `Name=` properties; names support inline Markdown and article links. Each group needs at least one entry. Group headers and credit entries are separate items.

See the [complete authoring guide](doc/issue-credits.md), [designer handoff](doc/issue-credits-designer-handoff.md), and [unstyled HTML fixture](doc/issue-credits-example.html). The local wiki guide is `/wiki:issue-credits`. Run `python scripts/publish_issue_credits_docs.py` to add it and a revisioned formatting-index link to an existing local database; existing credits documentation is preserved.

`ApprovedNoFollowLinksExtension` has no author directive. It post-processes links and is documented under [Link processing](#link-processing).

## Metadata directives

Metadata directives do not render their value in the article body. The article view reads the extracted metadata and places it elsewhere on the page. When several copies are present, the first matching directive is used unless noted otherwise.

### `Subtitle`

Sets the subtitle displayed beneath the article title.

```markdown
{{Subtitle The independent magazine that changed technology publishing}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| Positional subtitle text | Yes | Plain text; leading and trailing whitespace is removed |

- Metadata key: `Subtitle`.
- The first `Subtitle` block is considered; if it is empty, subtitle metadata is not set.
- The directive must be on one line and include the space after `Subtitle`.

### `ShortDescription`

Sets the short description used for summaries and metadata.

```markdown
{{ShortDescription Wired Magazine, Issue #1, January 1993.}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| Positional description | Yes | Plain text; leading and trailing whitespace is removed |

- Metadata key: `ShortDescription`.
- The first block is used.
- The directive must be on one line.

### `TitleSuffix`

Write a single line such as `{{TitleSuffix Science Fiction and Publishing History}}` among the article’s top lines. For an article titled *Omni*, this gives the browser title *Omni • Science Fiction and Publishing History • Magazedia*. Supply only the phrase, in plain text. The first top-level directive in the displayed revision supplies the value. With a blank or omitted suffix, the title reads *Omni • Magazedia*. See the [Title Suffix authoring guide](https://en.magazedia.com/wiki:title-suffix).

### `Eyebrow`

Selects a fixed article-type label displayed above the title.

```markdown
{{Eyebrow MAGAZINEISSUE}}
```

| Value | Displayed label |
| --- | --- |
| `MAGAZINE` | Magazine |
| `MAGAZINEISSUE` | Magazine Issue |
| `FRANCHISE` | Franchise |
| `ZINE` | Zine |
| `ZINEISSUE` | Zine Issue |
| `JOURNAL` | Journal |
| `JOURNALISSUE` | Journal Issue |
| `NEWSLETTER` | Newsletter |
| `NEWSLETTERISSUE` | Newsletter Issue |
| `PERSON` | Person |
| `PUBLISHER` | Publisher |
| `ORGANIZATION` | Organization |

- Values are matched without regard to case, spaces, hyphens or underscores, so `MAGAZINE ISSUE` and `magazine-issue` read as `MAGAZINEISSUE`. Write the canonical form; a save warning names it.
- Metadata key: `Eyebrow`.
- The first valid block is used.
- Only the values above (and the film values in the source) are supported. An unknown value is consumed rather than displayed as source text, so the page shows no label; a save warning lists the valid values. Replace removed `MAGAZINEFRANCHISE` values with `FRANCHISE`.

### `Source`

Records the source or provenance of a file or image.

```markdown
{{Source Original print scan}}

{{Source https://example.com/archive/scan.jpg}}

{{Source Internet Archive scan |#| https://example.com/archive/scan.jpg}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| Source text | Yes | Plain display text |
| Source URL | No | Separated from the text with `|#|` |

- A value beginning with `http://` or `https://` is treated as both the text and URL.
- In the two-part form, an empty text value falls back to the URL.
- Metadata keys: `SourceText` and, when present, `SourceUrl`.
- The first block is used.

### `HeaderImage`

Sets the article hero image by referring to a current file article in the same site and culture.

```markdown
{{HeaderImage wired-issue-1-cover}}

{{HeaderImage file:wired-issue-1-cover}}

{{HeaderImage file:header-for-george |#| Focus=center |#| AltText=Portrait of a woman in a white powdered wig and a black coat with yellow lapels.}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| File article slug | Yes | Bare slug or `file:`-prefixed slug |
| `Focus` | No | `top`, `center` or `bottom` controls framing. Defaults to top. |
| `AltText` | No | Plain description of an informative picture. Use an empty `AltText=` for a decorative image. |

- The reference is slug-normalized before lookup.
- The referenced article must have a current canonical file revision.
- The first successfully resolved header image becomes the hero image.
- A legacy header without `AltText` uses a descriptive file title when available. Add a description when the file title is a generic upload label. The header helper encodes directive punctuation in the copied description.
- Metadata key: `HeaderImage`.
- An unresolved reference produces no hero image.

## Article content directives

### `ArticleContents`

Place `{{ArticleContents}}` on its own line after metadata and any hatnote, before the lead. The first top-level marker renders a navigation list. Top-level `##` headings become topics. Their `###` headings appear with the parent link when selected. Unparented `###` headings and populated Footnotes and Citations link directly. Empty indexes, deeper headings and headings inside components are omitted.

The server supplies all links without JavaScript. On article pages, `article-view.js` measures the wrapped topics, fades halfway through row two and removes **All sections** after a single expansion. Use `{{IssueContents}}` for a printed contents page. See [the editor and bot guide](https://en.magazedia.com/wiki:article-contents).

### `Hatnote`

Renders one short italic line above the lead that points readers to another article sharing this one's name, like a Wikipedia hatnote.

```markdown
{{ShortDescription …}}
{{Eyebrow MAGAZINE}}
{{Hatnote For the 1955–1957 men's magazine, see [*Playgirl* (1955–1957)](/playgirl-1955-1957).}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| Text | Yes | Inline Markdown: links, `*italic*` (shown upright inside the italic line), `**bold**` |

- Write it on a line of its own among the top lines, after `{{Eyebrow}}` and any `{{HeaderImage}}`. It renders where it is written, as `<div class="hatnote" role="note">`, so the lead's first paragraph keeps its uppercase first line.
- A directive with no text, or with other text after its closing braces on the same line, is not a hatnote and stays visible as text.
- Saving reports a hatnote written after the lead or any other article content (see [Save warnings](#save-warnings)).
- Use it only when two Magazedia articles share a name, such as two unrelated magazines or national editions. One hatnote per article, one sentence: "For …, see …." or "Not to be confused with …."

### `Stub`

Renders an incomplete-article notice at the directive's location. It is normally the last item in an article.

```markdown
{{Stub}}
```

- Takes no parameters.
- Displays the current site name when available.
- Links to `/wiki:stub` and to the current article editor when enrichment supplied an edit URL.
- Multiple markers render multiple notices.

### `Image`

Renders an image from a current file article in the same site and culture. Written on its own line, it renders a semantic `<figure class="article-image ...">` with optional framing, caption, and credit; written inside prose, it renders an inline `<img>`.

```markdown
{{Image file:playboy-rabbithead-logo |#| Layout=aside |#| Size=small |#| Frame=paper |#| Alt=Playboy Rabbit Head emblem |#| Caption=The Rabbit Head logo, designed by Art Paul for *Playboy*. |#| Credit=Art Paul / Playboy}}
```

| Parameter | Required | Allowed values or behavior |
| --- | --- | --- |
| File article slug | Yes | Bare slug or `file:`-prefixed slug |
| `Layout` | No | `center` (default), `aside` (floated `inline-end`), `start` (floated `inline-start`), `full`, `breakout`, or `max` |
| `Size` | No | `small`, `medium`, or `large` (applies to `center`, `aside`, and `start`; defaults to `medium` on `aside`/`start` and is ignored on `full`/`breakout`/`max`) |
| `Frame` | No | `none` (default), `border` (hairline edge), `paper` (light specimen mat), or `dark` (dark mat for white/light logos) |
| `Alt` | No | Plain alternate text; falls back to the file article title |
| `Caption` | No | Caption rendered inside `<figcaption>` with safe inline Markdown (emphasis and links) |
| `CaptionPosition` | No | `bottom` (default) or `top` (renders `Caption` above the image while `Credit` stays at the bottom; framed figures style top captions as a flush header band) |
| `Credit` | No | Attribution line rendered beneath the image/caption in muted text with safe inline Markdown |
| `Link` | No | `file` (default; wraps the image in a link to its file article) or `none` |

- Named properties and enum values are case-insensitive.
- Canonical syntax uses `|#|` between properties (and accepts legacy bare `|` before recognized property names).
- `Layout=aside` and `Layout=start` float into the margin rail on wide viewports and stack centered below `44rem` via `@container article-body`.
- Emits `width` and `height` attributes when known on the file revision, along with `loading="lazy" decoding="async"`.
- An unresolved article, missing canonical file, or missing file revision renders the site's `missing-image.png` fallback.
- **Side-by-side rows:** Separate 2 or 3 images with `|~|` inside a single-line or multi-line `{{Image ...}}` block. Optionally put container-level options (`Layout`, `Size`, `Frame`, `Caption`, `CaptionPosition`, `Credit`, `Link`) before the first `|~|`, and per-image `Alt`, `Caption`, `CaptionPosition`, `Credit`, and `Link` on each item. Items scale proportionally to their aspect ratios so they match height cleanly without cropping, and stack vertically below `44rem`.
  ```markdown
  {{Image Layout=breakout |#| Frame=border |#| Caption=Shared caption.
  |~| file:front-sleeve |#| Alt=Front sleeve |#| Caption=Front sleeve.
  |~| file:back-sleeve |#| Alt=Back sleeve |#| Caption=Back sleeve.
  }}
  ```
- Unknown property names, unsupported `Layout`/`Size`/`Frame`/`CaptionPosition`/`Link` values, `Layout=aside`/`start` on a multi-image row, more than 3 images in one row, stray separators, `Size` combined with `full`/`breakout`/`max`, and `CaptionPosition=top` without `Caption` produce save warnings (see [Save warnings](#save-warnings)).

### `Video`

Sign in, [create an article](/create:), and choose **File** as the article type. When video uploads are available on the site, the File editor accepts MP4 and shows the size limit. Use one H.264 video track, up to 4,096 pixels per side, with AAC audio if the clip has sound.

```markdown
{{Video file:printing-press-demo |#| Caption=The press in *operation* |#| Credit=© The Printing Museum}}
```

Write the directive on its own line. The File article must be in the same site and culture. Video figures use the same caption and credit formatting as image figures.

| Property | Behavior |
|---|---|
| `Caption=` | Optional description. Supports inline Markdown such as emphasis and links. |
| `CaptionPosition=` | `bottom` by default. Use `top` to place the caption above the video. |
| `Credit=` | Optional attribution or copyright notice. Supports inline Markdown and stays below the video. |

The embed shows a thumbnail from the current revision's first decoded frame. The play control opens the source video inline with native controls, or opens the original video directly when JavaScript is disabled. The player header shows the File article title and a **File info** link. It slides away during inline playback and returns when paused, when playback ends, or when the link receives keyboard focus. The File article shows the video, its format, size and any recorded source. **File History** lets readers preview earlier uploads. To replace the video and thumbnail in the embed, upload a new MP4 revision to the same File article.

### `YouTube`

Renders a local, responsive click-to-load placeholder. No YouTube image, iframe, script, or network request is created before the reader activates it. Activation replaces the placeholder with a privacy-enhanced `youtube-nocookie.com` iframe.

```markdown
{{YouTube https://youtu.be/M7lc1UVf-VE |#| Title=YouTube player demonstration |#| StartSeconds=90 |#| Caption=Demonstration of the embedded player}}
```

| Parameter | Required | Allowed values or behavior |
| --- | --- | --- |
| Video reference | Yes | An 11-character video ID or an accepted YouTube URL |
| `Title` | Yes | Non-empty plain text used for the visible label and accessible player title |
| `StartSeconds` | No | Non-negative integer; overrides a URL timestamp |
| `Caption` | No | Plain text rendered in `<figcaption>` |

Accepted references:

- Bare IDs containing exactly 11 ASCII letters, digits, `_`, or `-`.
- `youtube.com/watch?v=VIDEO_ID`, including `www.youtube.com` and `m.youtube.com`.
- `youtu.be/VIDEO_ID`.
- `youtube.com/shorts/VIDEO_ID`.
- `youtube.com/embed/VIDEO_ID`.
- `youtube-nocookie.com/embed/VIDEO_ID`, with or without `www`.
- `http` and `https` are accepted, but only default ports and exact hosts are allowed.

URL query rules:

| URL form | Allowed query parameters |
| --- | --- |
| `watch` | `v`, `t`, `start`, `si`, `feature` |
| `youtu.be`, `shorts`, YouTube `embed` | `t`, `start`, `si`, `feature` |
| `youtube-nocookie.com/embed` | `t`, `start` |

- `t` accepts integer seconds or ordered `h`, `m`, and `s` components such as `1h2m30s`.
- `start` accepts integer seconds.
- A URL containing both `t` and `start` is rejected as ambiguous.
- Duplicate or unknown directive properties and URL parameters are rejected.
- User information, non-default ports, fragments, playlists, unsupported paths, and host-prefix tricks are rejected.
- An invalid directive remains visible as escaped text so the author can correct it.
- The no-JavaScript fallback opens the canonical YouTube watch page, including the selected timestamp.
- The iframe uses autoplay, fullscreen support, a constrained permissions policy, and `strict-origin-when-cross-origin` referrer policy.

### `YouTubeLink`

Names a YouTube video, channel or handle in running text, so authors never paste a YouTube address or a raw channel ID into prose. It renders an ordinary link with a small YouTube play mark before the label.

```markdown
In June 2008 Boss opened a {{YouTubeLink Channel=UCxNu4IGHko2yxmagLfqHtxw |#| Label=Wallace Boss}} channel.
The {{YouTubeLink Video=nGgnmxTaMsQ |#| Label=Warren MacKenzie interview}} runs 31 minutes.
Later uploads are on {{YouTubeLink Handle=@example |#| Label=the publisher's channel}}.
```

| Property | Required | Value |
| --- | --- | --- |
| `Video` | One of the three | An 11-character video ID, or any video URL `{{YouTube}}` accepts; a timestamp is kept |
| `Channel` | One of the three | A channel ID: `UC` followed by 22 letters, digits, `-` or `_` |
| `Handle` | One of the three | A handle, with or without `@`: 3 to 30 letters, digits, `.`, `-` or `_` |
| `Label` | Yes | Plain-text link text, usually the video's title or the channel's name |

- The link goes to `https://www.youtube.com/watch?v=…` (with `&t=…s` for a timestamp), `https://www.youtube.com/channel/…` or `https://www.youtube.com/@…`, always with `rel="nofollow noopener"`.
- The play mark is CSS (`a.youtube-link`); screen readers hear a visually hidden "(YouTube)" after the label.
- Property names are case-insensitive. Unknown or repeated properties, a missing label, or zero or several targets leave the directive as visible text, and the save reports why (see [Save warnings](#save-warnings)).
- It works in paragraphs, table cells, infobox values (such as `Website=`) and `{{Timeline}}` descriptions.
- Cite a YouTube source with `{{Citation … |#| url=…}}`, and embed a playable video with `{{YouTube}}`; `YouTubeLink` is for naming one in the text.

### `Instagram`

Renders a local click-to-load placeholder for an Instagram post, reel or video. No Instagram image, frame, script or network request is created before the reader activates it. Activation replaces the placeholder with Instagram's own embed frame (`https://www.instagram.com/{p|reel}/CODE/embed/`). Instagram's `embed.js` is never loaded.

```markdown
{{Instagram https://www.instagram.com/reel/DhGk5h5NZun/ |#| Title=Skiing with a husky |#| Caption=A reel from Instagram's own account}}
```

| Parameter | Required | Allowed values or behavior |
| --- | --- | --- |
| Post reference | Yes | An instagram.com post address, or a bare shortcode (treated as `/p/`) |
| `Title` | Yes | Non-empty plain text used for the visible label and accessible frame title |
| `Caption` | No | Plain text rendered in `<figcaption>` |

Accepted references:

- `instagram.com/p/CODE/`, `/reel/CODE/`, `/reels/CODE/` (stored as `reel`) and `/tv/CODE/` (stored as `p`, because Instagram's `/tv/` embed frame is empty), on `instagram.com`, `www.instagram.com` or `m.instagram.com`.
- The same paths after an account name, as profile grids link them: `instagram.com/account/reel/CODE/`.
- A shortcode is 5 to 64 ASCII letters, digits, `_` or `-`.
- The sharing parameters `igsh`, `igshid`, `img_index`, `hl` and `utm_*` are accepted and dropped; any other parameter, a repeated parameter, a fragment, user information or a non-default port is rejected.
- Duplicate or unknown directive properties are rejected, and an invalid directive remains visible as text.

Behaviour:

- The no-JavaScript fallback opens the canonical post address with no tracking parameters, in a new tab, with `rel="nofollow noopener"`.
- The frame starts 720 px tall, then takes the height Instagram reports in its `MEASURE` message. Only messages from `https://www.instagram.com` that come from one of the page's Instagram frames are used.
- Posts are at most 540 px wide and centred, matching Instagram's own embed widths.
- **Instagram embeds only public posts from public accounts that allow embedding.** A private, deleted, age-restricted or region-restricted post shows Instagram's "may be broken, or the post may have been removed" notice instead. Check the post in a logged-out private window first; if it does not open there, use `{{InstagramLink}}`.
- Class names are `post-embed*`, not anything containing "instagram": social-annoyance blocker lists (Fanboy's Social) hide elements such as `.instagram-link` on every site.
- The site's `frame-src` policy allows `https://www.instagram.com` for this frame.

### `InstagramLink`

Names an Instagram post or account in running text, so authors never paste an Instagram address into prose. It renders an ordinary link with a small Instagram mark before the label. Unlike `{{Instagram}}`, it works for posts Instagram shows only to signed-in or adult viewers.

```markdown
Playboy's {{InstagramLink Post=https://www.instagram.com/reel/DZp4Z49Ap6R/ |#| Label=reel of her Bunny-suit fitting}} accompanied the issue.
The magazine posts as {{InstagramLink Account=@playboy |#| Label=@playboy}}.
```

| Property | Required | Value |
| --- | --- | --- |
| `Post` | One of the two | Any post reference `{{Instagram}}` accepts |
| `Account` | One of the two | A username, with or without `@`: 1 to 30 letters, digits, `.` or `_` |
| `Label` | Yes | Plain-text link text |

- The link goes to `https://www.instagram.com/{p|reel}/CODE/` or `https://www.instagram.com/USERNAME/`, always with `rel="nofollow noopener"`.
- The mark is CSS (`a.post-link`); screen readers hear a visually hidden "(Instagram)" after the label.
- Property names are case-insensitive. Unknown or repeated properties, a missing label, or zero or two targets leave the directive as visible text, and the save reports why (see [Save warnings](#save-warnings)).
- It works in paragraphs, table cells, infobox values and `{{Timeline}}` descriptions.

### `DownloadsBox`

Looks up a download record by SHA-256 hash and renders its filename, human-readable file size, and download button.

```markdown
{{DownloadsBox 0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| SHA-256 hash | Yes | Matched, lowercased, against `DownloadUrl.HashSha256` for the current site |

- The parser requires a non-empty value but does not independently enforce hexadecimal characters or a 64-character length. Write the hash alone: the old `Hash=…|Description=…` form never matches a record.
- The box shows “Download file not available.” when no active record has the hash, when the record is deleted or its status is REJECTED, or when its address is not an absolute http or https URL.
- Each site holds at most one active record per hash (`UX_DownloadUrls_SiteId_HashSha256_Active`); if an older database still had two, the newest is shown.
- A resolved record displays the filename, a base-1024 size from bytes through TB, and "Provided by" its uploader.
- The download opens in a new tab with `rel="noopener noreferrer"`, plus `nofollow` unless the address's host is a trusted link domain; the address is HTML-encoded in the link.
- The button carries `data-umami-event="Download"` with the record's hash and filename as `hash` and `file` properties, so the site's Umami tracker counts clicks per file (it loads only on `en.magazedia.com`). It counts clicks, not completed downloads. The tracker sets no cookies and stores nothing in the browser; keep the event's properties to the file, never the visitor.
- Administrators add and edit records at `/Admin/Downloads` ([doc/downloads-admin.md](doc/downloads-admin.md)), which also lists the articles citing each hash and the hashes articles cite that no record has.

### `PullQuote`

Renders a styled pull quote with optional attribution.

```markdown
{{PullQuote "We are at ground zero of a worldwide revolution." |#| Louis Rossetto}}
```

| Parameter | Required | Features |
| --- | --- | --- |
| Quote text | Yes | HTML-encoded text placed in the quote paragraph; `**bold**` words render in wide heavy caps for emphasis, `*italic*` renders as italic |
| Attribution | No | Text after `|#|` (or after a new line starting with `—`), rendered as a small-caps citation line; `*italic*` is supported for publication names |

- This is an inline directive and can appear within prose.
- Surrounding straight or curly double quotes on the quote text are stripped; curly quotes are added by the renderer.
- Emphasise a few key words or a short phrase, e.g. `{{PullQuote We didn’t wake up for less than **$10,000 a day**. |#| Linda Evangelista, *Vogue* — 1990}}`.
- One pair of surrounding straight double quotes is removed from the quote.
- Saving warns when a pull quote has fewer than four prose paragraphs since the previous one, or when its words are not in the article's text (see [Save warnings](#save-warnings)).
- Quote and attribution values are not parsed as nested Markdown.

## Collected reference directives

### `Footnote` and `Footnotes`

`Footnote` creates an inline reference. `Footnotes` renders the collected numbered list, normally near the end of the article.

```markdown
The archive closed in 2005.{{Footnote See *Archive Quarterly*, issue 18.}}

{{Footnotes}}
```

| Directive | Parameter | Required | Features |
| --- | --- | --- | --- |
| `Footnote` | Footnote body | Yes | Supports Markdown, links, and multiple Markdown blocks |
| `Footnotes` | None | — | Receives and renders all custom footnotes |

- Footnotes are numbered in document order starting at 1.
- Every `Footnote` occurrence gets its own number; custom footnotes are not de-duplicated.
- References and list items include forward and return links.
- The first `Footnotes` block receives the entries and renders with `id="footnotes"` (or `footnotes-1`, etc., if an authored heading already uses `footnotes`). Use exactly one.
- Without a `Footnotes` block, references still appear but no collected list is rendered.
- Nested raw HTML remains disabled.
- Markdig's separate `[^label]` footnote syntax is also available; see [Built-in footnotes](#built-in-footnotes).

### `Citation` and `Citations`

`Citation` creates an inline `†N` reference. `Citations` renders the collected bibliography.

```markdown
The publication began in 1993.{{Citation author=Smith, Jane |#| author=Doe, John |#| title=Founding Wired |#| journal=Media History |#| volume=4 |#| issue=2 |#| pages=10-18 |#| year=1993 |#| doi=10.1000/example |#| url=https://example.com/article}}

{{Citations}}
```

| Property | Repeatable | Rendered behavior |
| --- | --- | --- |
| `author` | Yes | All values are rendered in order with commas and “and” |
| `title` | Accepted repeatedly; first used | Italicized; becomes the link when `url` is a valid HTTP/HTTPS URL |
| `journal` | Accepted repeatedly; first used | Italicized publication name; takes precedence over `publisher` |
| `publisher` | Accepted repeatedly; first used | Used when `journal` is absent |
| `volume` | Accepted repeatedly; first used | Rendered as `vol.` |
| `issue` | Accepted repeatedly; first used | Rendered as `no.` only when `volume` is present |
| `pages` | Accepted repeatedly; first used | Rendered as `pp.` |
| `year` | Accepted repeatedly; first used | Rendered as the year |
| `doi` | Accepted repeatedly; first used | Linked through `https://doi.org/` |
| `url` | Accepted repeatedly; first used | An absolute HTTP/HTTPS URL links the title, or displays its host when no title exists; unsupported or malformed destinations are shown as plain text |

- Property names are case-insensitive.
- Values are literal text: HTML and Markdown in citation fields are displayed without executing or formatting them. Bibliography italics, links and punctuation come from the renderer.
- URL attributes are HTML-encoded after scheme validation. Domain approval controls `nofollow`, not whether a destination is safe to link. Relative/protocol-relative URLs and non-HTTP schemes such as `javascript:`, `data:` and `file:` are not linked.
- Supply a raw DOI identifier (for example `10.1000/example`). Its path components are URL-encoded under `https://doi.org/`; reserved query/fragment characters remain part of the identifier, and the visible DOI is separately HTML-encoded.
- Unknown properties are retained internally but are not rendered.
- Identical raw citation payloads are de-duplicated into one bibliography entry with multiple back-links. Property reordering or other textual changes create a different citation.
- Each entry's back-links to its uses in the text are lettered a, b, c… (then aa, ab…) on a "Referenced by:" line under it.
- On the article page, a bibliography taller than about 36rem shows its first 20rem, faded, with a "Show all citations" button (`js/article-view.js`). The button, a followed link to a hidden entry, or keyboard focus reaching one opens the whole list. Without JavaScript, and in print, the full list shows.
- Citations are numbered by the first occurrence of each unique payload.
- The first `Citations` block receives the bibliography and renders with `id="citations"` (or `citations-1`, etc., if an authored heading already uses `citations`). Use exactly one.
- Without a `Citations` block, inline references still appear but no bibliography is rendered.
- External citation and DOI links open in a new tab and receive the trusted-domain `rel` policy.
- Markdig's `""cited text""` syntax is unrelated; it produces a semantic `<cite>` element rather than a bibliography entry.

### `Category` and `Categories`

`Category` records an article category without rendering at its inline location. `Categories` renders the collected category links.

```markdown
{{Category Technology Magazines}}
{{Category 1993 Publications}}

{{Categories}}
```

| Directive | Parameter | Required | Features |
| --- | --- | --- | --- |
| `Category` | Category title | Yes | Plain category name |
| `Categories` | None | — | Renders all non-empty category markers |

- Categories remain in document order. Repeated category markers currently produce repeated entries.
- Link slugs are generated by trimming the title, replacing spaces with `-`, and lowercasing it.
- Links use `/category:<slug>`.
- Every `Categories` block renders all its categories as one list of pills, the same size as the site's other list pills such as the show-more button. A list taller than about three rows is clipped to two and a half with a fade, and a "Show all categories" button below opens it, the same treatment as a long citation list (`wwwroot/js/article-view.js`); keyboard focus reaching the clipped part also opens it. Without JavaScript, and in print, every category shows. Normally use one block.

### `CategoryMembers`

On a category page (Type: Category, slug `category:<slug>`), lists the articles that belong to that category, found
by the page's own slug. The page is otherwise an ordinary article: write an introduction, headings and notes around it.

```markdown
Fashion magazines cover clothing, beauty and the people who make them.

{{CategoryMembers}}
```

| Form | Lists | Heading |
| --- | --- | --- |
| `{{CategoryMembers}}` | Every member | Prints "Articles in this category" |
| `{{CategoryMembers SkipLinked}}` | Only members the page does not link anywhere with an ordinary root-relative Markdown link | None; write your own, such as "Everything else" |

- The marker must be on a line of its own. Use one per page: hand-list members in sections with ordinary links, notes
  and all, then finish with `{{CategoryMembers SkipLinked}}`.
- 100 members per page, paged with `?CategoryPage=N`; the list is always current.
- A category with members but no written page shows an automatic, unindexed page whose text is `{{CategoryMembers}}`,
  with a "Write this page" link.
- Formerly `{{CategoryArticles}}`, which now shows as text and gets a save warning.
- Save warnings cover the old name, unknown options, a marker inside a sentence, two lists on a page, the marker on a
  page that is not a category page, and a category page with members but no list.

Full rules, including what counts as a link: [doc/category-members.md](doc/category-members.md).

## Container directives

Container directives may be written on one line, but the multi-line forms are easier to maintain.

### `Infobox`

Renders an `<aside class="infobox">` containing a definition list of facts. The word after `Infobox` names a type from the site's infobox schema, which sets the fields, their order and their labels. Use a separate `CoverCarousel` for covers.

```markdown
{{Infobox Publication
Publisher=Petersen Publishing (1963–1996) |#|
Frequency=Monthly |#|
FirstIssue=No. 1 (March 1980) |#|
ISSN=0198-1056 (print)
}}

{{Infobox PublicationIssue
Publication=[*Cinefex*](/cinefex) |#|
Issue=No. 1 |#|
CoverDate=March 1980 |#|
CoverPrice=US$4.95 |#|
CoverPrice=£3.50
}}
```

#### Placement

Like the other side boxes (`CoverCarousel`, `DownloadsBox`), an infobox floats to the end side (the right; the left in Arabic) beside the content written after it, and clears earlier side boxes so they stack. When the article column is narrower than 44rem, as on phones, side boxes stop floating and appear exactly where they are written. So:

- Never write an infobox before the first paragraph, or narrow screens open the article with the box. Put it after the first paragraph.
- Split an infobox longer than about a dozen rows into two boxes of the same type: the first after the first paragraph, the second after a later paragraph. Divide the fields in schema order and never write a field in both. Phones then show text, box, text, box.

#### Sources footer

Citations cannot go inside an infobox, `IssueContents` or `IssueCredits`, so articles cite them in a paragraph straight after the block. On the article page (`ArticleRenderer`), a paragraph made only of citations that directly follows one of these blocks is moved inside it and rendered as a `<footer class="box-sources">` labelled "Sources" (`BoxSources.cs`). This happens after citations are numbered, so numbering and the bibliography do not change. A paragraph with any other text stays where it is, and previews that do not number citations keep it in place too. If the block itself is invalid and renders as an error, its citations render as an ordinary paragraph after it.

#### Schemas

Each site's types are defined in one JSON file in `src/WikiWikiWorld.Web/InfoboxSchemas/`, read once at startup. The file names its site by `SiteId`; the file name is only for people. Magazedia (`magazedia.json`, site 1) defines two types:

- `Publication`: a whole publication, whether magazine, zine, journal, newsletter or mook. The eyebrow says which.
- `PublicationIssue`: one issue of a publication.

Each field has a `Key`, optional `Repeatable`, `Hidden`, `Format` and `Description`, and `Labels` keyed by culture. A `Hidden` field is a setting for editors and tools, not a fact for readers: it is checked on save but never renders (Magazedia's `Publication` type has one, `IssueNumbering`). An `en` label is required, and other cultures fall back to it. `Format` is `Text` (the default, nothing checked) or `Website`: one Markdown link to a full `http`/`https` URL whose text is the URL's host without a leading `www.` (`[bfi.org.uk](https://www.bfi.org.uk/sight-and-sound)`, `[dnd.wizards.com](https://dnd.wizards.com/)`), or a `{{YouTubeLink}}`. Magazedia's `Publication` `Website` field uses it. `IssueNumbering` is a word or words, then a space or ` #`, then an example number, such as `Issue 01` or `Issue #01`, whose digit count is the zero-padding (`Publication` `IssueNumbering`). The file itself is the reference for each type's fields and what goes in them.

The app refuses to start when a schema file is malformed, has an unknown or missing property, defines a type or field twice (ignoring case), lacks an `en` label, names an unknown `Format`, or claims a site another file already claims. A file naming a site that is not configured stops production and is skipped with a warning elsewhere. A site with no file renders every infobox with raw keys.

#### Rendering

- Schema fields render first, in schema order, with the page culture's label (or the English one). Other keys follow in the order written, labelled with the raw key. Fields the schema marks `Hidden` never render; an infobox with only hidden fields renders no list.
- `{{Infobox}}` with no type, a type the site does not define, or a render without a schema (such as a pipeline used outside `ArticleRenderer`) shows every fact in written order with raw keys.
- `{{PublicationIssueInfobox` is a legacy name for `{{Infobox PublicationIssue` and renders identically.
- A first word containing `=` is a fact, not a type: `{{Infobox Editor=Jane}}` is an untyped infobox. `{{InfoboxExtra` is not an infobox.
- Keys are matched case-insensitively. Repeated keys render as repeated rows.
- Values support `*italic*`, `**bold**`, combined emphasis, links (including reference links), and inline code through the article's normal Markdown pipeline. Labels remain plain text. Headings, lists, and other block layouts are not parsed inside values; raw HTML follows the article pipeline's disabled-HTML policy.
- Custom `{{Footnote ...}}` notes in values share numbering, the `{{Footnotes}}` list, and backlinks with the surrounding article, in rendered fact order. Standard `[^label]` notes also work with definitions elsewhere in the article and retain their separate Markdig footnote list. Citations in values join the article's `{{Citations}}` bibliography.
- Only outer `|#|` tokens separate infobox properties. Nested footnotes and citations may contain their own properties. Place literal `}}`, `{{`, or `|#|` inside a Markdown code span, or escape their punctuation with backslashes. Incomplete infoboxes remain visible as escaped source.

#### Warnings

Saving reports an unclosed infobox, a missing or undefined type, an unknown key, a repeated non-repeatable field and a value that breaks its field's `Format`. If a field appears inside another value, check for a missing `|#|`. A newline alone leaves both facts in the first field, including in citation exports. Sites without a schema file report only unclosed infoboxes. These [save warnings](#save-warnings) leave the saved text intact.

```markdown
{{Infobox PublicationIssue
CoverDate=*January* **1993**{{Footnote Released in **December 1992**.}} |#|
Editor=[Jane Smith](/jane-smith) |#|
Source=Archive{{Citation title=Archive Quarterly |#| year=1993}}
}}

{{Footnotes}}

{{Citations}}
```

### `CoverGrid`

Renders a responsive grid of publication issue covers and placeholders, one entry per line.

```markdown
{{CoverGrid
wired-issue-1
wired-issue-2 |#| Title=Issue 2
Title=Issue 3 |#| CoverImage=file:cover-of-wired-issue-3
Title=Issue 4
}}
```

- A slug at the start of a line points to an issue article on the current culture host. By default the tile uses that article's title and its first `CoverCarousel` cover.
- **Renamed issues.** A slug that no current article holds but that an article had before a rename resolves to that article, as the article page's redirect does. The tile keeps its caption and cover and links to the new address, so renaming an issue never breaks a grid. The stored slug is not rewritten; the next editor to touch the grid can replace it with the current one.
- `Title=` supplies a plain-text caption and overrides the article title in the grid when both are present.
- `CoverImage=` points directly to a file article, optionally using the `file:` prefix. An explicit cover takes precedence over the article's cover. If there is no issue article, a resolved cover links to its file article and uses its title when no caption was supplied.
- A tile whose cover cannot be resolved shows **Cover unavailable**. It links to the issue article if one exists. A title alone creates an unlinked placeholder, even if the grid contains no covers.
- **Shared publication name.** When a grid has at least two tiles and every caption starts with the same text before a spaced hyphen, such as `Intelligent Life - Autumn 2007` and `Intelligent Life - Winter 2007`, the visible captions drop that text and its hyphen: `Autumn 2007`, `Winter 2007`. Only the visible caption changes. Image `alt` and `title` keep the full title, and the stored text is unchanged. A single caption that differs, including a `Title=` caption, keeps every caption whole.
- **Appearance.** Each tile is the home page's matted cover card (`components/matted-covers.css`): a `<figure class="cover-item">` mat with the cover, or the placeholder, mounted whole in a `.cover-frame`, and its caption in a `<figcaption class="cover-inscription">` on the mat's bottom margin, at most two lines, with the parts of a ` - ` title joined by ` · `. A tile with a destination is wrapped in a link. Unlike the home page, there is no sliding label: the caption shows on every device.
- **Groups.** A line of the form `Group=Label`, alone on its line, starts a group. The tiles that follow belong to it until the next `Group=` line. Tiles before the first `Group=` line form an unlabeled group, and a group with no tiles is dropped. Each group renders as `<div class="cover-grid-group">`, with its label in `<p class="cover-grid-group-label">` above the group's own grid. Before this was added, a `Group=` line made no tile, so existing grids render as they did.
- **Folding.** A grid with more than 40 tiles (`CoverGridRenderer.FoldAfterTiles`) folds every group, or the whole grid as one unlabeled group when it has no `Group=` lines. A folded group shows a row and a half of covers in a `.cover-grid-peek` grid, the second row clipped and faded out so there is visibly more, then a native `<details>` whose `summary.button.show-more` reads "Show all N issues" and holds the whole group. Opening it hides the preview grid, so no cover shows twice, and hides the button: the group stays open, as an issue's pages do, with no "Show less". The preview grid holds up to sixteen tiles (`MaxPeekColumns` by `PeekRows`). Container queries in `article.css` hide all but the two rows that fit at the current width and set `--peek-columns`, from which the clip height (1.5 mats plus the gap) and the fade are computed; they also hide the button when the whole group fits on one row. Focusing a clipped cover lifts the clip. These follow the grid's 10rem minimum column and 1rem gap, up to eight columns (`MaxPeekColumns`) and two rows (`PeekRows`); change them together. Everything works without JavaScript.

```markdown
{{CoverGrid
Group=1950s
playboy-december-1953
playboy-january-1954
Group=1960s
playboy-january-1960
}}
```

Saving an issue checks for its link in the publication's grids. Saving a publication checks the current issues that link to it through their publication field. Warnings appear in the editor and the API response. They do not change either article. Old importer rows with `Image=file:... |#| Link=... |#| Caption=...` still link to the issue using its title and primary cover. Replace them with the current issue slug and remove `|~|` separators.

When publishing an issue, add its current slug to the publication's grid, or start a grid under `## Issues` if the publication has no suitable issue heading or grid. Give each significantly different former name its own grid under a `###` subheading. Once a grid passes 100 tiles, divide it into periods with `Group=` lines (magazine prompt, section 4). If the issue already has a title-only or cover-only entry, put the slug and `|#|` at the start of that entry. Check the rendered tile on the publication article, including when the issue has no cover. See the [CoverGrid authoring guide](https://en.magazedia.com/wiki:cover-grid) and [issue publishing workflow](prompts/magazedia-issue.md#update-the-publications-covergrid).

### `CoverCarousel`

Renders one or more wiki-hosted cover files without the publication facts shown by an infobox.

```markdown
{{CoverCarousel
CoverImage=file:wired-issue-1-cover |#| AltText=Front cover |#| Caption=Issue one
|~|
CoverImage=file:wired-issue-1-back |#| AltText=Back cover
}}
```

| Property | Required | Features |
| --- | --- | --- |
| `CoverImage` | Yes per item | File article slug; accepts `file:` prefix |
| `AltText` | No | Plain alt text; falls back to article title, then “Cover” |
| `Caption` | No | Plain-text caption rendered below the cover image (HTML-escaped) |

- `|~|` starts the next cover item; `|#|` separates properties within that item. A line break separates nothing: two covers on separate lines with no `|~|` between them are one item, which shows the first cover with the last caption and no arrows (a save warning).
- Property names are case-insensitive; unknown properties are ignored.
- An item without a non-empty `CoverImage` is skipped.
- If a property repeats within one item, the last recognized value wins.
- One resolved item renders a plain single-image aside without controls.
- Multiple items render a scroll-snap carousel with previous/next buttons and position dots.
- Each resolved cover links to its file article (`/file:slug`), with a zoom-in cursor on pointer devices. The link wraps only the image: the arrow and dot buttons are separate controls, and a swipe on a touch screen scrolls the carousel without following the link.
- An unresolved cover renders `missing-image.png` instead of dropping the item.

### `IssueNavigation`

Put one standalone line immediately before `{{Citations}}` on an issue article. After an External links list, start the directive at the left margin. For an older stub without a bibliography, place it at the end of the body before any end matter. The block supplies its own heading, “Continue in this series.”

```markdown
{{IssueNavigation Previous=cinefex-no-21-april-1985 |#| Next=cinefex-no-23-august-1985}}
```

- Use the bare article slug from the same site and language for each confirmed neighboring issue. Omit either property when its neighbor is unknown or has no article. An issue stub counts, including one with only an issue infobox. A publication article, file article, redirect page, or the issue itself cannot be a target.
- Follow the actual sequence. A verified continuation can cross a masthead rename, including across separate publication articles. A nearby date, issue number, or CoverGrid tile alone does not establish a neighbor.
- Each card uses the target's current full article title and primary `CoverCarousel` image. An issue with no available cover has a title-only link. Readers go to the issue article. An unclaimed former slug follows the renamed article to its current address. If another article claims the former slug, that current article takes precedence.
- A valid side still renders when the other side cannot be used. If both sides resolve to the same issue, only the previous card renders. A block with no usable side emits nothing. If several blocks are written, only the first one supplies links.
- Save warnings report syntax, placement, duplicate blocks or properties, and unusable targets. They appear in the editor after a save and in the API's `Warnings` array. A save leaves the neighboring articles' links and the publication's CoverGrid intact.

See the [issue authoring prompt](prompts/magazedia-issue.md#issue-navigation) and [wiki help](https://en.magazedia.com/wiki:issue-navigation).

### `IssuePages` and `IssueThumbnailsData`

Shows every page of an issue from one sprite sheet: the front cover on a mat of its own, the inside pages as facing pairs or three-panel fold-outs with a facing page, and the back cover on a mat of its own.

```markdown
{{IssuePages file:pages-of-gq-1998-03}}
```

The sheet comes from the PdfToSprite tool (`E:\Source\LoveRats\LoveRats.PdfToSprite`), which renders every page of a PDF 200 pixels high into one AVIF and writes the line that says where each page is:

```markdown
{{IssueThumbnailsData Hash=FD000DC4… |#| HeightPixels=200 |#| RowWidths=12690,12690,12690,12690 |#| Positions=141,282,…,12549,0,141,…}}
```

- **Setup.** Upload the AVIF as a File article and paste the tool's line into that File article's text. The line shows nothing on the file page. The issue article names the File article in `{{IssuePages}}`, with or without `file:`.
- **The layout line.** `Hash` is the PDF's SHA-256 (the same hash `{{DownloadsBox}}` takes). Every page is `HeightPixels` high; pages sit left to right in rows of the widths `RowWidths` lists, stacked top to bottom. `Positions` gives the left edge of every page after the first, in page order; `0` starts the next row. A page's width runs to the next page in its row, or to the end of the row.
- **Captions.** Lines after the File article caption mats, one per line: the page or facing pair, then `|#| Caption=…`. A caption replaces the mat's page label ("Front cover", "Pages 2–3"); the pages' `alt` text still names them. A number for either page of a spread captions that spread, so `2`, `3` and `2-3` name the same mat; a pair must be an even page and the next (`2-3`, `4-5`). Captions belong to the issue article, so each language writes its own while the File article and sprite are shared. Captions are plain text on one line, in the same capitals as page labels; one too long for its mat ends in an ellipsis, with its full text as the tooltip. At the largest page size a single-page mat fits about 17 characters and a spread about 33 (`IssuePagesSyntax.MaxCoverCaptionLength` and `MaxCaptionLength`).

```markdown
{{IssuePages file:pages-of-gq-1998-03
1 |#| Caption=Liam Neeson
2-3 |#| Caption=Ralph Lauren Purple Label
360 |#| Caption=Calvin Klein
}}
```

- **Pairing.** Pages pair in PDF order, so the first page is the front cover and the last the back cover. An odd inside page left over before the back cover gets a mat of its own. Spreads always put the lower page on the left, in right-to-left pages too.
- **Three-panel fold-outs.** Add ` |#| Foldouts=67-69,70-72` before the closing braces of the sheet's `{{IssueThumbnailsData}}`. List the three panels of each side in PDF order. An odd start includes the preceding facing page (66–69, opens right). An even start includes the following facing page (70–73, opens left). When an even range is immediately followed by an odd range (such as `70-72,73-75`, in either order), they share one six-page mat closed on its two-page center spread (`72–73`) with independent left and right pull-out tabs. Each mat needs unshared inside pages. Caption the mat once using one page number, such as `66 |#| Caption=Centerfold` or `70 |#| Caption=Centerfold`. The range names PDF positions, counting the front cover as 1. Omit the property for ordinary sheets. List one side alone when appropriate. Invalid ranges, overlapping mats and repeated properties for fold-outs invalidate the sheet and produce a save warning. Recheck the ranges after regenerating the sheet.
- **Interaction.** `article-view.js` enables the edge button on each four-page mat, and separate left/right edge buttons on each six-page mat. Clicking a button (or pressing Enter or Space) reverses its chevrons and toggles that fold. On a four-page mat, the right flap moves over the base while the left flap pulls out underneath the stationary base. On a six-page mat, both outer pairs pull out independently from behind the center spread. The mat widens until it fills the gallery, then the thumbnails scale to fit. Adjacent mats can wrap. Reduced motion skips the animation. Without script and in print all panels appear together. No full-page images are loaded.
- **Rendering.** `IssuePagesExtension.EnrichAsync` finds the current File article, reads its line and the current image, and refuses a sheet whose size differs from what the line describes, rather than showing every page shifted. Each page is a `div.issue-page` window holding the whole sheet in an `<img>` (lazy-loaded, `alt` "Front cover", "Page N" or "Back cover"), moved so the page fills the window. The original upload is used, not a display-size copy. The renderer writes whole pixel numbers only (`--sheet-w`, `--rows` and `--h` on `div.issue-pages`; `--x`, `--w` and `--row` on each page), and `components/issue-pages.css` does the arithmetic. Mats are `figure.issue-page-mat` with the matted covers' colour and shadow and a caption on the bottom margin; a spread is `div.issue-page-spread`, whose `::after` draws the fold.
- **Width.** `div.issue-pages` is as wide as the header (`--content-max-width`, or the screen less its gutters), centred on the text column, and clears floats.
- **Folding.** Every mat is written once, in one wrapping `div.issue-pages-row`. An issue on more than ten mats (`IssuePagesRenderer.FoldAfterMats`) ends in an empty native `<details>`, used only for its open state, whose `summary.button.show-more` reads "Show all N pages". While it is closed the row is clipped to a row and a half of mats, the half row fading out, with the button just below it. The fade moves below any open mat that wraps. Clipped buttons stay out of the tab order. Opening the disclosure removes the clip and hides the button for good. Print shows every mat.
- **Failures.** A missing File article, a missing or unreadable line, or a size mismatch shows nothing to readers; the reason is written into the page as an HTML comment, `<!-- IssuePages: … -->`. An unreadable `{{IssueThumbnailsData}}` line, and `{{IssuePages}}` with no file, are save warnings. Caption lines that cannot be read are save warnings and are ignored; a caption whose page is past the end of the issue, whose pair is not one mat (such as `4-5` when page 5 is the back cover), or whose mat an earlier line already captions (such as `2` then `3`) depends on the sprite, so it is left out with a note in the same HTML comment.

### `Timeline`

Renders chronological milestones as an ordered vertical timeline.

```markdown
{{Timeline
Title=Launch |#| Date=1985 |#| Description=The magazine was launched by **Example Press**.
|~|
Title=Acquisition |#| Date=October 1998 |#| Description=The title was acquired by [Example Group](https://example.com).
}}
```

| Canonical property | Required | Aliases | Features |
| --- | --- | --- | --- |
| `Title` | Yes per item | `Heading`, `Header`, `Name` | Event heading; `*italic*` and `**bold**` only |
| `Date` | No | `Time`, `Period`, `Year` | Plain-text date or timeframe |
| `Description` | No | `Body`, `Content`, `Text`, `Desc` | Markdown narrative |

- `|~|` starts the next milestone; `|#|` separates properties within that milestone. A line break separates nothing: milestones on separate lines with no `|~|` between them are one, which shows only the last (a save warning).
- Property names and aliases are case-insensitive; unknown properties are ignored.
- A milestone without a non-empty title is skipped.
- If an equivalent property repeats, the last non-empty value wins.
- Titles are HTML-encoded, then `*italic*` and `**bold**` spans become `<em>` and `<strong>` (use italics for publication names, such as `Title=Renamed *Example Monthly*`); other Markdown in a title stays literal. Dates are plain HTML-encoded text.
- Descriptions support automatic links (except bare `www.` text, which stays plain), `{{YouTubeLink}}`, extra emphasis, and pipe tables. Raw HTML is disabled.
- A nested directive's own `|#|` and `}}` do not split the milestone or end the timeline.

## Save warnings

Saving an article never fails because of these checks, but `ArticleSaveWarnings` reports, with line numbers:

- on an issue article (an ordinary article whose `{{Eyebrow}}` ends in `ISSUE`, in any case and with any spaces, hyphens or underscores; a cover File article carries the same Eyebrow but gets none of the issue-article checks), a title that breaks the issue-title convention `Publication - № N - Vol. X Issue Y - Date`: no ` - ` after the publication, parentheses or commas in the designation, en or em dashes, `No.`/`Nr.`/`#` instead of `№`, a volume not written `Vol. 3`, leading zeros, abbreviated months, month-first dates, two-digit years, two months or seasons joined by a hyphen instead of a slash, or a bare `Issue N` that should be `№ N` (no line number: the title is not part of the text). `scripts/issue_titles.py` builds a compliant title, slug and display title;
- on an issue article, an infobox `Issue` field that differs from the title's numbering parts (those starting `№`, `Vol.` or `Issue`, or in the publication's `IssueNumbering` form, joined with ` - `), such as `Issue 35` under a title ending `№ 35`; a date-only designation is not compared;
- Markdown emphasis in the display title (`*Milk*`, `**Milk**`, `_Milk_`), which is plain text and would show the markers; logo-token fallbacks such as `[[Wallpaper*|#|wallpaper-logo]]` and a lone marker that belongs to a name are not reported (no line number: the display title is not part of the text);
- on an issue article, a display title that omits its publication's heading name or edition. Logo tokens contribute their fallback text, and runs of whitespace count as one space. A display title that starts with the text of the infobox `Publication` link, without its emphasis markers, also passes, so an issue published under a significant former name can start with that name (`Publication=[*Intelligent Life*](/1843)`). An empty display title uses the article title and skips this check;
- infobox problems (see [Infobox warnings](#warnings));
- a Markdown heading directly above `{{Citations}}`, `{{IssueContents}}` or `{{IssueCredits}}`, each of which prints its own heading (such as `## References` above `{{Citations}}`);
- on an issue article, `{{IssueContents}}` after the first section heading instead of at the end of the lead, and `{{IssueCredits}}` with no paragraph after it (its own `{{Citation}}` or `{{Source}}` may come first), where the box floats beside nothing;
- on an issue article, a `{{DownloadsBox}}`, `{{CoverCarousel}}` or infobox before the lead's first paragraph (only the top lines, such as `{{ShortDescription}}` and `{{Eyebrow}}`, belong above it), and an issue article with no `{{Citation}}` or `{{Source}}` at all;
- a `{{CoverCarousel}}` property other than `CoverImage`, `AltText` or `Caption` (such as `Cover=`), which the carousel ignores;
- a `{{CoverCarousel}}` cover with no `AltText`, or a cover slug that does not resolve to a current image on a File article in the same site and language;
- a `{{CoverCarousel}}` or `{{Timeline}}` item holding more than one cover (`CoverImage=`) or event title (`Title=` or an alias), because no `|~|` separates them, and a separator-like token other than `|~|` and `|#|` (such as `|@|`) in either block, which the parsers read as text;
- an `{{IssuePages}}` with no File article; an `{{IssuePages}}` caption line that is ignored (not a page number or facing pair, no `Caption=`, another property, or a page an earlier line already captions); a caption longer than its mat has room for; and an `{{IssueThumbnailsData}}` line that cannot be used (a missing or non-numeric property, more or fewer rows than `RowWidths` lists, or a position not to the right of the page before it);
- an `{{IssueContents}}` or `{{IssueCredits}}` box that cannot be read and so shows its raw source instead of the listing (a `|~|` before the first item or two in a row, a part with no `Key=` or an empty value, a repeated or unknown property, an entry with no `Title` or `Name`, an empty group, or no closing `}}`);
- an `{{IssueNavigation}}` with malformed syntax, a repeated block or property, unsuitable placement or page type, or an unresolved, non-issue, self, or duplicate target;
- an `{{Eyebrow}}` with a value it does not recognise, which shows no label, listing the valid values; a recognised value written in another form than its canonical name (`MAGAZINE ISSUE` for `MAGAZINEISSUE`); and, on an ordinary article, an `{{Infobox PublicationIssue}}` with no issue Eyebrow (no line number);
- `{{CategoryMembers}}` problems ([category pages](doc/category-members.md#save-warnings)): the old `{{CategoryArticles}}` name, an option other than `SkipLinked`, the marker inside a sentence (each shows as text), more than one list on a page, the marker on a page that is not a category page, and a category page whose category has members but which lists none of them (no line number);
- MediaWiki markup, which this site does not render, so it shows as text: `[[Title|slug]]` and `[[Title]]` links (logo tokens such as `[[Fallback|#|file-slug]]` are not links), `== Heading ==` headings, and `''italic''` or `'''bold'''` apostrophe emphasis, each with the Markdown to write instead;
- a `{{Hatnote}}` written after the lead or other article content, where it no longer sits at the top;
- `{{Image}}` directives with unknown properties, unsupported `Layout`/`Size`/`Frame`/`CaptionPosition`/`Link` values, `Size` combined with `full`/`breakout`/`max`, or `CaptionPosition=top` without `Caption`;
- a `{{PullQuote}}` with nothing in bold, to check rather than always fix (a quote with no standout phrase may stay unbolded);
- a `{{PullQuote}}` with fewer than four prose paragraphs since the previous one (headings, tables and paragraphs made only of directives do not count);
- a `{{PullQuote}}` whose words do not appear in the article's own text (case, punctuation, emphasis and directives such as citations are ignored);
- catalogue numbers written into the text: `ISSN`, `ISBN`, `USPS`, `LCCN` or `OCLC` followed by its number, or `Company No.` with one (infobox keys such as `ISSN=` do not count);
- email addresses, which articles include only when the address itself is notable;
- YouTube addresses and raw channel IDs written into the text, which belong in `{{YouTubeLink}}` (or a citation's `url=`);
- `{{YouTubeLink}}` and `{{InstagramLink}}` directives that do not validate, with the reason.

Fenced code, code spans and the payloads of `{{Citation}}`, `{{Source}}`, `{{YouTube}}` and `{{Instagram}}` are not checked for addresses. The API returns the messages in `Warnings` on a successful POST or PUT (`{"Message": "...", "Warnings": [...]}`). The web editor shows them once, on the saved article, to the person who saved it.

## Link processing

Bare `www.` text stays plain text in articles and timeline descriptions (`BareWwwTextExtension`). Articles name old websites exactly as printed, and many of those domains are dead or now belong to someone else. To link one, write an explicit link, usually to an archive copy: `[www.example.com](https://web.archive.org/web/2001/http://www.example.com/)`. Bare `http://` and `https://` URLs and `<…>` autolinks still link. The user-content pipeline (discussions, messages, notes) still links bare `www.` text.

`ApprovedNoFollowLinksExtension` post-processes ordinary Markdown links and automatic links:

- Relative links are unchanged.
- Images are ignored.
- Every `http://`, `https://`, or protocol-relative external link receives `rel="noopener"`.
- External links whose host is not a trusted link domain (or a subdomain of one) receive `rel="nofollow noopener"`. Trusted domains are proposed by members and confirmed by administrators at `/wiki:trusted-domains`; see [roles and trusted link domains](doc/roles-and-trusted-domains.md).
- Citation URLs apply the same approved-domain decision in their dedicated renderer.

## Built-in Markdig features in full articles

The full pipeline starts with CommonMark and calls Markdig 0.42.0 `UseAdvancedExtensions()`. The built-in `MediaLinkExtension` is then removed, leaving the features below.

### Alert blocks

GitHub-style alert types are `NOTE`, `TIP`, `IMPORTANT`, `WARNING`, and `CAUTION`. The alert marker must be the first content in a block quote and be followed by a new line.

```markdown
> [!NOTE]
> This issue used two different cover treatments.
```

### Abbreviations

An abbreviation definition is removed from the rendered location. Whole matching labels elsewhere become `<abbr>` elements. Labels may contain spaces and Unicode.

```markdown
*[ISSN]: International Standard Serial Number

The ISSN identifies the serial publication.
```

### Heading auto-identifiers

Headings receive Unicode-preserving generated IDs (`AutoIdentifierOptions.None`), retaining native-script letters and marks across languages rather than collapsing non-Latin headings to `section`. Duplicate IDs gain `-1`, `-2`, and so on. On full article views (`ArticleRenderer` with `IncludeHeadingAnchors: true`), top-level `h2` headings and generated `Footnotes`/`Citations` headings also emit a trailing `a.heading-anchor` link. A heading can be referenced by its exact text.

```markdown
## Publication history

[Return to publication history][Publication history]
```

### Built-in citations

Double straight quotation marks create a semantic `<cite>` inline. This is separate from WikiWikiWorld's `{{Citation ...}}` bibliography.

```markdown
This account first appeared in ""Magazine Histories"".
```

### Custom containers

Three or more colons create a `<div>`. Text following the opening colons becomes its class. Matching longer fences are supported, as are nested Markdown blocks and generic attributes.

```markdown
:::sidebar {#collectors-note data-kind=archive}
This content renders inside a `sidebar` container.
:::
```

Two colons create an inline `<span>` container:

```markdown
This is ::specially styled::{.highlight} text.
```

### Definition lists

One or more terms may have one or more definitions. A definition begins with `:` and enough following indentation to reach four columns.

```markdown
Frequency
:   Monthly

Publisher
:   Example Press
```

Definitions can contain paragraphs, lists, quotes, and code blocks when indented beneath the definition.

### Extra emphasis

| Syntax | Result |
| --- | --- |
| `~~deleted~~` | Strikethrough (`<del>`) |
| `~2~` | Subscript (`<sub>`) |
| `^10^` | Superscript (`<sup>`) |
| `++inserted++` | Inserted text (`<ins>`) |
| `==marked==` | Highlighted text (`<mark>`) |

```markdown
The ~~weekly~~ ==monthly== title contains H~2~O in issue 2^10^.
```

### Figures

Three or more carets create a figure fence. Text following the closing fence is parsed as the caption.

```markdown
^^^
![Cover](cover.jpg)
^^^ Original launch cover
```

### Footers

Lines beginning with `^^` form a footer block.

```markdown
^^ Research compiled from the publisher archive.
^^ Last checked in 2026.
```

### Built-in footnotes

Markdig's labeled footnotes work independently of `{{Footnote ...}}` and do not require a `{{Footnotes}}` marker.

```markdown
This statement has a footnote.[^archive]

[^archive]: Publisher archive, box 12.
```

- A label may be referenced more than once.
- Definitions may contain multiple indented Markdown blocks.
- Markdig automatically appends the collected built-in footnote list.

### Grid tables

In articles, every table (grid or pipe) renders inside `<div class="table-scroll" role="region" tabindex="0" aria-label="Table">` (`TableScrollExtension`), which scrolls sideways when the table is wider than the column, as on phones. Cells keep a minimum width of 6.5em, so many-column tables scroll instead of wrapping to a word per line. The table element itself is unchanged.

Grid tables support multi-line cells, column spans, headers, and alignment.

```markdown
+------------+----------+
| Field      | Value    |
+============+==========+
| Frequency  | Monthly  |
+------------+----------+
| Notes span both cells |
+------------+----------+
```

- The first separator establishes column boundaries.
- `=` separators create the header boundary.
- Colons on separator segments control left, center, or right alignment.
- Omitting an internal `|` allows a cell to span columns.

### Mathematics

Inline mathematics uses one or two dollar signs. A display block uses `$$` fences on their own lines.

```markdown
The ratio is $x / y$.

$$
x = \frac{a + b}{2}
$$
```

Markdig emits MathJax-compatible wrappers. The application currently does not load a MathJax or KaTeX client library, so this extension provides markup hooks rather than guaranteed typesetting.

### Pipe tables

Pipe tables support a header row, body rows, inline Markdown, and per-column alignment.

```markdown
| Issue | Month | Price |
| :--- | :---: | ---: |
| 1 | January | $4.95 |
| 2 | February | $4.95 |
```

- A colon on the left aligns left, on both sides centers, and on the right aligns right.
- Starting and ending pipes are optional.
- Every table source row must contain a pipe.

### Extended lists

In addition to CommonMark numeric lists, ordered lists may use lowercase or uppercase alphabetic and Roman-numeral markers. Restarted lists preserve their starting value.

```markdown
a. First appendix
b. Second appendix

iv. Fourth item
v. Fifth item
```

### Task lists

`[ ]`, `[x]`, or `[X]` at the start of an ordered or unordered list item produces a disabled checkbox.

```markdown
- [x] Cover scanned
- [ ] Contents indexed
```

### Diagrams

Fenced code blocks labeled `mermaid` or `nomnoml` emit diagram-specific containers.

````markdown
```mermaid
graph TD;
    Launch-->Acquisition;
```
````

````markdown
```nomnoml
[Publisher]->[Magazine]
```
````

The application currently does not load Mermaid or nomnoml client libraries, so these extensions provide markup hooks rather than guaranteed rendered diagrams.

### Automatic links

Plain text beginning with `http://`, `https://`, `ftp://`, `mailto:` or `tel:` is linked automatically when it appears at a valid word boundary. In articles, bare `www.` text is not linked; see [Link processing](#link-processing).

```markdown
Visit https://example.com or email mailto:archive@example.com.
```

The full article link post-processor then applies the approved-domain `rel` policy.

### Generic attributes

Attributes can attach to a preceding inline element, the current block, or the next block when placed alone on the preceding line.

| Attribute syntax | Result |
| --- | --- |
| `#identifier` | `id="identifier"` |
| `.class-name` | Adds a CSS class |
| `name=value` | Adds an allowed attribute |
| `name="value with spaces"` | Adds an allowed quoted attribute value |
| `boolean-name` | Adds an allowed empty-valued attribute |

````markdown
## Archive holdings {#holdings .catalog-section}

[Publisher archive](https://example.com){.external data-kind=primary-source}

{#scan-code .wide}
```text
Box 12, folder 4
```
````

Generic attributes are the last built-in parser registered so they can decorate output from other compatible Markdig extensions.

Authored properties are limited to `id`, `class`, `title`, `lang`, `dir`, `role`, `data-kind`, `width`, `height`, `colspan`, `rowspan`, `scope`, `align`, `start`, `reversed`, and `aria-*`. IDs and classes also retain Markdig's dedicated storage. Other properties are removed, including native `on*` handlers, `style`, URL overrides (`href`/`src`), `srcdoc`, `target`, authored `rel`, and executable framework attributes. The trusted external-link policy then supplies `rel` where needed. These restrictions apply during rendering; stored Markdown is unchanged. See [verification and deployment](doc/markdown-rendering-security.md).

## User-content Markdown

Talk, private messages and notes share the cached `GetUserContentPipeline()` pipeline. Private messages and notes use `IMarkdownPipelineFactory.RenderUserContentMarkdown`, which returns an empty string for null or whitespace-only input. The pipeline omits every custom `{{...}}` directive and most advanced article extensions, and supports:

- CommonMark paragraphs, headings, emphasis, strong emphasis, block quotes, code, links, images, and ordered/unordered lists.
- Automatic links for `http://`, `https://`, `ftp://`, `mailto:`, `tel:`, and `www.` text.
- Extra emphasis: strikethrough, subscript, superscript, inserted text, and marked text.
- Alphabetic and Roman-numeral ordered lists.
- Pipe tables.
- Soft line breaks rendered as `<br />` for chat-style formatting.
- Raw HTML displayed as text.

```markdown
This line
breaks here in a talk post.

- [This custom directive remains text: {{Stub}}](https://example.com)
```

Task lists, custom directives, automatic heading IDs, generic attributes, diagrams, mathematics, grid tables, alerts, and the other full-article-only features are not enabled in the user-content pipeline.

### Talk mentions

In a topic body or reply, `@username` links to a matching contributor's profile. [TalkMentions](src/WikiWikiWorld.Web/Services/TalkMentions.cs) resolves complete names case-insensitively in ordinary Markdown text. It skips quoted blocks, code, links, images, email addresses and escaped at signs. Previews and published posts use the same rules. Topic titles, articles, private messages and notes do not interpret mentions.

Only a new post can send a [mention notification](doc/notifications-plan.md#2-add-public-mentions). Previewing a draft and rendering older posts never send alerts.

## Deliberately unavailable authoring paths

- Raw HTML is disabled in articles and talk posts.
- Markdig's media-link syntax is disabled. An image-style YouTube link such as `![Video](https://youtube.com/watch?v=...)` remains an ordinary image rather than producing an iframe.
- Emoji, SmartyPants typography, Bootstrap classes, and the advanced pipeline's soft-line-as-hard-line-break option are not enabled for articles.
- YouTube playlists, channel embeds, and arbitrary iframe providers are not supported by the custom YouTube directive.
- Instagram profiles, stories and highlights cannot be embedded; only posts, reels and videos through `{{Instagram}}`.
