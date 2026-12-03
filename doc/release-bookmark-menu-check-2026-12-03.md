# Bookmark menu without the duplicate checkmark — release 2026-12-03

Deployed commit `2d55b78a3b90` at 6:10 p.m. CST on 2026-12-02 (`2026-12-03T00:10Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Change:** each row in the article's bookmark lists menu showed a trailing checkmark when the list held the article. The row's leading icon already said the same thing: a filled bookmark when saved, an outlined bookmark-plus when not. The checkmark (`.bookmark-list-check`) and its two CSS rules are gone (`Pages/Article/_BookmarkLists.cshtml`, `components/navigation.css`). Rows keep `role="checkbox"` and `aria-checked`, so screen readers still announce each list as checked or unchecked.
- Production ran `release-20261202T224354Z-78f98e14b7be`, deployed by another session. The only other commit since (`18f76b0`) is documentation.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T000812Z-2d55b78a3b90` (also `latest`) | `sha256:48c6ce7e994b7127370c90305679b8afc72c4854a2e1e0dafcd228c8a2a7a0b6` |
| Previous production image (`78f98e14b7be`, blank-field PUT fix) | `rollback-before-release-20261203T000812Z-2d55b78a3b90` (pinned on host and in GHCR) | `sha256:19d3b9ea36fb4f9079364c264f134df9bbf70b82df6e12c180cab9886271f61e` |

## Verification

- All 504 .NET tests passed in the release worktree.
- On development, signed in as DevvyTheBot, after bookmarking `vogue-poland`, the menu's Bookmarks row showed one icon (a filled bookmark), with `aria-checked="true"` and no checkmark. Pressing the row removed the bookmark: the icon became the bookmark-plus, `aria-checked` became `false`, and the main button read "Bookmark" again.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `78f98e1` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites and `en.magazedia.com/vogue-poland` answered 200, and the live `navigation.css` no longer mentions `bookmark-list-check`.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T000812Z-2d55b78a3b90'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:19d3b9ea36fb4f9079364c264f134df9bbf70b82df6e12c180cab9886271f61e
```

No content depends on this release.
