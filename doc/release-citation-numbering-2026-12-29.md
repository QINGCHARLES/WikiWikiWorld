# Citation fields for serial and volume numbering

Production started `a120c0b230050ee566df8cca4441973b803b76c5` at 15:36:26 UTC on 29 December 2026. No schema or article edits were needed.

When the designation explicitly gives both an overall serial number and the issue within a volume, the second pair now supplies the bibliographic volume and issue. For [Adbusters № 129](https://en.magazedia.com/adbusters-no-129-vol-24-issue-4) this gives volume 24, issue 4. The complete designation remains in the title and RIS note. Unlabelled alternatives and incomplete pairs retain the previous handling. The cover date still does not imply an exact release date.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261229T153138Z-a120c0b23005` and `latest` | `sha256:1d03494b1e740e8d226615ee12121d976d5fb7e39ee8a1905402eb09d93d3b97` |
| Previous | `rollback-before-release-20261229T153138Z-a120c0b23005` | `sha256:6c5696d62e92d04ee50743a1121053e182334a0890bd4e17f02842d9706f924e` |

## Verification

- The new positive test failed on the old code. All 25 metadata tests passed after the fix, including three ambiguity controls. A clean Release build produced zero warnings or errors. All 724 tests passed.
- The catalogue snapshot contained 753 designations in this format across nine publications. One public example from each publication lacked both structured fields before deployment. On the same nine article revisions afterward, RIS, citation meta tags, COinS and JSON-LD all agreed with the labelled pair. The remaining 744 were not individually requested.
- Replaying 60 production citation URLs yielded 59 byte-identical records. Only the combined Adbusters issue changed, gaining VL and IS. A separate check of the nine combined pairs through the [Zotero RIS translator](https://github.com/zotero/translators/blob/master/RIS.js) in offline Chrome confirmed the two new fields and otherwise identical imported items. The test supplied host callbacks and field lists. It does not verify desktop library storage or bibliography rendering.
- The host build used `--resource memory=1300m --resource cpu-quota=130000`. Publishing took 195.8 seconds. Memory pressure rose during compilation. The sampled Adbusters page responded with 200. The release and latest digests agreed. The container started with UID 1654 and zero restarts. The English and Japanese sites, bare domain and English Cinepedia returned 200. The anonymous downloads API returned 401. The startup log check found no failure, critical or unhandled exception entries.

## Full numbering check on 29 December 2026

The opening and closing production snapshots agreed on all 853 English issue revisions with a running number followed by volume and issue. These included the 753 previously identified and 100 Acoustic Guitar entries. Across ten publications, all 853 public pages passed the citation tag, COinS, JSON-LD and revision-specific RIS checks. Zotero’s RIS translator in an offline browser harness imported each as one magazine article with the expected volume, issue, URL and full designation in the note. Desktop library import and rendered bibliographies remain untested.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T153138Z-a120c0b23005'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:6c5696d62e92d04ee50743a1121053e182334a0890bd4e17f02842d9706f924e'
```
