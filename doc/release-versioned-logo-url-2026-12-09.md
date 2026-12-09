# Versioned header logo URL, December 9, 2026

Production started commit `d7c198b64ed7` at 3:01 p.m. CST on December 9 (21:01 UTC).
The release uses the existing database schema.

- The header logo links `/sitefiles/{site}/logo.svg?v=<hash>`, where the hash is the first 16 base64url characters
  of the file's SHA-256 (`Services/SiteLogoUrlProvider.cs`, used by `Pages/Shared/_Layout.cshtml`). The logo is a
  data file served with a 30-day `max-age`, so before this a replaced logo, such as the striped M of
  [the previous release](release-striped-wordmark-2026-12-09.md), stayed cached for returning visitors.
- The provider checks the file's size and write time on each page and rehashes only when either changes, so replacing
  `logo.svg` on the host changes the URL at once, with no restart. A missing or unreadable file gets the plain URL.
- Schema.org data still names the plain `https://magazedia.com/sitefiles/1/logo.svg` (`MagazediaIdentity.LogoUrl`).
- Built on the production host by the procedure in [Deploying a release](deploying.md).

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261209T205900Z-d7c198b64ed7` and `latest` | `sha256:4a16c7b37229690a83df4e3cad04d701c9a0f2cea7976e3f5b2d3cc720179c2e` |
| Previous release (`63a9ec8d0bbf`, striped wordmark) | `rollback-before-release-20261209T205900Z-d7c198b64ed7` (pinned on host and in GHCR) | `sha256:8a958c5de9922fb827b59dfb29f1bb943e94aad8b7330d57cfa9952e34b6bacf` |

## Verification

- **Before deploying:** the Release build of a clean worktree of the commit had no warnings, and all 518 tests passed.
  On development Magazedia and Cinepedia linked `?v=` hashes equal to their files' content hashes. Adding a newline to
  Cinepedia's `logo.svg` changed its URL on the next page load, and restoring the file restored the URL.
- **Production:**
  - The container runs `4a16c7b3` as UID 1654, labeled with revision `d7c198b64ed7`, with zero restarts. There were no
    `fail:`, `crit:` or unhandled-exception lines.
  - These pages returned 200: the English, Japanese and bare-domain Magazedia home pages, English Cinepedia and
    `cinefex`. `api/downloads` returned 401 without a token.
  - The English and Japanese Magazedia pages link `/sitefiles/1/logo.svg?v=reFomsNepIFMxznr`, and Cinepedia
    `/sitefiles/4/logo.svg?v=mFNwXmg4OvOUwktF`. The versioned URL returns 200 with the striped M (SHA-256
    `ade1689a…`).

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261209T205900Z-d7c198b64ed7'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:8a958c5de9922fb827b59dfb29f1bb943e94aad8b7330d57cfa9952e34b6bacf'
```

Nothing stored depends on this release.
