# Firehose redesign and image previews

Production started `6765d7c8a817ca7e52e3f2d7f8bfc0e186d7cdd4` at 07:16:03 UTC on December 19, 2026. Branch `codex/firehose-release` applies the Firehose changes from `a50fb370ab7c809213eed77df96bc8cda88ce23a` to the previous production revision `d96f791`. The Arabic and Japanese resources retain production translations outside the Firehose changes. The unconfigured email and Turnstile changes remain outside this release. No schema change was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T071254Z-6765d7c8a817` and `latest` | `sha256:2821e9b5fd8587bb5132d18f48cbcbc7c394a369e07dca27ec66ca994a82d17f` |
| Previous release | `rollback-before-release-20261219T071254Z-6765d7c8a817` | `sha256:65396fea4cb0d8657d9c3cac4d45b81f3396748472962e1f971ac8296d6799f3` |

## Change

The feed groups edits by UTC day and puts filters and activity behind expandable controls. Titles open the corresponding revision. Image entries have a lazy-loaded thumbnail linked to that same revision. File selection follows the file page's current and historical upload rules.

## Verification

- The clean Release build had zero warnings and errors. All 663 tests passed.
- The production digest and revision matched. The container ran as UID 1654 with zero restarts and no logged failures.
- English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The downloads API returned 401. English, Arabic and Japanese Firehose pages returned 200.
- All 50 entries on the English Files feed had previews and title links matching their revision timestamps. The old per-entry actions were absent.
- The sampled Vogue France issue 962 file revision returned 200. Its 640-pixel preview initially returned the display-size fallback redirect. The original JPEG and the completed AVIF both returned 200.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T071254Z-6765d7c8a817'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:65396fea4cb0d8657d9c3cac4d45b81f3396748472962e1f971ac8296d6799f3'
```
