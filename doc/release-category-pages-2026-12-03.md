# Category pages — release 2026-12-03

Deployed commit `f512358d7f9d` at 12:46 a.m. CST on 2026-12-03 (`2026-12-03T06:46Z`), built from a clean worktree of that commit, with the owner's approval ("Deploy and push"). The release requires no schema change. **Content depends on it:** two category pages were switched to the new marker right after the deploy (see Rollback).

- **Change** (commits `3a60251`, `975755e`, `f512358`; see [category pages](category-members.md) and the Status section of the [categories plan](categories-plan.md)):
  - `{{CategoryArticles}}` is renamed `{{CategoryMembers}}`. A category page is an ordinary Category article; the marker lists the members found by the page's own slug.
  - `{{CategoryMembers SkipLinked}}` lists only the members the page does not link anywhere, with no heading of its own, so editors can hand-list members in sections and let the marker list the rest.
  - A category with members but no written page shows an automatic page, titled with the label its members use, with a "Write this page" link that opens the editor prefilled. Automatic pages are `noindex` until written. Categories with no members stay 404, which includes 43 of the 46 home page pills.
  - The editor shows a category page's slug as fixed. Before this release the slug field's pattern rejected `category:`, so category pages could not be saved from the web editor.
  - New save warnings: the old marker name, an unknown option, the marker inside a sentence, two lists on a page, the marker on a page that is not a category page, and a category page with members that lists none of them.
- Production ran `release-20261203T033722Z-8ee40528f4d1`, the previous release from this session; nothing else had been committed since.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T064450Z-f512358d7f9d` (also `latest`) | `sha256:ce2c4790272c6ea8edacc57fb6437aee2afc8ce78ab70c7a438e305f3160d3b5` |
| Previous production image (`8ee40528f4d1`, Firehose footer link) | `rollback-before-release-20261203T064450Z-f512358d7f9d` (pinned on host and in GHCR) | `sha256:1c3777b28cea8ecadc4d5858dd10acd146a0f34f25f9d71ca18db37fd5e2706c` |

## Content changes after the deploy

All through MaggieTheBot with `scripts/wiki_api.py`:

- `category:fashion-magazines` and `category:publications-without-a-header-image` (English Magazedia; the only current pages anywhere that used the old marker): `{{CategoryArticles}}` replaced with `{{CategoryMembers}}`, nothing else changed. Revision reason "Rename the member list marker: {{CategoryArticles}} is now {{CategoryMembers}}".
- Help pages `wiki:categories` (new "Category Pages" section) and `wiki:formatting` (one index line) replaced with the text of `scripts/seed_wiki_docs.py`, after confirming each live page still matched the previous seed. Revision reason "Document category pages: {{CategoryMembers}}, SkipLinked and automatic pages".

## Verification

- All 504 .NET tests passed in the release worktree, and the localization check reported no missing or unused keys.
- On development: an automatic page (title from members' labels, `noindex`, no toolbar or authors, "Write this page"); creating a page through that link with hand-listed sections and `SkipLinked` (59 members became 57, including a link with `?x=1#top`, and no second heading); every new save warning through the API; a marker in indented code not warned about; paging; an empty category and an unwritten page's `?Revision=` both 404; editing an existing category page passes form validation; a `SkipLinked` page linking `/%20` returns 200. Test pages were deleted.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `8ee4052` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites answered 200.
- Live, after the content changes: `category:fashion-magazines` listed 144 of 144 members over two pages and `category:publications-without-a-header-image` 145 of 145, neither showing the old marker; `category:american-magazines` is an automatic, `noindex` page listing 179 of 179; `en.cinepedia.wiki/category:films` is an automatic page; `category:fashion-beauty` (a home pill with no members) is 404. `wiki:categories` shows the new section.
- Not verified: Japanese and Arabic category pages, because neither development nor production has a category outside English sites.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

Roll the image back first:

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T064450Z-f512358d7f9d'
```

The previous image does not know `{{CategoryMembers}}`, so the two category pages then show it as text and list nothing. Put the old marker back through the API: edit each page's text replacing `{{CategoryMembers}}` with `{{CategoryArticles}}` (the reverse of the change above). The help pages would describe features the rolled-back site lacks; restore their previous revisions from each page's history if needed.

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1c3777b28cea8ecadc4d5858dd10acd146a0f34f25f9d71ca18db37fd5e2706c
```
