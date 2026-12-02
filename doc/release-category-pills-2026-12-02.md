# Category pills and long category lists — release 2026-12-02

Deployed commit `33be9595030e` at 11:52 a.m. CST on 2026-12-02 (`2026-12-02T17:52Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Pill size:** the article's category pills were 40 px tall with 16 px text and no border, while the "Show more" buttons beside them were 48 px with larger text and a 3 px border. The pills now share one list-pill size rule with the show-more buttons in `components/buttons.css`: the same font size, padding and border, and a minimum height of the 44 px touch target or the show-more button's own height. They are coloured through the button variables in `components/navigation.css`. Pills, "Show all categories" and "Show all citations" are now the same height at every width (49.2 px on the live check below, 44 px on a phone).
- **Long lists fade like the citations:** the server used to show the first eight categories and hide the rest in a `<details>` "Show N more" disclosure. It now renders every category in one list. As with a long citation list, `article-view.js` clips a list taller than about three rows of pills to two and a half rows, fades the edge, and adds a "Show all categories" button. Pressing the button, or tabbing into the clipped part, opens the list. Citations and categories share one collapse function. Without JavaScript, and in print, every category shows.
- The `Show {0} more` translations were replaced by `Show all categories` (Arabic and Japanese). `CategoryExtension.InitialVisibleCategoryCount` was removed. `CategoryDisclosureTests` became `CategoryListTests`, checking one list in source order with labels escaped.
- Production ran `release-20261202T165643Z-abe63f71641d`. The only other commit since (`e344930`) is documentation.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T175128Z-33be9595030e` (also `latest`) | `sha256:e07989e44dcbee494902573c8484d6ba448208c1d402b0e144f9a567be9cc788` |
| Previous production image (`abe63f71641d`, issue layout warnings) | `rollback-before-release-20261202T175128Z-33be9595030e` (pinned on host and in GHCR) | `sha256:aa598491a9ce4a069d2efccca750bd6df51870198654d58cb7b8dbdfdd6ac2ed` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree. `node --check` passed on `article-view.js`.
- On development (`vogue-poland`, 11 categories):
  - At 1280 px, the pills and both show-all buttons measured 51.9 px. The list collapsed to two and a half rows with a fade.
  - "Show all categories" opened it, removed the button and moved focus to the first category that had been clipped.
  - At 375 px, pills and button were 44 px, with no sideways overflow.
  - An article with one category did not collapse.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `abe63f7` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites and `en.magazedia.com/vogue-poland` answered 200.
- Live, `en.magazedia.com/gq-germany` (12 categories) rendered one list with no `<details>`, collapsed with "Show all categories", and every pill matched both show-all buttons at 49.2 px.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T175128Z-33be9595030e'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:aa598491a9ce4a069d2efccca750bd6df51870198654d58cb7b8dbdfdd6ac2ed
```

No content depends on this release.
