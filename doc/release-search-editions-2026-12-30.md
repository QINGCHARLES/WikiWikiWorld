# Edition names in issue subject searches

Production started commit `fd7f7adcc3e3bc0158705f36a439364fe78204c7` at 02:18:23 UTC on 30 December 2026. No database changes were needed.

A reader searching for `Vogue USA Kirsten Gillibrand` can omit the parentheses around USA. The SQLite title filter admits candidate spellings and the application checks the complete publication prefix before matching the subject. The edition words remain required for this match. Parentheses in the subject remain literal.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261230T021511Z-fd7f7adcc3e3` and `latest` | `sha256:003c4839fb9d3f72e9d3b2c7701e635268b71cd804927449e0bcfd1b24d18bb1` |
| Rollback | `rollback-before-release-20261230T021511Z-fd7f7adcc3e3` | `sha256:169d1ed2b2707883496f94ab1c368c8bb35a1b72c21cfd356381711b727d7a1c` |

## Checks

- Two omitted-parentheses cases failed before the fix while the explicit form passed. All 25 search tests passed after the change. The clean Release build had zero warnings and errors. All 727 solution tests passed.
- The live container reported UID 1654, zero restarts and the expected image and commit. English and Japanese Magazedia, the root host and English Cinepedia returned 200. Anonymous API downloads returned 401.
- A disposable SQLite model of the title filter on 44,434 issue titles retained the same query plan. Eight alternating measurements per variant showed up to 30.2 ms more median filter time across eight queries. This isolates the filter and excludes loading issue prose.
- Both full search and suggestions retained all 14 required targets in the first three across 11 original queries. Both negative controls stayed empty. No failure, critical or unhandled log entries appeared during verification.
- Of 20 wider publication and subject tasks, top-three recovery rose from 12 to 15 for full search and from 11 to 14 for suggestions. Empty responses fell from six to three on each. The first three returned URLs matched the parenthesized forms for all three edition queries on both surfaces. The cases paired Playboy Germany with Alina Böhm, Playboy USA with Steve Carell and Vogue USA with Kirsten Gillibrand.
- Median and p95 client times in milliseconds for those 20 tasks went from 1782/2765 to 1790/2313 for full results and 1039/1344 to 985/1297 for suggestions. Single passes include network time and do not establish a speed improvement.
- Shortened names for The Lion King, 4-Wheel & Off-Road and Compute!'s Gazette still missed. Removing all punctuation or subtitles risks merging unrelated publications.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T021511Z-fd7f7adcc3e3'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:169d1ed2b2707883496f94ab1c368c8bb35a1b72c21cfd356381711b727d7a1c'
```
