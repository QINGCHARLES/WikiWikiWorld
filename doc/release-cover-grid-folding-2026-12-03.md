# CoverGrid folding and former-name release — 3 December 2026

Production moved to commit `8df661012cd1` at 23:27 UTC (5:27 p.m. CST). Changes in this release:

- **Groups and folding.** CoverGrid reads `Group=` lines. A grid of more than 100 tiles folds each group to its first row, with a native "Show all N issues" disclosure.
- **Shorter captions.** When every caption in a grid starts with the same publication name, the visible captions leave that name out.
- **Former names.** The issue display-title save warning now accepts the name in the issue's infobox `Publication` link.

The prompts that go with this release (common 26, magazine 35, issue 24) were pushed in the same commit. No database migration was needed.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T232341Z-8df661012cd1` (also `latest`) | `sha256:7db41343d7ff8ee426123c95cee5eb05818542e3a35cb43889602a85abfd7738` |
| Previous active image (`06ecedb33887`, CoverGrid) | `rollback-before-release-20261203T232341Z-8df661012cd1` (pinned on host and in GHCR) | `sha256:5abb669940d9f6d68d40d9fcc65817d210dea51f15cc5401c028f194387b47b1` |

## Verification

**Before deploying**
- All 512 Release tests passed. The localization check found no missing or unused keys.
- A development test page, `/covergrid-folding-test`, had 120 tiles in two groups. In Chromium, each folded group showed one row: 4 tiles at 797px and 2 tiles at a 375px phone width. The button read "Show all 68 issues" and then "Show less", and opening a group hid its first-row grid.
- In the same check, a grid whose captions began with two different publication names kept its captions whole. The 41-tile Intelligent Life grid showed "Autumn 2007" while its `alt` text kept the full title. The browser console showed no errors.
- On development, saving `intelligent-life-autumn-2007` with its heading starting "Intelligent Life" and `Publication=[*Intelligent Life*](/1843)` gave no warning. Changing only the link text to a different name brought the warning back.

**After deploying**
- The live container ran the release digest as UID 1654 with zero restarts and no error lines in its log.
- English, Arabic and Japanese Magazedia, the culture selector and Cinepedia returned HTTP 200.
- The live [1843 article](https://en.magazedia.com/1843) shows "Autumn 2007", "Winter 2007" and so on, with full-title `alt` text. Its stylesheet carries the new `.cover-grid-peek` rules.
- No production grid has more than 100 tiles yet, so folding was checked on development only.
- Before this deploy, the 1843 article's grid heading was changed to `## Issues` with a `### *Intelligent Life* (2007–2016)` subheading, under the new prompts.
- `check_wiki_docs.py prod --publish` updated `wiki:cover-grid`, then reported 23 of 23 pages current. The [public guide](https://en.magazedia.com/wiki:cover-grid) has the new "Long grids" section.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T232341Z-8df661012cd1'
```

If the rollback will stay in place, point `latest` back at the previous digest on the host:

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:5abb669940d9f6d68d40d9fcc65817d210dea51f15cc5401c028f194387b47b1
```

The previous build does not render `Group=` lines: it skips them, so grouped grids show as one ungrouped grid. It shows full captions again, and it warns on issues titled by a former name. Restore `wiki:cover-grid` from its previous revision as well. The 1843 heading change needs no rollback.
