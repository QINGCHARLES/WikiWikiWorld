# Pull-quote citations release, 2026-11-29

Deployed at 11:23 a.m. CST from commit `581f38895a92` using the .NET 11 Linux x64 chiseled image. The release moved citation markers beside the pull-quote attribution.

| Image | Registry tag | Digest |
| --- | --- | --- |
| Reverted release | `release-20261129T171936Z-581f38895a92` | `sha256:17875d1c18110ecda0f55829a9510b08017a1b83e6f3bc24dfc02d0ff97e360b` |
| Production after rollback | `rollback-before-release-20261129T171936Z-581f38895a92` and `latest` | `sha256:23caeecc0e9c384d265a9c42f8c59dd7a7e3c41c8f78c8edbe85067a8f796974` |

## Verification

- All 481 Release tests and `python scripts/localization.py check` passed. The tests cover same-line and next-line citations, multiple sources, reused sources, quotes without attribution, and a blank line or prose breaking the association.
- The packaged image served the 032c article over HTTPS with disposable data as UID 1654. The production container started as UID 1654 with zero restarts and no application errors in its startup and smoke-test logs.
- Chromium verified the placement of †7 and †28 and followed each citation to the bibliography and back, on local and production at 1366 px and 375 px, and at 375 px with JavaScript disabled. The live article source hash and all 53 forward links and 53 backlinks matched the pre-release values.
- Production HTTPS checks passed for all four sites, Magazedia's Arabic and Japanese homepages, the Magazedia culture selector, the Inked article, and the missing-article 404.
- The pull-quote help page was published as revision 2772. A fresh `python scripts/check_wiki_docs.py prod` reported 22 Current, zero Behind, zero Missing, and zero Edited on site.

## Rollback

Rolled back on November 29 after a cited pull quote in 032c № 14 inherited the black background and float of article sidebars. Chromium verified the restored layout at 1366 px and 375 px. The production container ran as UID 1654 with zero restarts and no application errors during verification.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T171936Z-581f38895a92'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:23caeecc0e9c384d265a9c42f8c59dd7a7e3c41c8f78c8edbe85067a8f796974'
```

The rollback did not require a schema change. All 479 Release tests passed. The previous pull-quote help text was republished as revision 2776, and the production help check reported 22 Current, zero Behind, zero Missing, and zero Edited on site.
