# Terms of Use, and utility pages out of search engines

Production started `e12d044cfa9afc70c0830ce4186255feab9c6485` at 06:17:01 UTC on December 23, 2026. No schema change.

- `/terms:` exists on Magazedia: accounts, contributions under CC BY-SA 4.0, uploads, conduct, moderation, liability and Illinois law. It names the operator from the site's `CopyrightAgent`, so a site without one still returns 404. The owner approved the wording; a lawyer has not reviewed it. Sign-up and saving do not yet ask people to accept it.
- `/search:` and `/firehose:`, with any query, and the categories in `MaintenanceCategories.Slugs` are `noindex`. They, `/dmca:` and `/terms:` are left out of XML sitemaps (`SitemapStaticLink.IncludeInXml`). The HTML sitemap and footer still link to them. IndexNow no longer announces maintenance categories. Do not also block these pages in `robots.txt`: a crawler has to open a page to see its `noindex`.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| This release | `release-20261223T061358Z-e12d044cfa9a` and `latest` | `sha256:a12b314c0c256a4549fff416208fd9ade68ba6e65f382c9a9fc1a96801ea9d18` |
| Previous image (DMCA page) | `rollback-before-release-20261223T061358Z-e12d044cfa9a` on the host and GHCR | `sha256:26217a1b69d4dfe511ad199ecdabe3225089a66c3169acb38113d1763dab49e4` |

## Verification

- The clean-worktree Release build had zero warnings and errors, and all 693 tests passed.
- The digest and revision matched, with UID 1654, zero restarts and no failures in the log. The English, Japanese and Arabic home pages, the culture selector and Cinepedia returned 200; `api/downloads` returned 401.
- On live, `/terms:` returned 200 on all three Magazedia editions and 404 on Cinepedia.
- On live, Search, Firehose (both with and without a query) and the header image category were `noindex`; the home page, Terms, Privacy Policy, a `wiki:` page and a topic category were not.
- Against the English sitemap fetched the day before, the addresses gone were Search, Firehose, DMCA, Terms, the header image category and `/runway-french-magazine`. The last is unrelated to this release: the article now redirects to `/runway-magazine`.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261223T061358Z-e12d044cfa9a'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:26217a1b69d4dfe511ad199ecdabe3225089a66c3169acb38113d1763dab49e4'
```
