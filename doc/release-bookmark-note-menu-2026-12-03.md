# Bookmark notes shown in the menu, not a toast — release 2026-12-03

Deployed commit `8897540944a3` at 6:58 p.m. CST on 2026-12-02 (`2026-12-03T00:58Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Note saves reopen the menu:** saving or deleting a note from the article page's bookmark menu used to close the dialog and show a "Note saved to …" or "Note removed from …" toast, which stayed until the menu was next opened. The menu now reopens, showing the note under its list, with focus on that list's note button. The two messages and their Arabic and Japanese translations are gone. A save that fails because the bookmark was removed meanwhile still shows its message, and the menu stays closed (`Pages/Article/View.cshtml.cs`, `_Bookmark.cshtml`, `wwwroot/js/bookmark-notes.js`).
- **Icon alignment:** in a list row with a note excerpt, the bookmark icon sat centred between the list name and the excerpt. It now lines up with the list name (`components/navigation.css`).
- Production ran `release-20261203T000812Z-2d55b78a3b90`, the previous release from this session; nothing else had been committed since.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T005727Z-8897540944a3` (also `latest`) | `sha256:8a91426d763125d16f04643ebfbc99f1969f3cf559279fd7a0774ab1307db8d4` |
| Previous production image (`2d55b78a3b90`, bookmark menu checkmark) | `rollback-before-release-20261203T005727Z-8897540944a3` (pinned on host and in GHCR) | `sha256:48c6ce7e994b7127370c90305679b8afc72c4854a2e1e0dafcd228c8a2a7a0b6` |

## Verification

- All 504 .NET tests passed in the release worktree, and the localization check reported no missing or unused keys.
- On development, signed in as DevvyTheBot, on `vogue-poland`: the icon's centre and the list name's centre were 0.03px apart in a row with a note. Saving an edited note closed the dialog, reopened the menu with the new excerpt under Bookmarks, focused "Edit note for Bookmarks", and left the status line empty. Cancel left the menu closed and focused the menu trigger. Delete note reopened the menu with no excerpt and focused "Add a note for Bookmarks".
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `2d55b78` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites and `en.magazedia.com/vogue-poland` answered 200, and the live `bookmark-notes.js` and `navigation.css` carry the changes.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T005727Z-8897540944a3'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:48c6ce7e994b7127370c90305679b8afc72c4854a2e1e0dafcd228c8a2a7a0b6
```

No content depends on this release.
