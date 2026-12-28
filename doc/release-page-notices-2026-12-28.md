# Redirect and revision notice cards

Production started `6db25fd1ae73b1cb140229249ccd91b2c7457b67` at 17:29:20 UTC on December 28, 2026. No schema change was required.

"Redirected from" and the other `revision-notice` messages had no styles and showed as bare body text. They now share the hatnote card. The redirect line moved from between the title and byline to directly above the article.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Notice cards | `release-20261228T172532Z-6db25fd1ae73` and `latest` | `sha256:5e57c4cb4d1241710b664beb7d19251255343640ed65539b430f3f5d3ffd10eb` |
| Previous production | `rollback-before-release-20261228T172532Z-6db25fd1ae73` on the host and GHCR | `sha256:de96b2e3a135bff5e2f6628b5157dc29b76d1701e921970594ce46076153f1cc` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 705 tests passed.
- On the development site, the redirect line was checked in the dark theme on desktop and the light theme at phone width, and the prior-revision notice in the dark theme on desktop. The save-warning and unwritten-category notices were not viewed.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector and English Cinepedia. Anonymous access to the downloads API returned 401.
- On production, `/aldus-magazine` redirected to `/adobe-magazine` and showed the card above the article.
- `scripts/check_wiki_docs.py prod` reported all 28 pages Current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T172532Z-6db25fd1ae73'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:de96b2e3a135bff5e2f6628b5157dc29b76d1701e921970594ce46076153f1cc'
```
