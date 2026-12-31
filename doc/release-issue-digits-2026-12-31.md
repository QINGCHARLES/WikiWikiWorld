# Issue numbers across keyboards

Commit `fd8bb64c8bb186cc1bfc321ceeab53b05996e7b4` shipped on 31 December 2026. No schema, article, resource or URL changes.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Search | `release-20261231T075057Z-fd8bb64c8bb1` and `latest` | `sha256:19e996004531ad07f5a39dc77cc285ed2be28f41bb9ce7f6927c6ac733a76761` |
| Previous release e41b3fb | `rollback-before-release-20261231T075057Z-fd8bb64c8bb1` | `sha256:1d74ce024551310012a578a4a6fd0fe01ce7a1f1542a79e2577552f139e8047c` |

## Behaviour and verification

A reader can look up Cinefex 127 using １２７, ١٢٧ or ۱۲۷. SQLite GLOB patterns match individual digits in numbered titles and numeric tokens. Download search compares a temporary spelling of the title. Results retain the original title. Highlighting matches before HTML encoding. A pasted numbered title in downloads now respects the end of the issue number.

A clean Release build had zero warnings and errors. All 758 tests passed. Tests cover reverse lookups, literal wildcard characters, punctuation, HTML encoding, counts and adjacent numbers, decimals and ranges. In a separate three-language local fixture, 12 of 16 queries previously found the issue on each surface. All 16 now did so. The two groups of linked pages kept their canonical and alternate links and cover identities at 390 and 1366 px. Japanese and Arabic production articles remain untested because neither edition had any.

Before release only the ASCII example returned the target on the live English search and suggestions. All four now rank [Cinefex 127](https://en.magazedia.com/cinefex-no-127-october-2011) first on both and in downloads. The first three paths were unchanged across 34 earlier full and suggestion checks. Five download checks matched their baselines. Both other edition homepages retained their alternates, searches remained noindex and the English-only Cinefex path returned 404.

The container started at 07:54:46 UTC as UID 1654 with zero restarts. All ten licensed fonts matched the release inputs and responded with HTTP 200. The first observed name-and-date lookup took 9.20 seconds, its immediate repeat 2.70 seconds and a later lookup 1.73 seconds. These are individual observations. Separate live checks across all three surfaces placed １９８４ #１０, ١٩٩٤ #٢٩ and Cinefex - № １２７ first for their respective issues. Cinefex １２ found issue 12 without returning 127.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T075057Z-fd8bb64c8bb1'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1d74ce024551310012a578a4a6fd0fe01ce7a1f1542a79e2577552f139e8047c'
```
