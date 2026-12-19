# Revision history contributor timeline

Production started `edc0aa3215e2e5ce3254505521edb7d6f81e05eb` at 17:24:42 UTC on December 19, 2026. The `codex/timeline-release` branch applies `797d101` from main to production revision `6765d7c`. Only the new timeline strings were added to the production Arabic and Japanese translations. The pending email and Turnstile changes stayed out of this release. No schema or configuration change was required.

The timeline shows one relative timestamp per revision, with the exact date on hover. Readers can review changes one passage at a time or open the full comparison. The shared relative time formatter now handles gaps between time units correctly.

## Verification

- Clean Release builds of both commits had zero warnings and errors. All 673 tests passed in each build.
- Dev browser checks covered desktop and mobile in light and dark modes, keyboard navigation, direct passage links, and JavaScript-disabled navigation.
- [Marie Claire France issue 784](https://en.magazedia.com/marie-claire-france-no-784-december-2017/history) returned 200. Opening and closing the first revision used two Datastar requests with one document load. The full comparison returned 200.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401.
- Production matched the release digest and revision, ran as UID 1654 with zero restarts, and logged no failures, critical errors or unhandled exceptions during verification.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T172123Z-edc0aa3215e2` and `latest` | `sha256:046792fdee60a97f80d891ac8dd07024aa0ca2e6e05e9d8551af86bee5be3b67` |
| Previous release | `rollback-before-release-20261219T172123Z-edc0aa3215e2` | `sha256:2821e9b5fd8587bb5132d18f48cbcbc7c394a369e07dca27ec66ca994a82d17f` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T172123Z-edc0aa3215e2'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:2821e9b5fd8587bb5132d18f48cbcbc7c394a369e07dca27ec66ca994a82d17f'
```
