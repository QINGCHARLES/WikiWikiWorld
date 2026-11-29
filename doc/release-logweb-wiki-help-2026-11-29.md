# HTTP 500 reporting and Wiki Help footer release

Production started the image for commit `3fb069672c60` at 2:09 a.m. CST on 2026-11-29 (08:09:35 UTC). The image includes the LogWeb integration from `8b4ac77` and the localized Wiki Help footer links from `3fb0696`. The release required no schema changes.

| Image | GHCR tag | Digest |
| --- | --- | --- |
| This release | `release-20261129T081100Z-3fb069672c60` and `latest` | `sha256:029116690b56b1e8045256376116f8960075d0df940b5b79427614b6759219eb` |
| Previous release | `release-20261129T074814Z-a77ffc383749` and `rollback-before-release-20261129T081100Z-3fb069672c60` | `sha256:538f2db00ae269ea2a7a21381b6f59b6c8f71f619cbd1465b36a70c09e12137f` |

## Verification

- The Release suite passed 478 tests from the committed source, including a Kestrel test for explicit and exception-generated 500s on different hosts. The localization check found zero missing, empty, or unused resources.
- All seven public homepages returned HTTP 200. The English, Arabic, and Japanese Magazedia footers rendered localized links to the English formatting guide.
- The published formatting guide rendered its four Wiki Tools links. The wiki documentation check reported all 22 pages Current after publication.
- Production ran as UID 1654 with zero restarts and no startup failures. The container loaded `LogWeb__ApiKey`. A separate informational submission from the production host was accepted by LogWeb with HTTP 201 and event ID 4. The automated test exercised the app's 500 reporting path.
- GHCR `latest` resolved to the deployed digest.

## Rollback

The rollback image is pinned on the host and in GHCR.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T081100Z-3fb069672c60'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:538f2db00ae269ea2a7a21381b6f59b6c8f71f619cbd1465b36a70c09e12137f'
```

The formatting guide was published as an ordinary wiki revision and is independent of the application image.
