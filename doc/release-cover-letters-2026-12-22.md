# Covers with accented and non-Latin letters

Production started `8982a5af7a90c894cb88a1026a950fd5f17e3239` at 22:59:59 UTC on December 22, 2026. No schema change.

Image and page references, such as `CoverImage=file:cover-of-grøss-vol-1`, lost every letter outside a–z before the lookup, so the file was never found. `SlugHelper.NormalizeReference` now keeps letters of every script. Talk addresses still use `GenerateSlug`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261222T225644Z-8982a5af7a90` and `latest` | `sha256:1573bf8e2831f032dfcfb6e95914795c63944575663d4447563906e6a064dc24` |
| Previous image (stored references) | `rollback-before-release-20261222T225644Z-8982a5af7a90` on the host and GHCR | `sha256:ba90b37dc885385bc1ef85f9c228e733537229be88ca07ebefcbd06a344b6eb4` |

## Verification

- Of 60,121 references on production, three contain such letters. All three were broken and now resolve: the GRØSS Vol. 1 cover, and issue tiles on `/gross` and `/markedsforing`.
- Locally, 60 other pages with covers, grids, headers or page sheets showed the same images before and after. All 693 tests passed.
- On live, both magazine pages and the issue showed no missing image and the cover loaded. The main sites answered, with zero restarts and no failures in the log.
- `backfill-references --apply` corrected the one stored row.

## Covers still missing

Checked the same day; these need images, not code:

- No file exists for `runway-magazine-fall-2022-new-york`, `runway-magazine-fall-winter-2022-fashion-photography`, `runway-magazine-spring-summer-2022-dior-ready-to-wear` and `runway-magazine-spring-summer-2022-paris`.
- `cover-of-the-new-yorker-september-29-2025` was saved as an ordinary article, not a File article.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T225644Z-8982a5af7a90'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ba90b37dc885385bc1ef85f9c228e733537229be88ca07ebefcbd06a344b6eb4'
```
