# Terms of Use note on the sign-up page

Production started `f0112705503a82b02385d785731f04cb329c0799` at 07:29:41 UTC on December 23, 2026. No schema change.

- Under Create Account, `/Account/Register` says "By joining Magazedia, you agree to our Terms of Use." The link opens in a new tab so the form keeps what was typed. It shows only on sites that have a `/terms:` page (`RegisterModel.HasTerms`).
- Cinepedia and `wikiwikiworld.org` currently send sign-ups to Magazedia's form, so people joining from there see the Magazedia note.
- Saving an edit does not ask people to accept the terms. Existing accounts have not been asked either.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T072638Z-f0112705503a` and `latest` | `sha256:e869a82a73031607d22e02f1a2bfe4f94c1a04696c13dd729e9983732ff3f9f9` |
| Previous image (Terms and indexing) | `rollback-before-release-20261223T072638Z-f0112705503a` on the host and GHCR | `sha256:a12b314c0c256a4549fff416208fd9ade68ba6e65f382c9a9fc1a96801ea9d18` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 tests passed.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese and Arabic home pages, the culture selector, Cinepedia and `/terms:` returned 200; `api/downloads` returned 401.
- The live sign-up pages in English, Japanese and Arabic contained the note and its link, and the live stylesheet its styles. The layout was viewed on the development site only, at desktop and phone widths. No account was registered as a test.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T072638Z-f0112705503a'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:a12b314c0c256a4549fff416208fd9ade68ba6e65f382c9a9fc1a96801ea9d18'
```
