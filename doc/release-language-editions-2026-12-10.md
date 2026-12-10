# Language edition links and the bare-domain redirect, December 10, 2026

Production started commit `71af69a926cc` at 12:54 a.m. CST on December 10 (06:54 UTC). The release uses the existing database schema. Its only code change since the previous release (`d35bd9e12138`) is commit `06405cd`; the rest is release records.

- The bare `magazedia.com` sends a browser whose `Accept-Language` matches a served language to that edition's home page with a 302, keeping the query string. Other browsers still get the language picker. Both answers vary on `Accept-Language`, and the redirect is `no-store`.
- The shared footer lists the site's other language editions above the licence line, each in its own language.
- Each language's home page and the picker declare every language's home page as an `hreflang` alternate, with `x-default` at the bare domain.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261210T065159Z-71af69a926cc` and `latest` | `sha256:3cc9e138244ee77250eb2833f4b91c89a7d61e119ec481b9c9e1a15a5bc02659` |
| Previous release | `rollback-before-release-20261210T065159Z-71af69a926cc` | `sha256:433730d4e21e85c15595a11b1d34cd205c16c28a4017144ae0a5ca9c4d56c71a` |

## Verification

- The clean Release build had zero warnings and errors, and all 518 tests passed.
- The production container ran as UID 1654, with zero restarts and no failure or critical log entries. The English, Japanese, and bare-domain Magazedia home pages and English Cinepedia returned 200. The unauthenticated downloads API returned 401.
- `https://magazedia.com/?utm_source=yt` returned 302 to `en.` for `en-US,en;q=0.9`, to `ja.` for `ja`, and to `ar.` for `ar-SA` and for `fr,ar;q=0.5`, each keeping the query string. `fr` and `*` returned 200 with the picker. The redirect carried `Vary: Accept-Language` and `Cache-Control: no-store`. `/wp-login.php` on the bare domain still returned 404.
- The footers listed العربية and 日本語 on `en.`, English and العربية on `ja.`, and English and 日本語 on `ar.`, each linking to that edition's home page; `xx-test` was not listed. The English home page carried an `x-default` alternate.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261210T065159Z-71af69a926cc'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:433730d4e21e85c15595a11b1d34cd205c16c28a4017144ae0a5ca9c4d56c71a'
```
