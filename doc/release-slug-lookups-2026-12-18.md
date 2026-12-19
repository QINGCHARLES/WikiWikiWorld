# Indexed lookups by article address

Production started `5546195cda2bf9be05739385b26aef979584f733` at 04:25:39 UTC on December 19, 2026 (10:25 p.m. CST on December 18). The release branch `release/slug-lookups` applies main commit `cc16082` to the previous production revision `6b402fc`, keeping the unconfigured Email/Turnstile commit `f31b84c` out of production. No schema change was required.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261219T042147Z-5546195cda2b` and `latest` | `sha256:92d438df157236f1f81cac31d1ceae44430e8b9f4d6e17ceb8c3415acda0be4b` |
| Previous release | `rollback-before-release-20261219T042147Z-5546195cda2b` | `sha256:79b141e6dd55c6f1709c425068fcf2b9e298693822e369c1c3a5854d2ec275be` |

## Cause

A Talk reply posted at 04:01:18 UTC was very slow. The two CPU cores were saturated and the nightly backup was running. Each Talk lookup scanned an index of about 48,000 current articles, because the global filters are conditional (`@allow OR SiteId = @site`). On the production database that cost 225–242 ms of CPU, against 0.1–0.2 ms with direct equalities.

## Verification

- The clean Release build of the release commit had zero warnings and errors. All 662 tests passed.
- In development, the old and new builds returned the same status and destination for 11 addresses, and identical bodies for `/api/article/cinefex` and its history. None of the 32 captured article queries scanned the table.
- Production matched the release digest and revision, with UID 1654, zero restarts and no logged failures. English, Japanese and bare-domain Magazedia and English Cinepedia returned 200. The downloads API returned 401. A renamed article still redirected with 302.
- On a quiet server, median time to first byte over three requests went from 0.58 s to 0.48 s for the reported Talk thread and from 0.58 s to 0.46 s for a missing page. A static stylesheet took 0.46 s, so most of what remains is connection time.
- Posting was tested in development only.

## Still to watch

CPU was above 85% for hours on December 18 with light traffic. There is no request log, so it is not proven that these lookups caused it. Compare `sar -u` after a full day.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261219T042147Z-5546195cda2b'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:79b141e6dd55c6f1709c425068fcf2b9e298693822e369c1c3a5854d2ec275be'
```
