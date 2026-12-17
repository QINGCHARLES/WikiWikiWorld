# Admin user contribution counts

Production started `2ca4fc48fe4071c6165034123d56bd1f1521ee08` at 21:04:51 UTC on December 17, 2026. The release applies main commit `12a7b9e` to the previous production revision `3bc8dfc`, keeping unreleased account changes out of production. No schema change was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `undefined` and `latest` | `sha256:1669ea530b7900e69892481a34a9a9b7d30f90bb4b31633747a742070a227198` |
| Previous release | `rollback-before-undefined` | `sha256:bb0ec617a324233efcc667b4e3e7caf52745f7afc2a447f44eca84a9645b7019` |

## Verification

- The clean Release build completed with zero warnings and errors. All 653 tests passed, including SQLite checks for site filtering, historical revisions, user pages and accounts with no edits.
- In development, the release build opened the selected user's contribution list from a desktop card with four contributions and a mobile sheet with zero.
- Production matched the release digest and revision, with UID 1654, writable data mount, zero restarts and no logged failures. English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The downloads API returned 401.
- The live Users page redirected anonymous visitors to sign-in with the correct return URL. [MaggieTheBot’s contribution list](https://en.magazedia.com/@MaggieTheBot/contributions) returned 200 with the expected title. Authenticated card interaction was tested only in development.
- All 27 pages were Current in `python scripts/check_wiki_docs.py prod`.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-undefined'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:bb0ec617a324233efcc667b4e3e7caf52745f7afc2a447f44eca84a9645b7019'
```
