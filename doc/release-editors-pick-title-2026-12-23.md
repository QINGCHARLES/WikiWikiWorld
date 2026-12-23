# The editor's pick shows its article's own title

Production started `8254bd5a8f036f45ea4fd2c907a577bd15d540f1` at 21:13:20 UTC on December 23, 2026. No schema change.

- The home page's editor's pick renders the picked issue's own `DisplayTitle` through `DisplayTitleHelper`, in the shared `.display-title` style: the logo, then the issue name in large capitals centred under it. The "Editor's pick" heading is centred too.
- `--title-line-chars`, the longest line of text, shrinks a long name such as "29 September 1958" so that it does not stack into short lines. The logo keeps the column's width.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T210926Z-8254bd5a8f03` and `latest` | `sha256:31292e6d6c9bbbfab282928ab7e9d2249eb1e9825ba1ecbc2f15393dbeb973ca` |
| Previous (downloads first in search) | `rollback-before-release-20261223T210926Z-8254bd5a8f03` on the host and GHCR | `sha256:db1cfdf482ffe07c12363ff57743b1d058a870cf938ae9014616878e824beb86` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 existing tests passed. No tests were added.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese, Arabic and Cinepedia home pages and the culture selector returned 200; `api/downloads` returned 401.
- The live pick, *George* June 1997, was viewed in production at 1440, 820 and 375 pixels.
- The titles of 16 other picks were measured in the band on the development site at desktop and 375 pixels, and the three missing there (*Knitting Traditions*, *The "E" Ticket*, *Scrye*) in production at 1440, 820 and 375. None overflowed.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T210926Z-8254bd5a8f03'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:db1cfdf482ffe07c12363ff57743b1d058a870cf938ae9014616878e824beb86'
```
