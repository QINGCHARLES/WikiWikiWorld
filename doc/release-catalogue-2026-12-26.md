# Catalogue consistency and publication search, 26 December 2026

The first deployment started at 15:03:42 UTC on 26 December 2026. The ranking update started at 15:10:50 UTC. Both builds came from clean commits containing the running release and origin/main. Neither deployment needs a schema change. Image rollback preserves editorial revisions.

| Image | Tag | Digest |
|---|---|---|
| Ranking update | `release-20261226T150708Z-143091801526` | `sha256:bdd3720d4d0e0456d1984e3c431df4b34ba149a7cbb5022048a0a88206d4a8ff` |
| Previous release with grid checks | `rollback-before-release-20261226T150708Z-143091801526` | `sha256:1e0ea9f5788503ccb2eab359437083596cb25439826df2965fb42e6f16ef1dfa` |
| First deployment | `release-20261226T145915Z-a891c07f86ca` | `sha256:1e0ea9f5788503ccb2eab359437083596cb25439826df2965fb42e6f16ef1dfa` |
| Pre-catalogue release | `rollback-before-release-20261226T145915Z-a891c07f86ca` | `sha256:c48c77502161e54ce87a88f30efa08cc9d8ddfb182ac87aed9530fda09456d61` |

## Verification

- Commits `d96d606` and `a891c07` added publication-subject search, two-way consistency warnings in the editor and API and support for incoming legacy issue links. Commit `1430918` ranked whole subject mentions before pagination, including download suggestions.
- The final Release build passed with no warnings or errors. All 702 tests passed. Both new containers ran as UID 1654 with zero restarts. English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous access to the downloads API returned 401.
- The English Magazedia audit compared issue sources with publication grids, resolved former slugs and merged stubs, and inspected public links wrapping cover figures. Repairs used the API with expected revision IDs and readback. The publication ABOUT: moved to `/about-magazine` because `/about` serves the site information page. Its sole incoming article was updated. Another 113 issues received corrected publication links.
- Through revision 149351, 2,237 publications accounted for 38,900 matched issues. The repair restored 7,961 links across 1,270 edited publications. Public HTML checks across the run found all 38,900 links. Another 61 issues lacked a confirmed publication article (59 unresolved targets and two without a linked parent). The audit excludes help examples and four superseded addresses.
- The importer was still adding issues during the audit. Its old Image/Link/Caption rows now link through the referenced issue. Editors should still convert those rows to ordinary slug entries. The warnings are advisory. None of the checks creates articles or chooses ambiguous editions.
- All 11 queries passed on both full results and header suggestions. Cinefex Captain America, The Face Daft Punk and The Grid God Issue ranked the expected issue first on both surfaces. Cinefex Alien ranked the March 1980 issue first on the full page and second in suggestions. All 17 search and grid tests also passed locally against the web assembly copied from the running container.
- The cover grid help page was updated and all 28 managed help pages matched their sources.

## Rollback

To revert only ranking, run both commands.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261226T150708Z-143091801526'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1e0ea9f5788503ccb2eab359437083596cb25439826df2965fb42e6f16ef1dfa'
```

To revert both deployments, use the same commands with the pre-catalogue tag and digest from the table.
