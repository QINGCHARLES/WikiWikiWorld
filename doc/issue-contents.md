# Issue contents

`{{IssueContents ...}}` displays a manually transcribed publication issue table of contents. It does not generate contents from page headings, query a database, or link entries anywhere. All sections remain visible without JavaScript.

## Example

```markdown
{{IssueContents
Group=Features |#| Featured=true
|~| Title=Wild at Heart |#| Description=The Trinity in the fall collections |#| Credit=Photographs by Steven Meisel
|~| Title=American Anthem |#| Description=Seventh Avenue's new guard |#| Credit=Photographs by Peter Lindbergh
|~| Title=The Shape of Things to Come |#| Description=A 24-page report on the season ahead |#| Credit=Photographs by Herb Ritts
|~| Group=Fashion & Beauty
|~| Title=Grunge & Glory |#| Credit=Styling by Carlyne Cerf de Dudzeele
|~| Title=Bare Essentials |#| Description=The new face, with François Nars
|~| Title=The Coat Question |#| Description=Outerwear for the decade
|~| Group=Regular Features
|~| Title=Letter from the Editor |#| Credit=Anna Wintour
|~| Title=Vogue's View |#| Description=The month in fashion
|~| Title=People Are Talking About |#| Description=Names, faces & openings
|~| Title=Last Look |#| Description=The back page
}}
```

This illustrates the supplied design; verify wording and attribution against the actual issue before publishing.

## Authoring contract

Place the directive on its own line in article Markdown. Single-line and multiline blocks work. Line breaks are whitespace; `|~|` separates items and `|#|` separates properties within an item.

Start a section with a separate `Group=Section title` item. Entries belong to that section until the next group. Add `Featured=true` to a group to span the full available width; regular groups flow into columns where space allows. Any group can be featured. Multiple featured groups and repeated group names are allowed. Source order is preserved, so put featured sections first when they should appear first. Groups must contain at least one entry. A group also accepts `Translation=`, the section name in the article's language, shown under the printed name.

| Entry property | Meaning |
| --- | --- |
| `Title` | Required title as printed. |
| `Kind` | Optional genre or department tag printed with the entry, such as `fiction` or `interview`. Shown as a small label above the title (`p.issue-contents-kind`), with the page figure moved down to stay level with the title. |
| `Description` | Optional descriptive text or subtitle. |
| `Credit` | Optional attribution, including its wording, such as `Photographs by Jane Doe`. |
| `Pages` | Optional printed page number or range, such as `42`, `120–143`, `iv`, or `12, 46–48`. Displayed with a `p.` prefix. Use printed pagination, not the PDF viewer's page index. |
| `Translation` | Optional translation of the whole entry (kind, title, description and credit) into the article's language, for a listing printed in another language. Shown on its own line after the printed text, which stays exactly as printed. |

Only `Title` is required for an entry. For an issue without sections, use:

```markdown
{{IssueContents Title=Editor's Letter |#| Pages=3 |~| Title=Feature Story}}
```

Entries before the first explicit group form an unnamed full-width list. No group name is invented. The block heading is “In This Issue”.

For a listing in another language, keep every printed value as printed and add `Translation`:

```markdown
{{IssueContents
Group=ВО ФОКУСОТ |#| Translation=In focus
|~| Title=ИНТЕРВЈУ |#| Description=ГОРАН ПАНДЕВ |#| Translation=Interview: Goran Pandev |#| Pages=42
|~| Title=ВИНО |#| Description=колумна |#| Credit=Мишко Аниќ |#| Translation=Wine: column, Miško Anić |#| Pages=38
|~| Title=PLAYBOY PROMO |#| Pages=21
}}
```

Entries already in the article's language need no translation.

All field values are plain text. HTML is escaped, and Markdown formatting, images, and links are not interpreted. Commas, ampersands, and equals signs are preserved. Omit unknown optional properties entirely rather than writing empty values.

The directive name is case-sensitive; property names and Boolean values are case-insensitive. Unknown properties, duplicate properties within an item, missing titles, empty values, invalid Boolean values, and empty groups make the entire block invalid. Invalid source is shown in an error block so entries are not silently discarded. An unclosed block retains the remainder of the article until a closing `}}` is encountered.

The delimiters `|#|`, `|~|`, `{{`, and `}}` are reserved and cannot occur inside values. Nested directives are unsupported. Group headers accept only `Group`, `Featured` and `Translation`; entry items accept only the six properties above.

## Suggested LLM transcription prompt

> Transcribe the magazine's table of contents into one `{{IssueContents ...}}` block using the authoring contract above. Preserve the printed titles, section names, genre or department tags, ordering, descriptions, credits, and page labels. Use `Group=` items for sections and separate entries with `|~|`. Separate properties with `|#|`. Every entry needs `Title`; `Kind`, `Description`, `Credit`, `Pages`, and `Translation` are optional. Put a genre or department tag printed with one entry, such as `fiction`, in `Kind`. If the listing is not in English, add `Translation=` to each section and entry that needs it: an English rendering of the whole printed entry, with names romanized, leaving the printed values unchanged. Mark the main feature section `Featured=true` when clearly identifiable; otherwise omit that flag. Do not invent sections, attribution, page numbers, summaries, or links. Omit unknown optional fields. If a title or section is unreadable, report the uncertainty outside the block for human review rather than guessing. Use plain text without HTML or Markdown links, and close the block with `}}`.

## Implementation and verification

The article pipeline registers `IssueContentsExtension`; talk posts do not. Styling lives in `wwwroot/css/components/issue-contents.css` and is registered in `SiteStylesheetCatalog`, including the normal per-site override support. Layout uses intrinsic CSS Grid with no width breakpoints, reordering, animation, or script dependency.

Run `dotnet test tests/WikiWikiWorld.Web.Tests -c Release --filter FullyQualifiedName~IssueContents` for parsing, field preservation, malformed source, HTML escaping, and pipeline boundaries. Translations render as `p.issue-contents-translation` after an entry's printed lines and as a `span.issue-contents-translation` inside a section's `h3`. Citations written in a paragraph directly after the block render inside it as a darker "Sources" strip at the foot of the panel (see [the sources footer](../MARKDIG_EXTENSIONS.md#sources-footer)). Check wide and narrow layouts in Chromium, including long titles and page labels.
