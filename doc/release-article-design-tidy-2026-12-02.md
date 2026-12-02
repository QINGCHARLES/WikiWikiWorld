# Article page design tidy — release 2026-12-02

Deployed commit `1c85234e4336` at 08:17:11 UTC on 2026-12-02, built from a clean worktree. No schema change. The owner
reviewed the article page with the apple-design skill, chose the fixes, and asked for the deploy.

- **Contrast:** the byline's "Improved by", "Last updated" and "& others" went from #8c96a6 (2.99:1 on white) to
  `--color-muted-soft` (#6b7280, 4.83:1).
- **Small labels:** the article page's uppercase labels (infobox and credits roles, infobox Sources, contents kickers
  and group headings, the eyebrow) are 12px instead of 10.2–11.2px.
- **Touch targets:** article action buttons are 44px tall on touch screens (`pointer: coarse`).
- **Credits card:** no rule between groups; a featured group whose entries carry roles gets a serif group title.
- **Subhead spacing:** below article h2–h4 and the Footnotes, Citations and Categories headings, 45% of the gutter
  (16px desktop, 8px phone); the space above is unchanged.
- **One "show more" design:** the home grid, citations and categories controls share a ghost pill with the sprite's
  ChevronDown centred on the label, 44px minimum, centred. Categories open once (no "Show fewer"; keyboard focus moves
  to the first revealed category) and its label drops the leading ellipsis.
- **End matter:** no rule above Categories, Citations or Footnotes (the renderers' `<hr>` is gone); "Categories" is an
  ordinary article heading.
- Production ran `release-20261202T041139Z-d250d29860c0` ([record](release-issue-numbering-hash-2026-12-02.md)).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261202T081625Z-1c85234e4336` (also `latest`) | `sha256:c189af2c1e91d86c446a29ecbe8f450a1914ce25e9cfab1948785168dcf50205` |
| Previous production image (`d250d29860c0`) | `rollback-before-release-20261202T081625Z-1c85234e4336` (pinned on host and in GHCR) | `sha256:a83ac25db4c3b533e70a340fe8862ce4e5a2c6f8e68c7f189a80cbe1e9a04eb7` |

## Verification

- In the release worktree: all 504 .NET tests and `scripts/localization.py check` passed; the copied
  `appsettings.Development.json` was removed before publishing. One existing test was updated for the new
  "Show N more" wording.
- On development (before the commit): measured contrast, label sizes, 44px touch targets (one row down to 320px),
  subhead gaps at 1024px and 375px, the three show-more buttons (label and chevron centres equal), categories opening
  once from the keyboard with focus on the first revealed link, citations still expanding.
- Host `update.sh` matched the repository; the previous image was pinned and the release started by digest.
- Container running as UID `1654`, `restarts=0`, no `fail:`, `crit:` or unhandled-exception log entries. The
  Magazedia cultures, Cinepedia, Fanfare, CRTR, `/gq-style-usa-summer-2017` and `/mojo` answered 200 and a missing
  slug 404; the GQ Style article has no `<hr>` and serves the new categories toggle.
- Live home page: the new "Show more" (ghost pill, 48px, chevron centred) loaded the next 100 covers and was replaced by
  the same button.
- `check_wiki_docs.py prod`: 23 pages, all Current. GHCR `latest` promoted afterwards.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261202T081625Z-1c85234e4336'
```

Then point `latest` back at `sha256:a83ac25db4c3b533e70a340fe8862ce4e5a2c6f8e68c7f189a80cbe1e9a04eb7` with
`docker buildx imagetools create` on the host. Nothing stored depends on this release.
