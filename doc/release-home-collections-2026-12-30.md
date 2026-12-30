# Weekly collections on the English homepage

Production started commit `6336c97b5593ea19ce5e4a19ec46a5a1b78fa6a1` at 17:52:16 UTC on 30 December 2026. No schema change.

The existing editor’s pick can also link to a complete collection. The link uses the same Monday UTC schedule and repeats with its pick every 20 weeks. A missing publication or blank label leaves the rest of the pick intact. Check that the publication still exposes `#issue-grid` before repeating a selection. The home page records `Home collection` with the publication slug when analytics is enabled.

| Image | Tag in ghcr.io/qingcharles/wikiwikiworld | Digest |
| --- | --- | --- |
| Release | `release-20261230T174839Z-6336c97b5593` and `latest` | `sha256:b7b9c7292ac671ea5ae231a2c036ed245263a7db3398934533f6f882e50bdc1e` |
| Previous | `rollback-before-release-20261230T174839Z-6336c97b5593` | `sha256:7e00e7df4860eb96b9cd3fcc9e79d3ba35c8f2d8e4038bc27201c3a2c319acf0` |

## Verification

The clean Release build had no warnings or errors. All 744 tests passed, including Monday rollover and missing publication or label cases.

| Week starting | Companion collection | Distinct issue links |
| --- | --- | ---: |
| 28 December 2026 | [Cinefex](https://en.magazedia.com/cinefex#issue-grid) | 172 |
| 4 January 2027 | [The Lion King](https://en.magazedia.com/the-lion-king-a-nature-fun-and-learn-series#issue-grid) | 80 |
| 11 January 2027 | [ACE](https://en.magazedia.com/ace#issue-grid) | 57 including two extras |
| 18 January 2027 | [White Dwarf Weekly](https://en.magazedia.com/white-dwarf-weekly#issue-grid) | 131 |

At 390 and 1366 pixels, Chrome followed the live Cinefex link into the grid and opened issue 1. Its download control and parent link were present. The New Yorker link and Banzai gap remained. The other three destinations were checked directly at both widths. All four had the expected canonical and distinct link count. Image and analytics requests were blocked during navigation checks. Analytics ingestion and reader behaviour remain unverified.

English and Japanese Magazedia, the selector and English Cinepedia returned 200. The private downloads endpoint returned 401. All ten licensed fonts matched the local files and returned 200. Cinepedia did not reference them. The container ran as UID 1654 with zero restarts and no failure markers in the logs.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T174839Z-6336c97b5593'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7e00e7df4860eb96b9cd3fcc9e79d3ba35c8f2d8e4038bc27201c3a2c319acf0'
```
