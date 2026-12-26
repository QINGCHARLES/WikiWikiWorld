# Infobox separator warnings and Vogue citation repairs

Production started `efee839452b03a3c6379178f49baac26fed1796e` at 06:40:07 UTC on 26 December 2026. Built from the checkout containing the previous production release, with no schema or configuration changes.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
|---|---|---|
| Infobox warning | `release-20261226T063629Z-efee839452b0` and `latest` | `sha256:c48c77502161e54ce87a88f30efa08cc9d8ddfb182ac87aed9530fda09456d61` |
| Previous | `rollback-before-release-20261226T063629Z-efee839452b0` | `sha256:e80a0050057920f1656014c6d9951828937a72f1e192fc2ecb80fae07b7a9761` |

## Verification

- The clean Release build had zero warnings or errors. All 699 tests passed. Both the Razor editor and the API use the same save warning. It reports missing separators without changing the parser or blocking edits.
- MaggieTheBot saved 1,142 Vogue UK and 71 Vogue Brasil corrections through the production article API, using each current revision as the expected revision. Every article passed API readback, public infobox and RIS checks. Every current revision ID and text hash matched the repair at the end of the batch. No save warnings occurred.
- Preserved the original designations as CoverDate, 927 cover prices, 300 standalone subtitles, 43 issue numbers, 18 printed barcodes and 17 ISSNs. The original values were compared with the repaired values. No release date was inferred from a cover date.
- Copied the web assembly and Magazedia schema from the running container and ran the infobox tests plus a temporary replay test against them. All 29 tests passed. Every original triggered the merged date warning and all 1,213 corrected texts cleared the separator check.
- After deployment the Christmas 1929, April 1963, January 1978, September 2019 and September 2026 UK issues and Brasil numbers 206 and 477 returned separate journal and designation data. English and Japanese Magazedia, the selector and English Cinepedia returned 200. The unauthenticated downloads API returned 401. UID 1654, zero restarts, no failure, critical or unhandled exception log matches.
- Updated [Infobox help](https://en.magazedia.com/wiki:infobox) to revision 142044. The production help check returned 28 current pages out of 28.

## Rollback

The article corrections use existing syntax and should survive a code rollback. For an individual content correction, compare its previous revision with the latest and preserve intervening edits. If rolling back the warning, reconcile the infobox help with the deployed seed.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261226T063629Z-efee839452b0'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e80a0050057920f1656014c6d9951828937a72f1e192fc2ecb80fae07b7a9761'
```
