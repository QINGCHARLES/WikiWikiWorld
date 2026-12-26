# Footer browse row

Production started `e6bf13bed93874d9d84bb21982a6fe89b373988a` at 04:53:01 UTC on December 26, 2026. English Magazedia's footer opens with links to 12 main genres, Complete Runs, Nearly Complete Runs and the sitemap's categories page. The other language editions and sites have no such row. No schema or configuration changes were required.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Footer browse row | `release-20261226T044939Z-e6bf13bed938` and `latest` | `sha256:e80a0050057920f1656014c6d9951828937a72f1e192fc2ecb80fae07b7a9761` |
| Previous | `rollback-before-release-20261226T044939Z-e6bf13bed938` on the host and GHCR | `sha256:140999a98623d8948c610abafd348a91eecd09a93ef0d7fe81cbc6a5bef6061b` |

## Verification

- The clean Release build had zero warnings and errors. All 693 tests passed.
- The running image and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- The row appeared on the English home page, `/category:music`, an issue page and a 404 page. It did not appear on the Japanese or Arabic editions, the culture selector or English Cinepedia, which all returned 200. The downloads API returned 401, as expected.
- All 15 links returned 200.
- Nothing overflowed sideways, on production at 1280 and 390 pixels or in development at 800 and 320. At 320 pixels three long names wrap.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261226T044939Z-e6bf13bed938'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:140999a98623d8948c610abafd348a91eecd09a93ef0d7fe81cbc6a5bef6061b'
```
