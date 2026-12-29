# Bare search page title

Production started `ed8ca49b684d054f823ebc734187747fb72adcea` at 01:35:15 UTC on December 29, 2026. No schema change was required.

The bare search page (`/search:`) now uses the existing localized `Search articles` resource key as its `<title>` (`Search articles • Magazedia` on English sites), while keeping `<meta name="robots" content="noindex">` unchanged. Rebased cleanly onto `origin/main` (`e8636c4`).

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Search page title | `release-20261229T013201Z-ed8ca49b684d` and `latest` | `sha256:91387188a09cb16913b14a94c831b2c8c8785a4c1731bd24da6132df002bec8b` |
| Previous production | `rollback-before-release-20261229T013201Z-ed8ca49b684d` on the host and GHCR | `sha256:db586ea19f7807eaf514493db8a8adca3f71d0dfc8b5e1406237cea38b75ab67` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 714 tests passed.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector and English Cinepedia. Anonymous access to the downloads API returned 401.
- Live `https://en.magazedia.com/search:` returned 200 with `<title>Search articles • Magazedia</title>` and `<meta name="robots" content="noindex">`.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T013201Z-ed8ca49b684d'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:db586ea19f7807eaf514493db8a8adca3f71d0dfc8b5e1406237cea38b75ab67'
```
