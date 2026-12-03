# Topics, home pill filter and 404 page — release 2026-12-03

Deployed commit `3a174422f754` at 1:52 a.m. CST on 2026-12-03 (`2026-12-03T07:52Z`), built from a clean worktree of that
commit, at the owner's request before going to sleep: test the category plan on development, apply it to production,
move every article to the right categories, make the home pills filter the grid for JavaScript and no-JavaScript
readers, and give the 404 page a single Create button. The owner chose overnight to **replace** the old genre
categories with topics and approved deploying and pushing. No schema change.

- **Code** (`09cbb54`, `3a17442`):
  - The home pills link to `/?category=<slug>`. The server shows only that category's members in the cover grid
    (`noindex`; "Show more" keeps the filter), so it works without JavaScript. `js/home-grid.js` fetches the filtered
    page and swaps `#home-results` in place, marks the pill `aria-current`, updates the address and handles back and
    forward; a filter chosen from a link opens the collapsed pill list or scrolls the phone strip to the pill.
  - The 404 page is a heading, one sentence naming the missing address and one **Create this page** button (only for an
    address that could be an article). The big gradient "404", "Go Home" and "Go Back" are gone.
- **Content and writers** (`3478377`): every English Magazedia article moved onto the topic list (below);
  `prompts/magazedia-common.md` version 24 tells writers to use only topics; the `wiki:categories` help page gains a
  Topics section. The mapping, hand-chosen topics and scripts are in `scripts/topic_migration/` (see its README).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T075229Z-3a174422f754` (also `latest`) | `sha256:ba3dedf1d94d00773d95ef246cd3e34d1b8f590dc4e75d887224351fc576c430` |
| Previous production image (`f512358d7f9d`, category pages) | `rollback-before-release-20261203T075229Z-3a174422f754` (pinned on host and in GHCR) | `sha256:ce2c4790272c6ea8edacc57fb6437aee2afc8ce78ab70c7a438e305f3160d3b5` |

## Topic migration

- Production was copied read-only at 07:53Z and the plan computed from it (`scripts/topic_migration/apply.py`): 3,295 of 3,383 current articles to change (1,228 publications, 2,104 issues, 51 others). All 3,295 saved between about 07:54Z and 08:50Z, none failed.
- Each article was reread through the API just before saving, as MaggieTheBot, with a revision reason such as "Topics
  from the home page list: add Men's Interest, Fashion & Beauty; replaces Men's magazines, Fashion magazines".
- About 100 genre categories were replaced (Fashion magazines → Fashion & Beauty, Erotic magazines → Adult, …). Fact,
  group and maintenance categories were kept as written, one per line, after the topics.
- Left alone for the owner: *Lifestyle magazines* (214 members), *Magazines*, *Digital*, *Pop culture*, *Cultural*,
  *Entertainment*, *Enthusiast*, *City and regional*, *Online*, *Video* and *Fictional magazines*, which match no topic.
  Also left: one publication (*Sugar Ape*, a fictional magazine) and 30 issues whose publication could not be found.
- The 748 publications that had no genre category got topics chosen from their short descriptions (`manual.json`).
  These are judgment calls made overnight; change any on the article itself.

### Afternoon pass (owner's decisions)

The owner decided the open questions the same afternoon: remove the subject-like leftovers (*Lifestyle magazines*,
*Magazines*, *Pop culture*, *Cultural*, *Entertainment*, *Enthusiast*, *City and regional*; every member already had
topics) and keep *Digital*, *Online*, *Video* and *Fictional magazines* as facts; match the 30 issues to their
publications by hand (Sugar Ape: Humour & Satire, Film, TV & Radio); keep all 46 pills, since small topics only reflect
the titles ingested so far; trust the overnight picks. Tried on development first (four sample articles), then run on
a fresh read-only production copy: 354 of 3,795 articles changed, all saved, none failed. Besides the removals and the
31 hand-matched articles, this topped up about 100 issue stubs the bots had written during the day with the rest of
their publication's topics. Afterwards none of the seven removed categories had members on production.

## Verification

- Development first, on a copy of production from the 04:00Z backup: all 3,096 changes saved with no failures, a
  second run changed nothing, the old genre categories had no members left, *Esquire* showed Men's Interest, Fashion &
  Beauty and its founding-year categories, `/category:fashion-beauty` and `/category:adult` were automatic pages, and the
  pill filter worked with JavaScript (in place, Show more, back) and as plain links, on desktop and phone widths.
- All 504 .NET tests passed in the release worktree (with the untracked `appsettings.Development.json` copied in, which
  four tests need), and the localization check reported no missing or unused keys.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`) and production was on `f512358d7f9d`
  before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception
  log entries. The main sites answered 200; a missing page answered 404 with only "Create this page".
- Live, after the migration: the old genre categories (*Fashion magazines*, *Men's magazines*, *Erotic magazines*) have no members; Fashion & Beauty has 746 members, General Interest 658, Adult 129. `/?category=fashion-beauty` and `/?category=music` show 100 covers with Show more, Adult 73, True Crime and Paranormal & Esoteric one each, all `noindex`; `/category:music` is an automatic page. `wiki:categories` shows the Topics section. Container still `restarts=0` with no error log entries.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

Roll the image back first:

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T075229Z-3a174422f754'
```

The previous image links the pills to category pages, which still work for topics now that they have members. The topic
categories are ordinary categories, so the content needs no rollback for the old image to work. To undo the content
itself, each article's previous revision is in its history (every change has a "Topics from the home page list"
reason). Then point GHCR `latest` back:

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ce2c4790272c6ea8edacc57fb6437aee2afc8ce78ab70c7a438e305f3160d3b5
```
