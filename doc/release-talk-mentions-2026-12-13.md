# Talk mentions, December 13, 2026

Production started commit `88ea6218f51f2ea2ec7d668b45295f8815543234` at 12:04:27 a.m. CST on December 13 (06:04:27 UTC). The release applies the [mentions change](notifications-plan.md#2-add-public-mentions) from `2fe22ab` to the previous production revision `bf204138ebf4ca5d347b48844d3edf7932674ad5` and its release record. Development prototypes and sample data stayed out of the image.

Talk topic bodies and replies support username suggestions and profile links. New posts can alert up to ten distinct mentioned contributors. Thread mutes and independent preferences apply before a reply takes priority over a mention. The inbox includes a Mentions filter. The existing notification schema supports both kinds, so this release required no schema change or backfill.

## Verification

- The clean Release build produced zero warnings and errors. All 626 application tests and 14 deployment tests passed. JavaScript syntax and localization checks passed with zero missing or empty translations.
- Signed-in development checks covered completion, preview links, opening an alert at the exact post, read state and independent preference changes. Posting and delivery checks used a disposable SQLite copy. No production test posts were created.
- English and Japanese Magazedia, the language selector and English Cinepedia returned 200. The downloads API returned 401. The [Cinefex Talk index](https://en.magazedia.com/cinefex-no-19-november-1984/talk) and [existing thread](https://en.magazedia.com/cinefex-no-19-november-1984/talk/missing-page) returned 200 with both post anchors intact on the thread.
- The Mentions filter and notification settings redirected anonymous visitors to sign-in with the requested return paths. Anonymous suggestion requests returned the site's 404 page without account data. The live Talk script and composer stylesheet matched the Git release archive byte for byte.
- The container ran the release digest and revision as UID 1654 with a writable data mount, zero restarts and no failure, critical or unhandled exception lines.
- The [formatting guide](https://en.magazedia.com/wiki:formatting) gained a section on Talk mentions. The production help check reported all 26 pages current after publication.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T060059Z-88ea6218f51f` and `latest` | `sha256:4286b2fd6c51732f76f0936a4352e1689c600410322876a201f6e9bc59630dfc` |
| Previous release | `rollback-before-release-20261213T060059Z-88ea6218f51f` | `sha256:69e23fd16bc36c880e246b4827b1d185fc12b8afb0654d1b18bd35870259c6fb` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T060059Z-88ea6218f51f'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:69e23fd16bc36c880e246b4827b1d185fc12b8afb0654d1b18bd35870259c6fb'
```

Keep the database and its receipts. The previous build stops delivering new mentions and displays existing mention receipts with reply wording. If rolling back, also reconcile the formatting guide with the change in behavior.
