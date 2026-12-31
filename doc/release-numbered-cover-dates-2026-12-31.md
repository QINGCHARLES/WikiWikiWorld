# Numbered cover dates in citation exports

Commit `498b1f76243bbf66d81b3f3476ec6591004e878e` started at 16:39:39 UTC on 31 December 2026. This release changes metadata extraction only. There was no schema change or bulk rewrite.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Numbered cover dates | `release-20261231T163445Z-498b1f76243b` and `latest` | `sha256:ef0caa040a859b2e9c43f4a95baa252d7d4f62c038ab1423826bd1df92bef090` |
| Previous release 8190ba6 | `rollback-before-release-20261231T163445Z-498b1f76243b` | `sha256:fe60934f46917425fec0d6021095b4ed8d2d3ab7363309a8c53a4351a0a30932` |

## What changed

Some imports place the entire designation in the cover date. For [The Atlantic, July 1907](https://en.magazedia.com/the-atlantic-vol-100-issue-1-july-1907), the original RIS note preserved the text but the structured volume and issue were missing. With no separate issue field, the exporter now recognizes explicitly numbered cover designations. The example supplies volume 100 and issue 1 to RIS, citation meta tags, COinS and JSON-LD. The existing date normalizer reads July 1907 at month precision for citation tags and COinS. It does not infer an actual release day for RIS or JSON-LD.

Separate issue fields retain precedence. A repeated field, unlabelled year or ambiguous alternative number does not trigger the fallback. Unrecognized suffixes, such as lettered issue variants, can still require editorial review.

## Verification

- A clean Release build produced zero errors and warnings. All 777 tests passed including 14 new metadata cases.
- A before and after replay on the same 63,146 parsed English issue records from 16:27 UTC recovered issue fields on 21,106 records across 849 publication labels, including 14,867 volumes and 20,133 dates. These are overlapping counts. All 42,040 other outputs were unchanged. Removing only the additional VL and IS lines reproduced the prior RIS for every changed record.
- On production, 22 affected records retained the same revision URL and note. The four output formats agreed on the expected numbering. Controls for Adbusters, 3D World, Glamour and The New Yorker kept identical RIS, citation tags, COinS and issue JSON-LD. The complete snapshot was tested locally. Public checks were sampled.
- Following intermittent registry lookup failures, both release and latest matched the intended digest before deployment. The container ran as UID 1654 with zero restarts. All ten licensed fonts matched and returned 200. The English, Japanese, bare domain and Cinepedia home pages returned 200 and the protected downloads API returned 401. Startup logs showed no failure, critical or unhandled exception entries.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T163445Z-498b1f76243b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:fe60934f46917425fec0d6021095b4ed8d2d3ab7363309a8c53a4351a0a30932'
```
