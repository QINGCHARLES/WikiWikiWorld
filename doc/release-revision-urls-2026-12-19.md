# Revision comparison links

Production started `da76f5165468f5090c1c8b026abce5262228828c` at 17:52:51 UTC on December 19, 2026. Branch `codex/revision-urls-release` applies `e1ec436` to the running revision `edc0aa3`. No database or host changes were needed.

UTM Eraser removed the required `from` key. Comparisons now use `fromrevision`, `torevision` and `passagenumber`. Intact older URLs remain readable. When Datastar finishes without displaying the requested passage, the timeline follows the ordinary link.

## Verification

- Both clean Release builds finished with zero warnings and errors. All 673 tests passed in each.
- Dev Chrome checks simulated removal of the exact `from` parameter with JavaScript enabled and disabled. Comparison links, passage navigation, the full comparison form, source view and old bookmarks worked. Empty, failed and interrupted fragment requests fell back to normal navigation.
- On [Runway](https://en.magazedia.com/runway-fictional-magazine/history), the same simulated filter removed no keys. Comparisons 2472 to 3331 and 13232 to 74366 opened and closed, including a passage change, in five Datastar requests and one document load. An intact legacy URL opened passage 2.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. Anonymous downloads returned 401. The running digest and revision matched, with UID 1654, zero restarts and no logged failures during verification.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T174952Z-da76f5165468` and `latest` | `sha256:1fd21ccb9a4a58c6dee231786471fdaa43c4af9c31eb491c17357cb06d1ca409` |
| Previous release | `rollback-before-release-20261219T174952Z-da76f5165468` | `sha256:046792fdee60a97f80d891ac8dd07024aa0ca2e6e05e9d8551af86bee5be3b67` |

## Rollback

Rollback restores the old parameter names. Links using the new names will no longer select a comparison.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T174952Z-da76f5165468'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:046792fdee60a97f80d891ac8dd07024aa0ca2e6e05e9d8551af86bee5be3b67'
```
