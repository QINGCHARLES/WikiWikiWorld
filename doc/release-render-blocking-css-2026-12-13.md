# Page stylesheets, Typekit and deferred scripts — release 2026-12-13

Deployed commit `6a8a795692fc` at 4:47 p.m. CST on 2026-12-13 (`2026-12-13T22:47Z`), built from a clean worktree of
that commit. It is `0a1ab21` on main, cherry-picked onto production's revision `fd73e6a`, so main's unreleased work
stayed out. The release requires no schema change, and rollback preserves every edit made after it.

- **Page stylesheets load only on their pages.** `SiteStylesheetCatalog` no longer lists `pages/home`, `search`,
  `static`, `talk`, `profile`, `languages`, `firehose`, `sitemap` or `header-helper`; each is linked from its pages'
  `PageHead` sections. Article pages load `profile.css` only for signed-in readers, whose bookmark note dialog uses it.
  `article.css`, the content components and `account.css` stay shared (`account.css` until the account work in
  progress lands). The home page went from 41 render-blocking stylesheets to 31.
- **The hovered-cover raise** moved from `pages/home.css` to `components/matted-covers.css`, because article cover
  grids rely on it too.
- **Typekit removed.** The kit (`kwb1ind`, about 35 families) was used by no stylesheet, page or stored article; its
  stylesheet and the `p.typekit.net` stylesheet it imports both blocked the first paint. Its two preconnects went with it.
- **Header scripts deferred.** `dropdown-menu.js`, `search-dropdown.js` and `carousel.js` load with `defer`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261213T224708Z-6a8a795692fc` (also `latest`) | `sha256:c3b323d9ecc71f5a4a737551d4e2943a55b58b83264d9103b777760525903b7d` |
| Previous production image (`fd73e6a`, download file icons) | `rollback-before-release-20261213T224708Z-6a8a795692fc` (pinned on host and in GHCR) | `sha256:4f75d6c5e9eb172036fe2ee3621f17a172c41390072e09a27aefd9b1594e4674` |

## Verification

- 0 warnings, 0 errors; all 630 .NET tests passed in the release worktree (with `appsettings.Development.json` copied
  in before the build).
- In a development preview, every page type linked its own stylesheet (home, search, privacy, sitemap, firehose, theme
  settings, header helper, article, Talk, languages, profile, contributions, bookmarks); home, profile, Talk and
  firehose rendered as before with no console errors. No Typekit request was made, Lyon and Archivo loaded, the search
  box became a combobox, and Escape closed an open dropdown.
- Production: container on the release digest as UID `1654` with `restarts=0` and no `fail:`, `crit:` or unhandled
  entries. `en.`, `ja.`, `magazedia.com/` and `en.cinepedia.wiki/` answered 200, `/api/downloads` 401. Live pages
  carried their own stylesheets (`firehose:`, `info:sitemap`, `privacy-policy:`, `032c/talk`, `@MaggieTheBot/profile`),
  the home page had 31 stylesheets and no Typekit, the three scripts rendered with `defer`, and the fingerprinted
  `home.css` answered 200 `text/css`.
- Lighthouse (mobile, three runs on production): First Contentful Paint 2.1–2.4 s (3.3 s before), render-blocking
  estimate 550–580 ms (1,620 ms), Total Blocking Time 3.0–3.7 s (220 ms), score 50–51 (74). The blocking time is one
  task in which Chrome tears down a compositor (`LayerTreeHost::~LayerTreeHost`) during load. It ran before the first
  paint while Typekit held the paint back. The previous build shows the same 2.9–4.0 s once Typekit is blocked, so
  the work predates this release; the earlier paint moved it into the measured window.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T224708Z-6a8a795692fc'
```

Then point GHCR `latest` back at the previous digest:

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4f75d6c5e9eb172036fe2ee3621f17a172c41390072e09a27aefd9b1594e4674
```

No content depends on this release.
