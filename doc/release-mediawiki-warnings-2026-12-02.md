# Save warnings for MediaWiki markup and issue-article rules — release 2026-12-02

Deployed commit `da9cf636840a` at 4:13 p.m. CST on 2026-12-02 (`2026-12-02T22:13Z`), then the fix `a65cbe6f6cbf` at 4:21 p.m. CST (`22:21Z`), each built from a clean worktree of its commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Problem:** MaggieTheBot fixes whatever the API warns about, so the rules it broke on 2 December were the ones nothing checked. From about 19:40 UTC every new issue article used `[[Title|slug]]` links (in the infobox's `Publication=` too), `== Heading ==` headings and covers with no `AltText`, all of which the page showed as raw text. Earlier in the day it had put boxes above the lead, left out citations, and written the infobox `Issue` in a different form from the title ([audit](maggie-repair-2026-12-02.md)).
- **New save warnings** (`ArticleSaveWarnings`, `CoverCarouselExtension.FindProblems`), with line numbers where the problem is in the text:
  - MediaWiki links (`[[Title|slug]]`, `[[Title]]`; logo tokens `[[Fallback|#|file]]` are not links), headings (`== Heading ==`) and apostrophe emphasis (`''italic''`, `'''bold'''`), each naming the Markdown to write;
  - a `{{CoverCarousel}}` cover with no `AltText`;
  - on an issue article, a DownloadsBox, CoverCarousel or infobox above the lead's first paragraph, and no `{{Citation}}` or `{{Source}}` at all;
  - on an issue article, an infobox `Issue` that differs from the title's numbering parts (`Issue 35` under a title ending `№ 35`).
- **Prompts:** common prompt 23 says outright that the site renders no MediaWiki markup, and final check 3 checks for it. Pushing it makes `wiki_api.py` refuse the bot's next article save until it rereads the prompts.
- **Fix (`a65cbe6`):** a cover File article carries its issue's Eyebrow, so the first image warned that cover uploads had no citations (found on the first production saves, 8 minutes after it went live; the bot saved nothing in that time). The issue checks now run only for ordinary articles, which also stops the older issue-title check flagging the prompt's "(Alternate №2)" cover titles.
- Production ran `release-20261202T185018Z-47c4e861e235` (touch action sizes).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release (fix) | `release-20261202T222007Z-a65cbe6f6cbf` (also `latest`) | `sha256:e53baa91a984b8258ec13aa5b71295c59cc4b7e39ba02691527ae722d1060ad7` |
| First image (`da9cf636840a`), replaced 8 minutes later | `release-20261202T221221Z-da9cf636840a` | `sha256:896e05bb3df67f13ab592dfc88319742c90f38fe23622f96b569c48909cb33b7` |
| Previous production image (`47c4e861e235`, touch action sizes) | `rollback-before-release-20261202T221221Z-da9cf636840a` (pinned on host and in GHCR) | `sha256:fde0ab290220186058a92b386a89d12ca9364fc94f63388214e70d0811b7be99` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in, then removed).
- The warnings were run over every current English article on production (read-only export, 22:05 UTC). MediaWiki links fired on 78 of the bot's articles created since 19:25 UTC and on no article by anyone else; MediaWiki headings and emphasis fired only on those articles and on the old `look-in` page, which really has that markup. Missing `AltText` fired on 78 of the bot's new articles and 67 older ones; the older articles, mostly written before the rule, see the other new issue warnings only when someone next saves them.
- On development, saving a copy of the bot's `magnes-20-january-2011` (with its CoverCarousel moved above the lead, citations removed and `Issue=Issue 5` under a `№ 5` title) returned all seven new warnings through the API. The test article was deleted. After the fix, a throwaway cover File with an issue Eyebrow, an "(Alternate №2)" title and a MediaWiki link got only the MediaWiki warning; it was deleted too.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `47c4e86` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. `en.magazedia.com`, `magazedia.com`, `/magnes` and `/magnes-20-january-2011` answered 200.
- `python scripts/check_wiki_docs.py prod`: 23 pages current.
- The fix passed the same tests in its own worktree; after it went live the container showed `restarts=0` with no error log entries, and `/look-in` and `/playboy-argentina-no-84-december-2012` answered 200.
- GHCR `latest` promoted to the fix's digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T221221Z-da9cf636840a'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:fde0ab290220186058a92b386a89d12ca9364fc94f63388214e70d0811b7be99
```

No content depends on this release; the warnings never block a save.
