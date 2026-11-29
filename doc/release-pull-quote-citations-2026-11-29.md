# Pull-quote citations release, 2026-11-29

Deployed at 11:23 a.m. CST from commit `581f38895a92` using the .NET 11 Linux x64 chiseled image. A standalone pull quote followed by citations in the same Markdown paragraph now shows their markers beside its attribution. The renderer reuses the numbered citations and backlinks. Existing article revisions render with the fix after deployment.

| Image | Registry tag | Digest |
| --- | --- | --- |
| Production | `release-20261129T171936Z-581f38895a92` and `latest` | `sha256:17875d1c18110ecda0f55829a9510b08017a1b83e6f3bc24dfc02d0ff97e360b` |
| Rollback | `rollback-before-release-20261129T171936Z-581f38895a92` | `sha256:23caeecc0e9c384d265a9c42f8c59dd7a7e3c41c8f78c8edbe85067a8f796974` |

## Verification

- All 481 Release tests and `python scripts/localization.py check` passed. The tests cover same-line and next-line citations, multiple sources, reused sources, quotes without attribution, and a blank line or prose breaking the association.
- The packaged image served the 032c article over HTTPS with disposable data as UID 1654. The production container started as UID 1654 with zero restarts and no application errors in its startup and smoke-test logs.
- Chromium verified the placement of †7 and †28 and followed each citation to the bibliography and back, on local and production at 1366 px and 375 px, and at 375 px with JavaScript disabled. The live article source hash and all 53 forward links and 53 backlinks matched the pre-release values.
- Production HTTPS checks passed for all four sites, Magazedia's Arabic and Japanese homepages, the Magazedia culture selector, the Inked article, and the missing-article 404.
- The pull-quote help page was published as revision 2772. A fresh `python scripts/check_wiki_docs.py prod` reported 22 Current, zero Behind, zero Missing, and zero Edited on site.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T171936Z-581f38895a92'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:23caeecc0e9c384d265a9c42f8c59dd7a7e3c41c8f78c8edbe85067a8f796974'
```

The application release has no schema change. If the rollback stays in production, restore the previous pull-quote authoring help and prompt together.
