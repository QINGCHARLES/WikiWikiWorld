# Shorter titles on download pages

Production started `636707aeb92d6af7f91d26187fe767555c17edfe` at 04:00:39 UTC on December 23, 2026 (December 22 CST). Issue pages with a download are now titled "<issue> • Download PDF • <cover topics> • Magazedia" instead of "Download available · <issue> • <cover topics> • Magazedia - the magazine encyclopedia". The formats come from the filenames of the files offered, in page order ("Download PDF, ZIP"). Shared links use the same title without the site name. No schema change.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T035728Z-636707aeb92d` and `latest` | `sha256:14bcdc10d6a44480b74fd05e149e7dfc56fc64f24bc2a2cbf4db0222ac85a0d0` |
| Previous image (more editor's picks) | `rollback-before-release-20261223T035728Z-636707aeb92d` on the host and GHCR | `sha256:3fcb10d1b9b17b1635d7972bf0cdbd68643853812db19319e43381f64bbc1cc7` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 tests passed.
- In development, all 735 English issue pages with a download had the expected title and matching share title: 635 "Download PDF" and 100 "Download PDF, ZIP". The median length was 96 characters. Three magazine pages with downloads kept their normal titles.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese and Arabic home pages, the culture selector and Cinepedia returned 200; `api/downloads` returned 401.
- On live, six download pages had the new title; *Glamour* August 1968 (no download) and *Details* were unchanged.
- Not seen on a page: the Japanese and Arabic wording, because neither edition has a page with a download box yet. A speaker has not checked it.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T035728Z-636707aeb92d'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:3fcb10d1b9b17b1635d7972bf0cdbd68643853812db19319e43381f64bbc1cc7'
```
