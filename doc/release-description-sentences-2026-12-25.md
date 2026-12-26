# Search descriptions no longer stop at abbreviations

Production started `5ed1757efd6c7832ea77c996fb516c410e2f401b` at 03:35:40 UTC on December 26, 2026. An article without a `{{ShortDescription}}` uses its opening sentence as its search description. That sentence no longer ends at an abbreviation ("Vol.", "No.", "Nr."), initials, a stop inside quotation marks or brackets, or a short title such as "Bang!". When a stop is ambiguous the text runs on. No schema or configuration changes were required.

Before the deployment, the 575 live articles that were cut off gained a `{{ShortDescription}}` through the API as MaggieTheBot, with the reason "Add a short description". Those edits are content, so an image rollback does not undo them.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Description sentences | `release-20261226T033157Z-5ed1757efd6c` and `latest` | `sha256:140999a98623d8948c610abafd348a91eecd09a93ef0d7fe81cbc6a5bef6061b` |
| Previous | `rollback-before-release-20261226T033157Z-5ed1757efd6c` on the host and GHCR | `sha256:1dad7bf0bebbf5e0681f8225bf72b20a14b9c49b7e9350163ab5334dd865faad` |

## Verification

- The clean Release build had zero warnings and errors. All 693 tests passed.
- The old and new code were compared on the 5,664 live articles that had no `{{ShortDescription}}`. The differences were reviewed and none was worse.
- The running image and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- English and Japanese Magazedia, the culture selector, English Cinepedia and `/category:music` returned 200. The downloads API returned 401, as expected.
- `/the-new-york-review-of-books-vol-73-no-4-12-march-2026` was described as "The New York Review of Books - Vol." before the swap and by its whole opening sentence after it. Two other new articles changed the same way.
- All 575 edited articles differed from their previous revision only by the added line.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261226T033157Z-5ed1757efd6c'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1dad7bf0bebbf5e0681f8225bf72b20a14b9c49b7e9350163ab5334dd865faad'
```
