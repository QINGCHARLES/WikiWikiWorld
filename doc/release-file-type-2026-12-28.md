# File pages keep their type

Production started `bb008cff8abf86c82df8e2e6208486cebc1f2c96` at 17:50:42 UTC on December 28, 2026. No schema change was required.

A File page may now only stay a File or become a Redirect, in the editor and the API. This is the only application change since the previous production revision `66936eaa4b6f`; the rest of the merge is documentation, `scripts/trace_masthead.py` and the development-only tools under `tools/`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| File page types | `release-20261228T174526Z-bb008cff8abf` and `latest` | `sha256:b086ad9cc3f9cc2b041d6917a830707792d39f82b33f701796075947b8c55f53` |
| Previous production | `rollback-before-release-20261228T174526Z-bb008cff8abf` on the host and GHCR | `sha256:e8a5f596b554193d68ddb50e69500e0bd52473407c604fbc0bd17897dd016bad` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 705 tests passed; none covers the new rule directly.
- On the development site, the API refused to change a File page to an Article, refused text holding an unknown directive, and accepted an ordinary File save. The editor's shortened type list was not viewed.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector, English Cinepedia and a File page. Anonymous access to the downloads API returned 401. No save was attempted on production.
- `scripts/check_wiki_docs.py prod` reported all 28 pages Current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261228T174526Z-bb008cff8abf'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:e8a5f596b554193d68ddb50e69500e0bd52473407c604fbc0bd17897dd016bad'
```
