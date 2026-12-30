# RIS exports from former article addresses

Commit `86fdb468f46087e038f3bcc63df396043b32ef4e` started at 08:35:56 UTC on 30 December 2026. No schema changes.

The old Vogue (UK) Early March 1960 issue address redirected citation requests to a regular HTML page after a merge. The citation handler now adds the handler name and validated kind to the resolved target. It preserves the redirect status and section fragment. Ordinary page links keep their previous behavior.

| Image | Tag in ghcr.io/qingcharles/wikiwikiworld | Digest |
| --- | --- | --- |
| Release | `release-20261230T083158Z-86fdb468f460` and `latest` | `sha256:f2018a29aef3440893d2161b0f1371d1013e72cf6eaa2e78686f0c9eed61a853` |
| Previous | `rollback-before-release-20261230T083158Z-86fdb468f460` | `sha256:a7438bb213605ea595caa901d74917a88b1d9e7f7821ae87c7bd4ab88a5acbcf` |

## Verification

- New page and issue tests first reproduced the missing parameters on a redirect to a section. All 25 redirect tests then passed. A clean Release build had zero warnings and errors and all 743 tests passed.
- Following [the old issue link](https://en.magazedia.com/vogue-uk-early-march-1960?handler=citation&kind=issue) returned a magazine RIS record for the March 1960 article with the Early March designation. The page export returned a web record pinned to revision timestamp `20261227022520291639`. The pre-merge timestamp `202612260635282225374` still exported its original title for both kinds. A truncated timestamp returned 404.
- The live container ran as UID 1654 with zero restarts. No failure, critical or unhandled exception markers appeared. Both Magazedia home pages tested, the language selector and English Cinepedia returned 200. The private downloads API returned 401 without authentication. All ten licensed font files matched the prior image and returned 200. Cinepedia did not reference them.
- All 548 former issue addresses in the English snapshot with a direct issue redirect kept the issue export request and reached the expected redirect target. A sample of 23 also passed plain HTML and page export redirect checks. Both types of RIS file were checked at those 23 destinations.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261230T083158Z-86fdb468f460'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a7438bb213605ea595caa901d74917a88b1d9e7f7821ae87c7bd4ab88a5acbcf'
```
