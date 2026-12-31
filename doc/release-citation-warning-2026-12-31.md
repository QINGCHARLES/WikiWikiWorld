# Warning for missing bibliographies

Commit `8190ba6168fecf79e1baa1cc6f3f3d63f59d2e1c` started on production at 16:19:52 UTC on 31 December 2026. The release changes save feedback only. The article corrections below were separate, revision-checked edits.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Bibliography warning | `release-20261231T161542Z-8190ba6168fe` and `latest` | `sha256:fe60934f46917425fec0d6021095b4ed8d2d3ab7363309a8c53a4351a0a30932` |
| Previous release c835313 | `rollback-before-release-20261231T161542Z-8190ba6168fe` | `sha256:3581e0cc51d24a05fe0554c8f63cc4187bc098a4630bcbe9bb14d35ea3e20d0f` |

## Behaviour and checks

The API and web editor share a nonblocking warning when the article has citation links and no parsed `{{Citations}}` block. Citations in displayed footnotes count. Literal examples in code spans and fences do not. The warning does not add a bibliography automatically.

A clean Release build passed with no warnings or errors. All 763 tests passed, including five new parser cases. A local replay with the Magazedia schema returned this warning exactly once for each of 226 original articles and zero times for each corrected version. No broken article was created on production to trigger it.

On the English site, 212 issues and 14 publication articles gained only the missing marker and spacing. A second review replaced homepage citations on 15 New Yorker issues. At 16:15:32 UTC a scan of 68,086 current English articles found no remaining inline citations without a bibliography.

After deployment all 241 public pages returned 200 with the expected canonical URLs, 2,130 bibliography entries, 2,861 reference links and 2,861 return links. Every link had a target. At 390 px without JavaScript and 1366 px with JavaScript the first citation and return link worked on Art Licks, Cinefex 114 and the October 17 and November 14, 2011 issues of The New Yorker. None had horizontal overflow.

All ten licensed fonts matched local bytes and returned 200. The English, Japanese, bare domain and Cinepedia home pages returned 200. The protected downloads endpoint returned 401. The container ran as UID 1654 with no restarts or startup errors.

## Rollback

These commands revert the warning. They leave the separate article revisions intact.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T161542Z-8190ba6168fe'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:3581e0cc51d24a05fe0554c8f63cc4187bc098a4630bcbe9bb14d35ea3e20d0f'
```
