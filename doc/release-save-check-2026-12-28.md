# Saves that would show raw code are refused

Production started `66936eaa4b6f1bc8b15281b093d5d69775ca4997` at 17:45:13 UTC on December 28, 2026. No schema change was required.

The editor and the article API now refuse text with an unreadable contents or credits box, a directive left as text, or a box that never closes. The API answers 400 and names the line. The editor shows the same message and keeps the draft. Directives in code spans are still allowed.

This release holds only the save check. The File page type rule in local commit `2e1a003` is not part of it.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Save check | `release-20261228T174127Z-66936eaa4b6f` and `latest` | `sha256:e8a5f596b554193d68ddb50e69500e0bd52473407c604fbc0bd17897dd016bad` |
| Previous production | `rollback-before-release-20261228T174127Z-66936eaa4b6f` on the host and GHCR | `sha256:5e57c4cb4d1241710b664beb7d19251255343640ed65539b430f3f5d3ffd10eb` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 705 tests passed.
- Before release, a scan of 38,353 current articles on the development site flagged 11, all of them broken. The editor form and the API were tested there.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector and English Cinepedia. Anonymous access to the downloads API returned 401.
- On production, API updates to an address with no article returned 400 for an unknown directive and for an unclosed box, each naming the line. Good text passed the check and returned 404 for the missing article. Nothing was saved. The editor form was not tested on production.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T174127Z-66936eaa4b6f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:5e57c4cb4d1241710b664beb7d19251255343640ed65539b430f3f5d3ffd10eb'
```
