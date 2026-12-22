# HEAD requests for sitemaps, robots.txt and the IndexNow key

Production started `e4669d408240b16d99af8d1de2ff5584dac02383` at 22:09:00 UTC on December 22, 2026, the next release after the [full-text search limit](release-text-search-limit-2026-12-22.md). No schema change.

`/sitemap.xml`, `/sitemaps/*.xml`, `/robots.txt` and the IndexNow key file answer HEAD as well as GET. They were registered with `MapGet`, which matches GET only, so HEAD fell through to the article catch-all and returned 404.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261222T220430Z-e4669d408240` and `latest` | `sha256:aa889397b1ec86796463f08d60d8ad1855dc42a313ce63a1d6f5084b699e3430` |
| Previous image (full-text search limit) | `rollback-before-release-20261222T220430Z-e4669d408240` on the host and GHCR | `sha256:e05a0c36f7f341f316999ae8f1526971e0833c9687c40e41b99fbb2013ea7238` |

## Verification

- The clean-worktree Release build had no warnings or errors, and all 693 tests passed. None of them covers HEAD.
- On live, all these files returned 200 to HEAD on en.magazedia.com and en.cinepedia.wiki, with no body and the same length as GET. On magazedia.com the main sitemap and robots.txt did too; the `/sitemaps/` files do not exist there and returned 404 to both.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches. The main sites returned 200 and `api/downloads` 401.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T220430Z-e4669d408240'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e05a0c36f7f341f316999ae8f1526971e0833c9687c40e41b99fbb2013ea7238'
```
