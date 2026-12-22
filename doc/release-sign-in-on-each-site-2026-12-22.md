# Account forms on each site

Production started `566dfdb527b5b93d91963af7e4417170a2921439` at 19:35:08 UTC on December 22, 2026. It is the only code change since the home page release `5d3ef2b`. Login, registration, verification and password reset run on the wiki the visitor is using; `wikiwikiworld.org` only passes sessions between sites. See [how it works](central-sign-in.md). No schema change.

It also repairs registration. From December 20 at 22:29 UTC the forms were on `wikiwikiworld.org`, which the captcha check did not accept, so nobody could finish signing up.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Forms on each site | `release-20261222T192857Z-566dfdb527b5` and `latest` | `sha256:ba0f276c38bd2e6c3967beefe3de0f6ad83b513bdabd027ac21519e72b322e3b` |
| Previous home page image | `rollback-before-release-20261222T192857Z-566dfdb527b5` on the host and GHCR | `sha256:1dd3ff97f3875660389d25fb956f8f1cc7a67353f03b4588717c7045c4582e11` |

## Verification

- The clean-worktree Release build had no warnings or errors, and all 692 tests passed. Before the commit, 62 browser checks passed on a disposable database.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English, Japanese and Arabic Magazedia, the culture selector, Cinepedia, Fanfare, `wikiwikiworld.org` and magazedia.org; `api/downloads` returned 401.
- On live, logged out: every wiki shows its own login form. Registration shows on Magazedia, including from Cinepedia, Fanfare, CRTR and Makers. Old `wikiwikiworld.org` account addresses and magazedia.org lead to Magazedia's forms.

## Not yet verified on live

- A registration or login by a real person, including the Cloudflare captcha on `en.magazedia.com`. Look for a verified account, and for event 7005 or 7012 in the log.
- Safari and Firefox.

## Disk space

The build left 1.6 GB free on the root disk, too little for the nightly backup, so the build cache was pruned afterwards. `/opt/wiki/data/sitefiles.old`, the 20 GB copy left from moving `sitefiles` to a volume, is still there.

## Rollback

A rollback puts the forms back on `wikiwikiworld.org` and breaks registration again. Keep the `Email__Sites__0__` host secrets while it may be needed.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261222T192857Z-566dfdb527b5'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1dd3ff97f3875660389d25fb956f8f1cc7a67353f03b4588717c7045c4582e11'
```
