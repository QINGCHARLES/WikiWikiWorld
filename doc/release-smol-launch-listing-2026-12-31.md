# Smol Launch in the home page directory listings

Production started `e41b3fb8f10179cec4e8a30b2058124c0a64d7bc` at 07:27:26 UTC on 31 December 2026. No schema change was required.

The "Directory listings" pop-up in English Magazedia's home page footer gained an eleventh link, to Smol Launch. The commit is based on `origin/main` (`7535720`), which contains the previous production commit `af5a224`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Smol Launch listing | `release-20261231T072351Z-e41b3fb8f101` and `latest` | `sha256:1d74ce024551310012a578a4a6fd0fe01ce7a1f1542a79e2577552f139e8047c` |
| Previous production | `rollback-before-release-20261231T072351Z-e41b3fb8f101` on the host and GHCR | `sha256:4cc864b8435f5f304e85093f5aecd384ded954bb5512bbe56ce6ebcd9e31496a` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 751 tests passed. No test covers the listings themselves.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- The live home page has the panel and the Smol Launch link. `/?category=music`, `/?downloads=1`, `/about:`, `/category:music`, Japanese Magazedia, the culture selector and English Cinepedia returned 200 without it. The anonymous downloads API returned 401. The licensed fonts are linked.
- The panel was opened on the live site at desktop width. Phone width was checked on development only.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T072351Z-e41b3fb8f101'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4cc864b8435f5f304e85093f5aecd384ded954bb5512bbe56ce6ebcd9e31496a'
```
