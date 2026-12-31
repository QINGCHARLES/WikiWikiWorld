# Search a magazine issue by subject and cover date

Production started commit `ef58955a3e8f9f21ff4bef0a6823f1520fd88aa4` at 01:12:45 UTC on 31 December 2026. No schema change.

When the reader supplies a publication and subject, a year or an English month or season with a year can sit before or after the subject. The date must match the final title field. The remaining phrase matches visible prose. Explicit number markers still use title ranking. A requested regional edition must match. A bare publication does not search all regional editions. Dates embedded inside a subject, translated month names and date ranges are outside this change.

| Image | Tag in ghcr.io/qingcharles/wikiwikiworld | Digest |
| --- | --- | --- |
| Release | `release-20261231T010910Z-ef58955a3e8f` and `latest` | `sha256:b3e8a3d5e49140cec8a789e547ba7bf95e7568a8537d210b7cc6cb59dae4960d` |
| Previous | `rollback-before-release-20261231T010910Z-ef58955a3e8f` | `sha256:b7b9c7292ac671ea5ae231a2c036ed245263a7db3398934533f6f882e50bdc1e` |

## Verification

The first five regression cases failed before the fix. The clean .NET 11 Release build produced zero errors and warnings. All 750 tests passed, including date placement, wrong editions, hidden citations, year-shaped issue numbers and publication shorthand.

On production, all eleven formerly missing issue targets appeared in the first two results in full search and suggestions. Seven ranked first and four followed a matching file. Three wrong date or edition checks excluded the target on both surfaces. Three existing cases retained their positions. Five download checks included the four available matches and excluded the cover-only issue. All 31 earlier full searches retained their first three destinations or the complete list when shorter. Chrome followed two result links with subject snippets on phone and desktop layouts.

## Timing

Two alternating comparisons on the same local SQLite snapshot kept the first 50 rows identical for 21 controls and recovered four missing issues. Median paired changes were +15 ms for those controls and +39 ms for the recovered cases. The five date-only controls cost +57 ms, reduced from +195 ms in the initial implementation.

The median over 17 production queries on two surfaces was 985 ms before deployment, 1179.5 ms immediately after and 1047 ms on repeat. The first full search after startup took 19.92 seconds. Its repeat took 1.39 seconds. These samples include network and server load. They do not isolate startup or measure typical reader latency.

The release ran as UID 1654 with zero restarts or failure markers at verification. Both Magazedia editions, the selector and English Cinepedia returned 200. Anonymous access to the downloads API returned 401. All ten licensed fonts matched the source files and returned 200. Cinepedia did not request them.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T010910Z-ef58955a3e8f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b7b9c7292ac671ea5ae231a2c036ed245263a7db3398934533f6f882e50bdc1e'
```
