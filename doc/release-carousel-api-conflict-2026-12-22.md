# Talk carousel and API edit conflicts

Production started `7532d6e004af64a5abe66ed153dfa62569644cbd` at 20:27:06 UTC on December 22, 2026, the next release after [account forms on each site](release-sign-in-on-each-site-2026-12-22.md). No schema change.

- The home page's Talk carousel goes round without rewinding.
- `PUT api/article/{slug}` accepts an optional `ExpectedRevisionId` and answers 409 when the article has changed since. Without it, updates work as before.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261222T201847Z-7532d6e004af` and `latest` | `sha256:9b299fca8591d9f08d9670ccb24038e14bca10611bf8898d24fd8c3968dcc929` |
| Previous image (forms on each site) | `rollback-before-release-20261222T201847Z-7532d6e004af` on the host and GHCR | `sha256:ba0f276c38bd2e6c3967beefe3de0f6ad83b513bdabd027ac21519e72b322e3b` |

## Verification

- The clean-worktree Release build had no warnings or errors, and all 693 tests passed, including one for a stale edit.
- In headless Chrome, at desktop and phone widths, the carousel passed both ends and twelve quick clicks and came to rest on the right conversation.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches. The main sites returned 200 and `api/downloads` 401.
- The API conflict answer was not exercised on live.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T201847Z-7532d6e004af'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ba0f276c38bd2e6c3967beefe3de0f6ad83b513bdabd027ac21519e72b322e3b'
```
