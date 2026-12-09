# Download events record their page, December 9, 2026

Production started commit `bb348be6c08b` at 4:33 p.m. CST on December 9 (22:33 UTC).
The release uses the existing database schema.

- Umami's `Download` events now carry a `page` property: the decoded path of the page the button was clicked on, such
  as `/gq-style-usa-summer-2017`. **Events → Properties → `page`** counts downloads per page. Downloads before this
  release have no `page`.
- The self-hosted Umami (stats.magazedia.com) cannot show this otherwise: its filter and Breakdown fields have no
  event name, and an event's details list only the properties the site sends, which were `file` and `hash`.
- `wwwroot/js/download-page-event.js` sets `data-umami-event-page` from a capture listener on `window`, which runs
  just before the tracker's capture listener on `document` reads the button's `data-umami-event-*` attributes. It is
  loaded beside the tracker, so only on en.magazedia.com outside the admin workspace. Only the page path is added,
  nothing about the visitor.
- Built on the production host by the procedure in [Deploying a release](deploying.md).

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T223056Z-bb348be6c08b` and `latest` | `sha256:dd4c6a1f0b17fb7b822bdcf2f4e039e630255f7195d959ed55c99d28fc0d717b` |
| Previous release (`d7c198b64ed7`, versioned logo URL) | `rollback-before-release-20261209T223056Z-bb348be6c08b` (pinned on host and in GHCR) | `sha256:4a16c7b37229690a83df4e3cad04d701c9a0f2cea7976e3f5b2d3cc720179c2e` |

## Verification

- **Before deploying:** the Release build of a clean worktree of the commit had no warnings, and all 518 tests passed.
  On development, with the script loaded on `/gq-style-usa-summer-2017` and a stand-in for the tracker's document
  capture listener, a click on the Download button's icon reached the stand-in with `hash`, `file` and
  `page: /gq-style-usa-summer-2017`.
- **Production:**
  - The container runs `dd4c6a1f` as UID 1654, labeled with revision `bb348be6c08b`, with zero restarts. There were
    no `fail:`, `crit:` or unhandled-exception lines.
  - These pages returned 200: the English, Japanese and bare-domain Magazedia home pages, English Cinepedia and
    `cinefex`. `api/downloads` returned 401 without a token.
  - English pages load `/js/download-page-event.js?v=…`, which returns 200 as `text/javascript`; the Japanese home
    page does not load it.
  - On the live `/gq-style-usa-summer-2017`, with the tracker loaded, a synthetic click stopped before it reached the
    tracker (so no event was sent) set the Download button's `data-umami-event-page` to `/gq-style-usa-summer-2017`.
    A real click's event in Umami was not checked.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T223056Z-bb348be6c08b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4a16c7b37229690a83df4e3cad04d701c9a0f2cea7976e3f5b2d3cc720179c2e'
```

Nothing stored depends on this release; Umami keeps any `page` values already recorded.
