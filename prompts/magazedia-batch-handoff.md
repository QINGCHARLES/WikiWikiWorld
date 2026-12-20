# Handing over a batch of drafted articles

Version 13, 20 December 2026. For an agent that writes Magazedia magazine articles but cannot publish them, such as Gemini working through `husni_magazines.json`. Write each article under the common and magazine prompts as usual (`prompts/README.md`); this file only says how to hand the drafts over. This is prompt metadata, not article text.

This handoff covers publication drafts. Issue navigation belongs on individual issue articles under the issue prompt.

## What to deliver

One JSON file per article, named `<Slug>.json`, all in one zip. Do not commit them, and do not edit `prompts/husni_magazines.json`: the person publishing removes each published title from it.

```json
{
  "Slug": "coffee-journal",
  "Title": "Coffee Journal",
  "DisplayTitle": "",
  "Type": "Article",
  "Prompts": "common=38,magazine=36",
  "RevisionReason": "Create Coffee Journal article",
  "HusniTitle": "Coffee Journal",
  "DomainsToPropose": ["example-official-site.com"],
  "Text": "{{ShortDescription …}}\n…\n{{Categories}}",
  "NotesForEditor": "…"
}
```

- `Slug`, `Title`, `Prompts` and `Text` are required. `DisplayTitle` only when it differs from the title (common rules, section 7).
- `Prompts`: the versions of `magazedia-common.md` and `magazedia-magazine.md` you followed, read from their headers. A draft declaring an older version than `main` is held unpublished.
- `HusniTitle`: the entry's `title` in `husni_magazines.json`, exactly as written there, even when the article is titled differently (a renamed magazine is titled by its final name, so *Coastal Home* is published as *Coastal Living*). This is how its entry is found and removed.
- `DomainsToPropose`: the official domains the article cites (common rules, section 11). They are proposed as trusted when the article is published.
- `NotesForEditor`: the Notes for the editor (common rules, section 12), as text.

## Cite the Husni entry

The guide is an eligible source without a URL (common rules, section 3, "Samir Husni's guide"). Whenever the article states anything its Husni entry gives, such as the magazine's existence, launch year, publisher or frequency, cite the entry with the edition year from `source_book` and the page from `book_page`:

```text
{{Citation author=Samir Husni |#| title=Samir Husni's Guide to New Consumer Magazines |#| year=1996 |#| pages=35}}
```

When nothing else turns up, write the stub from the entry alone rather than leaving facts uncited or citing an unrelated page, such as a publisher's homepage that does not name the magazine.

## What gets a draft held

`scripts/publish_unpublished_articles.py` publishes the batch. It holds, unpublished, any draft that:

- lacks a required field, or puts "(magazine)" in its title;
- declares prompt versions older than `main`;
- has no citations at all;
- cites a blocked host: the prohibited sites of common section 3, auction and marketplace listings (eBay and similar), social media, open blog platforms, forums, and enthusiasts' own index sites such as 99wspeedshop.com. The full list is `BlockedHostPattern` in the script;
- has a slug that already exists on Magazedia.

A held draft waits for a person to fix or discard it, so avoid these and the whole batch goes through in one run.

## Titles take no year

Title the article by the plain name, *Anvil* at `anvil`, even when other publications elsewhere shared it. Common rules, section 2, allow a parenthetical only to separate two Magazedia articles with the same name, so check the wiki first: add "(1995)" only when an article already holds the plain slug, and use `{{TitleSuffix …}}` to tell readers which one this is. The script retitles `Name (1995)` at `name-1995` to the plain name when that slug is free.

## Write the site's syntax, not MediaWiki's

The site shows MediaWiki markup as raw text (common rules, section 6). A batch of 50 came in with `[[Category:X]]`, `== Heading ==` and `'''''bold italic'''''` throughout, and infobox keys such as `Location`, `Headquarters`, `Founded` and `Category` that the Publication infobox does not have. The script now converts these before publishing, but write `{{Category X}}`, `## Heading`, `***bold italic***` and `*italic*`, use only the infobox fields the magazine prompt lists (`BasedIn`, `FirstIssue`, `FinalIssue` and so on), and end the citations with `{{Citations}}`, then `{{Stub}}` where it applies, then the categories.
