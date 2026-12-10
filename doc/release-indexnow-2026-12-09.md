# IndexNow submissions, December 9, 2026

Production started commit `76767d407ba3` at 9:09 p.m. CST on December 9 (03:09 UTC on December 10).
The release uses the existing database schema.

- Changed public pages are sent to IndexNow (`https://api.indexnow.org/indexnow`), which shares them with Bing, Yandex,
  Naver, Seznam and the other participating engines.
- `Services/IndexNowSaveInterceptor.cs` queues an article's public URL when a non-user revision becomes current, or
  when a revision's current or deleted state changes: creating, editing, renaming (old and new URL), deleting and
  restoring. URLs are queued only after the save's transaction commits; a failed or rolled-back save queues nothing.
  The URL is built with the site's culture origin and kept only if its host is one of the site's configured domains,
  so culture-selector roots such as `magazedia.com` are never sent.
- `Services/IndexNowSubmitter.cs` sends the queue every 5 minutes (`IndexNow:BatchIntervalSeconds`, default 300), one
  request per host, de-duplicated, at most 10,000 URLs each, and flushes once at shutdown. Failures are logged as
  warnings and not retried; the sitemap still lists every page. Accepted batches log
  `IndexNow accepted {UrlCount} URLs for {Host} ({StatusCode})`.
- The key is `IndexNow:Key` in `appsettings.Production.json`. It is public by design: every host serves it at
  `/{key}.txt` as `text/plain`. Without a key (development, tests) nothing is queued, sent or served.
- Built on the production host by the procedure in [Deploying a release](deploying.md).

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261210T030650Z-76767d407ba3` and `latest` | `sha256:4496f46a999ec1b385c34e0464da3cbe47a7a0878beb252bd68a93c025901ee3` |
| Previous release (`bb348be6c08b`, download page event) | `rollback-before-release-20261210T030650Z-76767d407ba3` (pinned on host and in GHCR) | `sha256:dd4c6a1f0b17fb7b822bdcf2f4e039e630255f7195d959ed55c99d28fc0d717b` |

## Verification

- **Before deploying:** the Release build of a clean worktree of the commit had no warnings, and all 518 tests passed.
  On development, with a local stand-in for the IndexNow endpoint and a 10-second batch interval:
  - the key file returned 200 `text/plain; charset=utf-8` with the key on Magazedia (English and Japanese) and
    Cinepedia hosts, and a wrong key returned 404;
  - an edit sent one URL with the correct `host`, `key` and `keyLocation`; a rename sent the new and old URLs in one
    batch; creating and then deleting a Fanfare page sent its root-domain URL each time.
- **Production:**
  - The container runs `4496f46a` as UID 1654, labeled with revision `76767d407ba3`, with zero restarts. There were
    no `fail:`, `crit:` or unhandled-exception lines.
  - `/1631764852c17531c8dac0f86ddba1f8.txt` returned 200 `text/plain; charset=utf-8`, 32 bytes, exactly the key, with
    no redirect, on en, ja and ar.magazedia.com, magazedia.com, en.cinepedia.wiki, fanfare.wiki and crtr.world.
  - The English, Japanese and bare-domain Magazedia home pages, English Cinepedia, Fanfare, CRTR,
    `gq-style-usa-summer-2017`, `sitemap.xml` and `robots.txt` returned 200. `api/downloads` returned 401 without a
    token.
  - The first real edit after the release, to `cinefex`, was sent in the next batch: the log shows
    `IndexNow accepted 1 URLs for en.magazedia.com (202)`. 202 means received with the key check still pending; it
    does not show that the key has validated. Bing Webmaster Tools' IndexNow page reports validation.
- **Makers:** at release, `https://makers.wiki` failed TLS (`SEC_E_WRONG_PRINCIPAL`) because the certificate did not
  cover that name, a gap that predated the release. The certificate was reissued with makers.wiki and
  www.makers.wiki at about 9:30 p.m. CST the same evening ([Certificates](server-rebuild.md#2-certificates)); since
  then makers.wiki serves its home page and the key file over HTTPS, and www.makers.wiki redirects to it.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261210T030650Z-76767d407ba3'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:dd4c6a1f0b17fb7b822bdcf2f4e039e630255f7195d959ed55c99d28fc0d717b'
```

Nothing stored depends on this release. URLs already submitted stay with the search engines.
