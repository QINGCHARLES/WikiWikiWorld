# Talk link dialog and Markdown link safety

Production started `f433b2f8346b762edb800f3e11dad14a23e067b8` at 08:26:11 UTC on December 20, 2026. Local branch `claude/talk-links-release` applies `441155b` and `a714d99` to production revision `6fd3e08`. `main` also holds the unreleased email verification work, which needs a schema change first, so it was not the base. No schema change was needed.

## Changes

- Angle-bracket autolinks such as `<javascript:…>` skipped the scheme check in every Markdown pipeline, and timeline descriptions had no destination policy. Unsafe autolinks now render as plain text. Timelines and issue credits use `MarkdownSafetyExtension`.
- The Talk link button and Ctrl/Cmd+K open a dialog with a required address and optional text.

## Verification

- The clean Release build finished with zero warnings and errors. All 678 tests passed.
- A temporary probe rendered five hostile and five ordinary links through user content, article text, footnotes, infoboxes, timelines, issue credits and captions. An earlier build produced live script links in all seven. The release build produced none and kept the ordinary links.
- A read-only check found no hostile links in production Talk posts, private messages or article revisions.
- Development checks covered both composers, selected text, missing text, rejected addresses, the length limit, Cancel, Esc and Ctrl+K at desktop and phone widths. The dialog was not used while signed in to production, or tested on a physical phone or in Safari.
- English, Japanese and Arabic Magazedia, the language selector, English Cinepedia, an article and its Talk pages returned 200. Anonymous downloads returned 401. The live `talk.js` matched the release. The running digest and revision matched, with UID 1654, zero restarts and no logged failures during verification.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261220T082206Z-f433b2f8346b` and `latest` | `sha256:01604834e4b4848e3fd9d12bd9e27abbb751d39c47ed3e2bd5b97a283d101898` |
| Previous release | `rollback-before-release-20261220T082206Z-f433b2f8346b` | `sha256:82cfc83fe60e4a52e8695c75245f73acf340adfa7ce871d0b7957f4672b265d5` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261220T082206Z-f433b2f8346b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:82cfc83fe60e4a52e8695c75245f73acf340adfa7ce871d0b7957f4672b265d5'
```
