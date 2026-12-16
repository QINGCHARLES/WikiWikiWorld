# Google Favorites footer button

Production started commit `10768f15569b7f456d04bb613cc3c128a0c22ddd` at 2026-12-16 02:50:37 UTC. The release applies only the footer changes from `47e576b` to production revision `c75130c`. No schema changes were needed.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T024731Z-10768f15569b` and `latest` | `sha256:9a13e020da8d7ef18d640ea770e39b320014d3e02ec3c8cabd9c17d94b30ced1` |
| Previous release | `rollback-before-release-20261216T024731Z-10768f15569b` | `sha256:35056f684824f8cb20efa58ec67e465f1a86c5950dddd4d88afbbc8550525514` |

## Verification

- The clean Release build had zero warnings and errors. All 635 tests passed.
- The running image matched the release digest and revision. UID was 1654 with zero restarts and no failures, critical errors or unhandled exceptions in startup logs.
- Live Chromium checks found one Google Favorites link with the correct public domain, gold hover star and visible keyboard focus on English Magazedia at 1440 and 320 px, Japanese and Arabic Magazedia at 320 px, and Cinepedia, CRTR and Fanfare at 375 px. Each page returned 200. No Google account preferences were changed.
- Bare-domain Magazedia returned 200 and unauthenticated requests to the downloads API returned 401.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T024731Z-10768f15569b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:35056f684824f8cb20efa58ec67e465f1a86c5950dddd4d88afbbc8550525514'
```
