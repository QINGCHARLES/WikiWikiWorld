# Shared download warning for magazine issues

Production started commit `039a93df4bf787ec56183503c7ef86de0a25882a` at 17:28:54 UTC on 30 December 2026. No schema changes.

The March 2025 US Vogue article linked to January 2014’s PDF. Removing that link corrected the article. The web editor and API now warn on save when another current issue under the same linked publication in the same site and language references the same file. The warning shows the other slug and the first twelve hash characters. One scan may cover several issues, so the warning does not reject the save or change the link.

The check reuses the publication backlink query, filters by hash and verifies actual download boxes with the rendering parser. It does not infer file identity from names, inspect file content or compare across publication slugs. A missing publication link precludes this comparison. The existing limit of five issue comparisons remains.

| Image | Tag in ghcr.io/qingcharles/wikiwikiworld | Digest |
| --- | --- | --- |
| Release | `release-20261230T172501Z-039a93df4bf7` and `latest` | `sha256:7e00e7df4860eb96b9cd3fcc9e79d3ba35c8f2d8e4038bc27201c3a2c319acf0` |
| Previous | `rollback-before-release-20261230T172501Z-039a93df4bf7` | `sha256:f2018a29aef3440893d2161b0f1371d1013e72cf6eaa2e78686f0c9eed61a853` |

## Verification

- The SQLite test failed before the change. It covers multiple downloads, mixed hash case, missing dates, code examples and other publications, sites, languages and historical or deleted revisions. The clean build had no warnings or errors and all 743 tests passed.
- A separate SQLite replay used the January 2014 article and the March 2025 source before and after the correction. The old version flagged the January issue and the correct hash prefix. The fixed version produced no warning. Production had indexed both links to the same publication.
- Seven checks passed locally with the web assembly copied from the running container, including the replay. No bad link was saved on production. Both articles appeared first in their respective live searches and suggestions. Only January 2014 appeared in the corresponding downloads search.
- The container ran as UID 1654 with zero restarts and no logged failure markers. English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The private downloads API returned 401. All ten licensed fonts matched and returned 200 on Magazedia. English Cinepedia did not reference them.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T172501Z-039a93df4bf7'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:f2018a29aef3440893d2161b0f1371d1013e72cf6eaa2e78686f0c9eed61a853'
```
