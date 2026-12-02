# Larger article action icons and labels on touch screens — release 2026-12-02

Deployed commit `47c4e861e235` at 12:52 p.m. CST on 2026-12-02 (`2026-12-02T18:52Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Problem:** on an iPhone 13 mini (375 px wide) the article action bar (Bookmark, Discuss, Edit, More) already had 44 px touch targets. But the bar takes its text size from the fluid `--step--1`, about 13 px at that width, so the labels came out at 12.7 px and the icons, sized from the text, at 13 px.
- **Fix** (`components/navigation.css`, touch screens only, `pointer: coarse`): the bar's text is at least 17 px, so labels are about 15.6 px after the buttons' 0.92em. Icons use a new `--action-icon-size` of 1.3em, about 20 px. Mouse-pointer layouts keep the old sizes, and desktop measured 37 px buttons with 16 px icons as before.
- **Row fitting:** larger labels make the row wider, so each label-collapsing breakpoint gained a touch-only value, measured with the longest signed-in labels ("Bookmarked", "12 Threads") and the bookmark split button:

  | Step | Mouse | Touch |
  | --- | --- | --- |
  | "Edit article" shortens to "Edit" | below 34rem | below 37.5rem |
  | Bookmark becomes an icon | below 30.5rem | below 34rem |
  | Discuss becomes an icon | below 24.5rem | below 27rem |
  | Edit becomes an icon (new) | (never) | below 21.5rem |

  Hidden words stay in the accessibility tree, as before.
- Production ran `release-20261202T175128Z-33be9595030e`. The only other commit since (`205150a`) is documentation.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T185018Z-47c4e861e235` (also `latest`) | `sha256:fde0ab290220186058a92b386a89d12ca9364fc94f63388214e70d0811b7be99` |
| Previous production image (`33be9595030e`, category pills) | `rollback-before-release-20261202T185018Z-47c4e861e235` (pinned on host and in GHCR) | `sha256:e07989e44dcbee494902573c8484d6ba448208c1d402b0e144f9a567be9cc788` |

## Verification

- All 504 .NET tests passed in the release worktree.
- On development, signed in, with the longest labels swapped in, the row stayed on one line at 320, 344, 375, 430, 434, 540, 546, 586, 598, 601 and 700 px of touch emulation. Before the breakpoint changes it wrapped at 320, 490 and 586 px. At 375 px labels were 15.6 px and icons 20 px.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `33be959` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites and `en.magazedia.com/vogue-poland` answered 200.
- Live at 375 px touch, `en.magazedia.com/vogue-poland` showed one row of 44 px buttons, 15.6 px labels and 20 px icons.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T185018Z-47c4e861e235'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e07989e44dcbee494902573c8484d6ba448208c1d402b0e144f9a567be9cc788
```

No content depends on this release.
