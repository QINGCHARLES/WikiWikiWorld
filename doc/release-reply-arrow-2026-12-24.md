# Reply arrow visibility in dark mode

Production started `568665b2f064a569ab91cb63d6d7bb31dc06e029` at 08:19:18 UTC on December 24, 2026. The shared reply button now lets the dark theme set the arrow color in Talk threads and private conversations. No schema or configuration changes were required.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Reply arrow | `release-20261224T081600Z-568665b2f064` and `latest` | `sha256:817f11c453aa3975a06312bc0aea82e8d0c09ec26e66f923a500726c82b5b684` |
| Previous | `rollback-before-release-20261224T081600Z-568665b2f064` on the host and GHCR | `sha256:31292e6d6c9bbbfab282928ab7e9d2249eb1e9825ba1ecbc2f15393dbeb973ca` |

## Verification

- The clean Release build had zero warnings and errors. All 693 tests passed.
- The running image and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches at startup.
- English and Japanese Magazedia, the culture selector, English Cinepedia and The New Yorker Talk page returned 200. The downloads API returned 401 as expected.
- Chromium loaded the production stylesheets and SVG sprite in an isolated reply form for both layouts at 320 and 900 pixels. The dark theme rendered the arrow in #101218 on lime, including on hover. The light theme retained its lime arrow on ink. No authenticated production session was used.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261224T081600Z-568665b2f064'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:31292e6d6c9bbbfab282928ab7e9d2249eb1e9825ba1ecbc2f15393dbeb973ca'
```
