# Sharing the first download catalogue load

Production started commit `af5a2243da3f1ad83c32a5d12c1a84e490a5ba72` at 01:27:34 UTC on 31 December 2026. No schema changes.

The first search and the background refresher could both parse the entire edition before either finished. Requests now share the initial load per site and culture. A waiting request rechecks the current edition version before using the result. Cached reads bypass the semaphore. Scheduled refreshes can still reparse an existing store while readers use the previous one.

| Image | Tag in ghcr.io/qingcharles/wikiwikiworld | Digest |
| --- | --- | --- |
| Release | `release-20261231T012347Z-af5a2243da3f` and `latest` | `sha256:4cc864b8435f5f304e85093f5aecd384ded954bb5512bbe56ce6ebcd9e31496a` |
| Previous | `rollback-before-release-20261231T012347Z-af5a2243da3f` | `sha256:b3e8a3d5e49140cec8a789e547ba7bf95e7568a8537d210b7cc6cb59dae4960d` |

## Verification

The SQLite regression test failed before the fix. It pauses the background query, cancels one waiter and checks that a second waiter shares the completed catalogue. It also checks invalidation after an edit and the scheduled reparse. All 751 tests passed in a clean Release build with zero warnings or errors.

A local replay used a previous English article snapshot with 5,428 download markers in separate articles and 5,759 file registrations represented by placeholder URLs. Each version ran in three fresh processes, each with two overlapping loads and a single-reader control. All 18 runs yielded 5,418 records with identical sorted fields. Each overlapping pair went from two full text reads to one. Over six overlaps per version the median managed allocation fell from 1,870 to 928 MB and median process CPU time from 3,382 to 2,406 ms. These are cumulative allocations, not peak resident memory. Reader time varied, with medians of 2,784 and 2,544 ms.

The first production probe for [Vogue UK Dakota Johnson 2016](https://en.magazedia.com/Search?q=Vogue%20UK%20Dakota%20Johnson%202016) took 10.58 seconds, the immediate repeat 2.44 seconds and a later repeat 1.78 seconds. One startup cannot establish a typical latency or confirm the cause of the previous 19.92-second observation. All 34 full and suggested searches retained their first three destinations or complete shorter lists. Five download-only searches retained their results.

The container ran as UID 1654 with zero restarts and no failure markers. English and Japanese Magazedia, the selector and English Cinepedia returned 200. The private download list returned 401. All ten licensed fonts matched and returned 200. Cinepedia did not reference them.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T012347Z-af5a2243da3f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b3e8a3d5e49140cec8a789e547ba7bf95e7568a8537d210b7cc6cb59dae4960d'
```
