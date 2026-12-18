# Six-page double-sided issue fold-outs and Paper Tab controls

Production started `6b402fc2ecc8ee9eee1e86feb07ed8014021d9e8` (isolated release branch `release/double-foldouts` from `2ca4fc48fe4071c6165034123d56bd1f1521ee08`, matching `main` commit `6394537181d6bebab86f362952035d2fa5a42796` without the unconfigured Email/Turnstile commit `f31b84c`) on December 18, 2026 at 20:50:30 UTC (14:50:30 CST). No schema or image conversion was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261218T205030Z-6b402fc2ecc8` and `latest` | `sha256:79b141e6dd55c6f1709c425068fcf2b9e298693822e369c1c3a5854d2ec275be` |
| Previous release | `rollback-before-release-20261218T205030Z-6b402fc2ecc8` | `sha256:1669ea530b7900e69892481a34a9a9b7d30f90bb4b31633747a742070a227198` |

## Verification

- Built and tested clean worktrees of both `6394537` and `6b402fc` in `Release`. Zero warnings, zero errors; all 662 .NET tests passed.
- An initial attempt to deploy `main` (`6394537`) failed startup DataAnnotations validation because `f31b84c` requires `Email:ApiKey`, `Turnstile:SiteKey`, and `Turnstile:SecretKey`, which are not yet configured on the production host. Immediately rolled back to `sha256:1669ea530b7900e69892481a34a9a9b7d30f90bb4b31633747a742070a227198`, then built and deployed the isolated `6b402fc` release.
- Verified running digest, revision `6b402fc2ecc8ee9eee1e86feb07ed8014021d9e8`, UID 1654, zero restarts, and no log errors. English, Japanese, and bare-domain Magazedia, English Cinepedia, and `/playboy-usa-winter-2026-2027` returned 200; `/api/downloads` returned 401.
- Updated `pages-of-playboy-usa-winter-2026-2027` on production with `Foldouts=70-72,73-75,106-108,109-111,144-146,147-149` (`Warnings: []`).
- Published `wiki:issue-pages` via `python scripts/check_wiki_docs.py prod --publish` (27/27 help pages current).
- Verified `https://en.magazedia.com/playboy-usa-winter-2026-2027#preview` in the browser: all three six-page fold-out mats (`Pages 70–75`, `Pages 106–111`, `Pages 144–149`) expand cleanly side-by-side with neutral Paper Tabs and inward-pointing chevrons when unhovered, zero console errors, and zero failed network requests.

## Rollback

The previous parser rejects paired overlapping `Foldouts=` ranges (`70-72,73-75`). Before reverting, remove `Foldouts=` from any File article using paired six-page ranges (such as `pages-of-playboy-usa-winter-2026-2027`).

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261218T205030Z-6b402fc2ecc8'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1669ea530b7900e69892481a34a9a9b7d30f90bb4b31633747a742070a227198'
```
