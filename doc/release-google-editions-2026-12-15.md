# Google Favorites edition links

Production started commit `ae76c7ca6409c902e7cf9534d0fcccf59356438f` at 2026-12-16 05:02:51 UTC. Only the Google Favorites partial changed. The [original release](release-google-footer-2026-12-15.md) linked to language selectors that lack publication content.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261216T045939Z-ae76c7ca6409` and `latest` | `sha256:83aa0d2a8d30f68969464bf3e331d06cd809438a4cc75af68dd11a4db29feab9` |
| Previous release | `rollback-before-release-20261216T045939Z-ae76c7ca6409` | `sha256:9a13e020da8d7ef18d640ea770e39b320014d3e02ec3c8cabd9c17d94b30ced1` |

## Verification

- Clean Release build with zero warnings or errors. All 635 tests passed.
- Chromium loaded all seven content home pages with HTTP 200. Each footer click requested Google Favorites with the current host as the query value on English, Arabic and Japanese Magazedia, English Cinepedia, Fanfare, CRTR and Makers. The browser intercepted requests before Google received them. Publisher eligibility was not tested.
- Production matched the release digest and revision, running as UID 1654 with zero restarts and no startup errors in the logs. The Magazedia selector returned 200 and the unauthenticated downloads API returned 401.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261216T045939Z-ae76c7ca6409'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:9a13e020da8d7ef18d640ea770e39b320014d3e02ec3c8cabd9c17d94b30ced1'
```
