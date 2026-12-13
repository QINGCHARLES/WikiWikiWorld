# Pull quote marks, December 13, 2026

Production started commit `d1eeb5c059168691a1a424487a3f78dbb2c534fb` at 18:11:49 UTC (12:11:49 p.m. CST). The release applies the pull quote change from `d5a352a` on main to the mobile footer release and its deployment record. Development prototypes on main stayed out of the image. No schema or host configuration changes were required.

Pull quotes hang their curly quote marks outside the text. Each mark is its own zero-width inline box that the glyph overflows, leftward for the opening mark and rightward for the closing one, so every centred line is centred on its words. Before, the marks counted toward the line width and pushed the first line right and the last line left by about half a mark. The marks are still characters in the HTML, so copied quotes keep them.

## Verification

- The clean Release build had zero warnings and errors. All 626 application tests and 14 deployment tests passed.
- On the live [GQ article](https://en.magazedia.com/gq) both pull quotes render their marks as hanging inline boxes, and the closing mark stays on the last line beside the final word. Every line of the first quote measured 0px from the paragraph's centre. In development the second quote also measured 0px on every line, and a 375px-wide layout had no horizontal overflow.
- The [production stylesheet](https://en.magazedia.com/css/components/pullquote.ass3nhu19v.css) matched the release archive byte for byte.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The anonymous downloads request returned 401.
- The production revision and image digest matched the release. The container ran as UID 1654 with writable data and certificate mounts, zero restarts and no failure, critical or unhandled exception lines in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T180814Z-d1eeb5c05916` and `latest` | `sha256:e519e05d5842573a147faf927097d12588637e714bef841036e99a8fb8901ae3` |
| Previous release | `rollback-before-release-20261213T180814Z-d1eeb5c05916` | `sha256:99d94bbda06b7143eaa70a3c1c5b88660f04da807da519a5181a138f556cd3b9` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T180814Z-d1eeb5c05916'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:99d94bbda06b7143eaa70a3c1c5b88660f04da807da519a5181a138f556cd3b9'
```
