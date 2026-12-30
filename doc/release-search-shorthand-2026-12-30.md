# Multiword publication names in subject searches

Production started commit `ded6a53cc60cae9a225b0d35fb4aed6e561eba3d` at 02:30:11 UTC on 30 December 2026. No database changes were needed.

When an issue subject search finds no scoped prose match, the service checks names starting with the same opening word in the current site and culture. A unique multiword prefix can omit a subtitle, use spaces for hyphens, spell out an ampersand or omit an exclamation mark before a possessive. An exact name or competing publications prevent the expansion. The issue query keeps the reader’s subject separate from the expanded name, even if the latter exceeds eight words. Download searches resolve names within the supplied list.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261230T022648Z-ded6a53cc60c` and `latest` | `sha256:96732dc61ee301727af88ba63933727ffd2751e3e72d831ddb7bc1291eba8301` |
| Rollback | `rollback-before-release-20261230T022648Z-ded6a53cc60c` | `sha256:003c4839fb9d3f72e9d3b2c7701e635268b71cd804927449e0bcfd1b24d18bb1` |

## Checks

- All three shorthand tests failed before the fix. SQLite tests now cover those spellings, ambiguous and explicit names, edition protection, punctuation in subjects and hidden citations. The clean Release build had zero warnings and errors. All 731 solution tests passed.
- The live container reported UID 1654, zero restarts and the expected image and commit. English and Japanese Magazedia, the root host and English Cinepedia returned 200. Anonymous API downloads returned 401.
- The additional title lookup was modeled on a disposable SQLite table of 50,554 current English article titles. Its plan scanned titles and used a temporary B-tree for distinct values. The three shorthand examples returned 276, 8 and 14 distinct candidate names with median lookup times of 6.6, 4.2 and 4.2 ms over ten runs. This excludes reading and ranking issue prose.
- All 14 required records for the 11 original queries stayed in the first three in full search and suggestions. All three edition queries retained the same results as their parenthesized equivalents. The ambiguity controls for AR and Scrye Presents and the full publication forms returned identical top results before and after. The post-release log check found zero failure, critical or unhandled entries and the container had zero restarts.
- Across 20 wider queries, empty responses fell from three to zero in each interface. The intended issue appeared in the first three for 17 full searches and 16 suggestions, up from 15 and 14. All 51 distinct query and top-result URL pairs matched the publication and mentioned the subject on the live page. Mention alone does not establish relevance to a particular task.
- The Lion King porcupines returned the fourth issue first. The July 2013 Sahara issue ranked second in results and first in suggestions. The March 1985 Winter CES preview ranked fourth in both. The three higher results also describe Winter CES, in April 1985, April 1987 and April 1988.
- The wider full-search median and p95 rose from 1790/2313 ms to 1852/2500 ms. Suggestions moved from 985/1297 ms to 985/1266 ms. The original 11 full searches went from 1672/2172 ms to 1953/2360 ms. These are single client passes including network time. Continue monitoring latency before adding more matching rules.
- Repeating the 11 original searches gave the same first three results and a full-search median and p95 of 1953/2156 ms. Numeric lookups such as Cinefex 127 also varied despite bypassing the new lookup. These timings cannot isolate the cost of the change.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T022648Z-ded6a53cc60c'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:003c4839fb9d3f72e9d3b2c7701e635268b71cd804927449e0bcfd1b24d18bb1'
```
