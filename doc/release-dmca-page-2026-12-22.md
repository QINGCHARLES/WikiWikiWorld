# DMCA page and editor's pick logos

Production started `edd68f0b8598527e075e4c7561b55df10cf3d4ab` at 05:53:46 UTC on December 23, 2026 (December 22 CST). Two changes, no schema change:

- `/dmca:` exists on Magazedia. It leads with the agent's email. The postal address, phone and registration number are sent only for `?agentdetails=show`, which a button at the bottom requests. The page is `noindex`. A site without a `CopyrightAgent` still returns 404.
- The home page's editor's pick shows the publication's logo when the first line of the issue's own display title has one (12 of the 20 picks), and its name as text otherwise.

The agent's details are not in the repository, which is public. They are `SiteConfiguration__Sites__0__CopyrightAgent__*` in `/home/deploy/secrets/wikiwikiworld.env` (index 0 is Magazedia in `appsettings.Production.json`). The application refuses to start with an incomplete agent. The file as it was before is `wikiwikiworld.env.bak-before-dmca-20261223T055033Z` beside it.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T055040Z-edd68f0b8598` and `latest` | `sha256:26217a1b69d4dfe511ad199ecdabe3225089a66c3169acb38113d1763dab49e4` |
| Previous image (download titles) | `rollback-before-release-20261223T055040Z-edd68f0b8598` on the host and GHCR | `sha256:14bcdc10d6a44480b74fd05e149e7dfc56fc64f24bc2a2cbf4db0222ac85a0d0` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 tests passed.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese and Arabic home pages, the culture selector and Cinepedia returned 200; `api/downloads` returned 401.
- On live, `/dmca:` returned 200 on all three Magazedia editions and 404 on Cinepedia. The address, phone and number were absent from the default page and present after the button's request.
- The *George* logo showed on the live home page. All 12 logos were looked at in development.
- The owner confirmed that `dmca@magazedia.com` reaches them. A lawyer has not reviewed the wording.

## Rollback

The previous image ignores the extra settings, so they can stay.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T055040Z-edd68f0b8598'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:14bcdc10d6a44480b74fd05e149e7dfc56fc64f24bc2a2cbf4db0222ac85a0d0'
```
