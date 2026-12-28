# Search measurement and issue introductions

Production started `87ad678a688fab836f3472a5cf172993a8fa8a34` at 20:57:34 UTC on 28 December 2026. No schema change was required.

Commit `3aaac6b` moves the existing upload invitation after the article. Commit `87ad678` loads Umami through a local script under the existing host and page conditions. Its before-send hook replaces search URLs and titles and removes search queries from referrers. A blocked local script leaves tracking off.

## Reading the events

- **Search results** counts each results page load, including filtering and pagination. The count groups are 0, 1, 2–10 and 11+. Views are results and downloads. Calculate the share with zero matches separately per view.
- **Search selection** records an activated result link. The view distinguishes results, downloads and suggestions. Position is within the visible list on that page, excluding navigation links. Groups are 1, 2–3, 4–10 and 11+. Kind is the result type. Repeated selections are possible.
- Use loads as the denominator for selections per 100 result loads within the same view. No suggestion impression count is recorded. Neither measure identifies unique readers, search submissions or completed downloads. Start a new baseline with the first complete day.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Search measurement | `release-20261228T205319Z-87ad678a688f` and `latest` | `sha256:ab80997252f7e37d802e14139a15811c90cf73f1f7b3b3720a9493cc446781a1` |
| Previous production | `rollback-before-release-20261228T205319Z-87ad678a688f` on the host and GHCR | `sha256:611d2d58b957fdb35888e5255b03775cdf2b2ef0f637c5d00a46c10b4ffe8b8e` |

## Verification

- Clean Release build had zero warnings and errors. All 708 tests passed. The browser checks below covered the new scripts separately.
- Running revision and digest matched. UID 1654, zero restarts. A request during startup was refused. After startup the English and Japanese sites, selector and English Cinepedia returned 200, and anonymous downloads API access returned 401.
- In Chrome with outbound analytics intercepted, a successful search, an empty search and a downloads filter produced three results events. Activating a result, keyboard suggestion and download result gave one selection each. The captured payloads omitted the test search strings. In a local harness, blocking either script or setting the Umami opt-out allowed keyboard navigation with zero analytics posts. Dashboard ingestion was not tested.
- Initial HTML for the selector, Japanese Magazedia, English Cinepedia and Fanfare omitted the tracker. A browser navigating from the selector to the English host loads it there.
- At 390 × 844 CSS pixels, The Face № 49 introductions moved from y=619 to 527 (February 2001) and 683 to 592 (May 1984). Both retained correct upload links and no horizontal overflow. Cinefex № 127 retained its download and had no upload invitation.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T205319Z-87ad678a688f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:611d2d58b957fdb35888e5255b03775cdf2b2ef0f637c5d00a46c10b4ffe8b8e'
```
