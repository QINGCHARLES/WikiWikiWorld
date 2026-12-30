# Full Lyon fonts, curly quotes and lighter citations

Commit `38308e20fb618ef3783a0b5c50ebb436cb466b6c` started at 06:30:44 UTC on 30 December 2026. No schema change.

Magazedia pages use the licensed Lyon web fonts, split into Latin and Greek/Cyrillic files. English articles, titles, subtitles and home page cards show curly quotes; stored text is unchanged. Citation marks are lighter and runs of them stay on one line. The column width is now set in em. Other wikis keep the cut-down Lyon files, because the licence covers magazedia.com and its subdomains only.

The ten font files are not in the commit. They were added to the build context as [deploying.md](deploying.md) step 4 describes.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261230T062539Z-38308e20fb61` and `latest` | `sha256:990652757c947675c4ead2dd316a937bb831604bfda07c893aec53a4d209a2e0` |
| Previous | `rollback-before-release-20261230T062539Z-38308e20fb61` | `sha256:147b13a21ccaa918e336f9b15f80ff6a4bcd24fadf4a3f430f0f9f75a0830efb` |

## Verification

- The clean Release build had no warnings or errors, and all 738 tests passed. On 175 development pages with quotes in a title or subtitle, no straight quote was left in either.
- Before the swap, the image held all ten font files and the intended revision. Afterward the container reported UID 1654 and zero restarts, with no failure, critical or unhandled entries in the log.
- English and Japanese Magazedia, the bare domain and English Cinepedia returned 200, the unauthenticated downloads API 401 and the development-only comparison page 404.
- In a browser, the live Compute!'s Gazette page loaded five Latin Lyon files and no Greek/Cyrillic ones. Its title and text showed curly quotes, its logo drew, and nothing overflowed at 1,024 or 375 pixels. Cinepedia referenced only the cut-down files.
- Font files are cached for a year under fingerprinted names and send no cross-origin permission, so browsers refuse them on other sites.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T062539Z-38308e20fb61'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:147b13a21ccaa918e336f9b15f80ff6a4bcd24fadf4a3f430f0f9f75a0830efb'
```

## Follow-up: footer apostrophes

Commit `d4531b94e5cbb1912b1826789644569e2bb44828` started at 07:08:13 UTC on 30 December 2026 as `release-20261230T070330Z-d4531b94e5cb` (`sha256:e154d19d5cb6d47b8ec3f55afb346824e11b0a5c053a5ced7a493f4968b761d0`). It curls the apostrophes in the footer's description and its “Women’s Interest” link. All 738 tests passed, the image held the ten fonts, and the live footer, status codes and log were checked as above.

To return to the first typography release:

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T070330Z-d4531b94e5cb'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:990652757c947675c4ead2dd316a937bb831604bfda07c893aec53a4d209a2e0'
```
