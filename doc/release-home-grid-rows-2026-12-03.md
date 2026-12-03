# Home grid ends on a full row — release 2026-12-03

Deployed commit `24e3757c7efd` at 9:22 p.m. CST on 2026-12-02 (`2026-12-03T03:22Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Change:** the home page grid's column count depends on the viewport, so a batch of covers often ended in a short, jagged row above "Show more". The new `wwwroot/js/home-grid.js` hides the cards from the last incomplete row onwards (`data-row-overflow`, styled `display: none` in `css/pages/home.css`) while "Show more" remains, repeating until no visible row is short. Repeats are needed because two-column header cards can leave a gap one row up that dense packing had filled with a hidden card. Hidden cards lead the next batch when it loads. After the last batch everything shows, and without JavaScript nothing is hidden. The grid is re-checked when a batch arrives and when its width changes.
- Production ran `release-20261203T031120Z-11f3e1ff1342`, the previous release from this session; nothing else had been committed since.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T032112Z-24e3757c7efd` (also `latest`) | `sha256:4864501d0811451266def5c8ae69e1dedc05302bdc732c2febddfd392faee075` |
| Previous production image (`11f3e1ff1342`, organization markup and footers) | `rollback-before-release-20261203T032112Z-24e3757c7efd` (pinned on host and in GHCR) | `sha256:8399785af2c5f5910adc2f06521ac2be2c55a1746ed6e03bb63a4c39aec568c1` |

## Verification

- All 504 .NET tests passed in the release worktree, and the localization check reported no missing or unused keys.
- On development, which has a single batch, a simulated `#home-more` was used: at ten grid widths from 1 to 9 columns no visible row was short (0–5 cards hidden). Replacing it with ten more cards and a new button restored all four previously hidden cards, and removing it showed every card.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `11f3e1f` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites answered 200.
- Live on `en.magazedia.com`, with real "Show more" batches: at 2, 3, 4, 5, 6, 7 and 9 columns no visible row was short (0–4 cards hidden). Loading a third batch at 6 columns restored the 2 hidden cards, leaving 300 cards with full rows.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T032112Z-24e3757c7efd'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:8399785af2c5f5910adc2f06521ac2be2c55a1746ed6e03bb63a4c39aec568c1
```

No content depends on this release.
