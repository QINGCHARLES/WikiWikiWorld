# Display-title save warning — release 2026-12-01

Deployed commit `03c7e982bf46` at 18:43:47 UTC on 2026-12-01, built from a clean worktree of that commit. No schema
change. The owner asked for the push and deploy.

- **Why:** between 12:45 and 14:39 UTC that day MaggieTheBot saved 71 display titles with Markdown emphasis
  (`*Adbusters*`, `*Adbusters*\nNo. 98 (November/December 2011)`). The display title is plain text, so the headings
  showed the asterisks. The common prompt already forbade it (section 7), but save warnings only checked the article
  text. The 71 were repaired earlier that afternoon through the API as MaggieTheBot (one revision each, display title
  only, reason "Remove Markdown asterisks from the display title (it is plain text)").
- **What changed (`2a3053d`):** `ArticleSaveWarnings.FindInDisplayTitle` reports `*x*`, `**x**` and `_x_` in the display
  title and names the plain replacement. The article API (create and update) and the web editor list these warnings
  before the text warnings; saves still succeed. Logo tokens such as `[[Wallpaper*|#|wallpaper-logo]]` and a lone
  marker that belongs to a name are not reported. Documented in [api.md](api.md) and
  [MARKDIG_EXTENSIONS.md](../MARKDIG_EXTENSIONS.md#save-warnings).
- Production ran `release-20261201T084008Z-3f01e8fd780f`. The other commits since (`9ce0278`, `e1b9a02`, `d158d35`,
  `20d66bc`, `03c7e98`) change only documentation.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261201T184041Z-03c7e982bf46` (also `latest`) | `sha256:598e20cdd73528f6a439d6c07586a98fc3d9955e4ada9c4998feb0bf9f202af4` |
| Previous production image (`3f01e8fd780f`, downloads admin) | `rollback-before-release-20261201T184041Z-03c7e982bf46` (pinned on host and in GHCR) | `sha256:a17c412fa9a4c842523600985c604cc470e8712951ee8f5b95bbcf7993af9dee` |

## Verification

- All 504 .NET tests and `python scripts/localization.py check` passed in the release worktree. The copied
  `appsettings.Development.json` was removed before publishing.
- On development, through the API as DevvyTheBot: `*GQ Hype*\nIssue 1` and `**Bold** and _under_` returned the
  warnings; `[[Wallpaper*|#|wallpaper-logo]]\nAugust 2012`, `Wallpaper* - Wallpaper*`, `snake_case_name 2*3*4` and a
  plain title returned none. In the web editor, saving `*GQ Hype*` showed the warning on the saved article. The test
  article was restored.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`). The previous image was pinned and the
  release pulled before the old container stopped; the release started by digest.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- Over public HTTPS: `magazedia.com/`, `en.`, `ja.` and `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`,
  `crtr.world/`, `en.magazedia.com/adbusters` and `en.magazedia.com/wallpaper` answered 200; a missing slug 404.
- MaggieTheBot, which was writing articles throughout, saved again at 18:44:22 UTC, 35 seconds after the start.
- `python scripts/check_wiki_docs.py prod`: 23 pages, all Current.
- GHCR `latest` promoted to the release digest after these checks.
- **Not verified in production:** the warning itself, which appears only on a successful save; no live article was
  edited to provoke it.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261201T184041Z-03c7e982bf46'
```

Then point GHCR `latest` back at the previous digest (the production host has Buildx and package write access):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a17c412fa9a4c842523600985c604cc470e8712951ee8f5b95bbcf7993af9dee
```

No content depends on this release: after a rollback, saves simply stop warning about display-title emphasis.
