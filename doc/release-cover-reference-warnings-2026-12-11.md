# Cover reference warnings, December 11, 2026

Production started commit `e2c598cf2b80` at 12:48 p.m. CST (18:48:09 UTC). The release uses the existing database schema.

The web editor and article API now show a non-blocking warning when a `CoverCarousel` slug does not resolve to a current image on a File article in the same site and language. The warning identifies the reference and the carousel's line. This catches the address mismatch that caused 32 Fine Cooking specials to show placeholders.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261211T184323Z-e2c598cf2b80` and `latest` | `sha256:2fa2e6b9f548237a89cef8c6de8277372a82badab5d9478e4f316cded786e84b` |
| Previous release | `rollback-before-release-20261211T184323Z-e2c598cf2b80` | `sha256:39fe500c18258c3f9994143fcb9cdb45d6f547a19437853b3fe047593ef4f270` |

## Verification

- The clean Release build had zero warnings and errors. All 533 tests passed.
- On isolated dev, the API created the article and returned the warning for the wrong slug. Saving in the web editor showed the same warning once. Correcting the slug through the API returned an empty warnings array and rendered the cover.
- Production ran the expected revision as UID 1654 with zero restarts and no startup failures. The Magazedia English, Japanese and bare-domain home pages and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- All 32 restored Fine Cooking covers resolved in their live issue carousels and the publication's grid. The specials grid showed 138 unique issue links and zero placeholders.
- `python scripts/check_wiki_docs.py prod --publish` updated the Cover Carousel help and reported all 26 pages Current. The live help page displays the warning guidance.
- The feature and the issue prompt version 29 are on `origin/main`. The API client accepted the new prompt version.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261211T184323Z-e2c598cf2b80'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:39fe500c18258c3f9994143fcb9cdb45d6f547a19437853b3fe047593ef4f270'
```
