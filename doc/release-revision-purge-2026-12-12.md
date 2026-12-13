# Permanent revision deletion, December 12, 2026

Production started commit `44e54bc86eeb13b517a9d96f39f7fe0dbaafca08` at 00:47:15 UTC on December 13 (6:47 p.m. CST, December 12). Administrators can permanently delete the newest revision of an article, or the newest upload of a file, from `/wiki:purge-revision`. The newest row on an article's history and the current upload in a file's history link there. See [behaviour and safeguards](../PROJECT.md#roles-and-trusted-link-domains).

The release also carries two commits that followed the previous release: `d56be9a` refuses article saves whose text was garbled by a Windows code-page decode, and `a2dea1b` takes an issue's front cover from PDF page 1.

No schema or host configuration changes were required.

## Verification

The clean Release build of the release commit had zero warnings and errors. All 616 tests passed. Development checks ran against a disposable copy of the development database and one file's stored uploads. They purged an upload (row and bytes removed, the previous upload current) and an article revision (row and category memberships removed, the previous revision current). Integrity and foreign-key checks passed. A post naming a revision that was no longer the newest was refused, and nothing was deleted.

HTTPS checks returned 200 for English, Japanese and bare-domain Magazedia and English Cinepedia. Anonymous access to the downloads API returned 401. The container ran as UID 1654 with the expected image digest and revision, zero restarts and no failure, critical or unhandled exception entries in the startup logs. Anonymous requests for `/wiki:purge-revision` redirected to the login page, and the public history of [Vanity Fair September 2011](https://en.magazedia.com/vanity-fair-september-2011/history) showed no purge link. The administrator view was verified on development only.

This was the first deployment from LENOVODESKTOP, which uses its own `id_ed25519_magazedia` key for the `magazedia` alias. The key was added to the deploy account's `authorized_keys`. The host key fingerprint, `SHA256:KTmebC9JJOhUmO34JZcljlp4YfiLJ1g+8O5wRUBYVPE`, matched the existing deploy PC's record.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T004433Z-44e54bc86eeb` and `latest` | `sha256:c457335411a3213910f5865ffbc88aa3785394446ccddd1d1a27baf586185e67` |
| Previous release | `rollback-before-release-20261213T004433Z-44e54bc86eeb` | `sha256:b39f21862d7098b0125552205097e98603ff4ccee4af5f01163db3eb006da5fd` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T004433Z-44e54bc86eeb'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:b39f21862d7098b0125552205097e98603ff4ccee4af5f01163db3eb006da5fd'
```

Rolling back does not restore anything purged while this release ran: purged rows and files are gone.
