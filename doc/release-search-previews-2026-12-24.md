# Search previews, category share cards and the About page

Production started `c475f27418b669be74b9bfe0b4523bfdb8b9a024` at 02:07:13 UTC on December 25, 2026. The XML sitemap lists each issue's covers, indexable pages allow large image previews, carousel covers carry their dimensions, and `robots.txt` blocks edit, history and revision pages. The stub banner's edit link is `nofollow`. Category pages have share previews and structured data. Magazedia has an About page at `/about:`, linked in the footer. No schema or configuration changes were required.

`category:fashion-magazines` and `category:japanese-magazines` gained a `{{ShortDescription}}` through the API as MaggieTheBot after the deployment. Those two edits are content, so an image rollback does not undo them.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Search previews | `release-20261225T020415Z-c475f27418b6` and `latest` | `sha256:ac21c9f7e917f9f5cd11a86701b0f623f497dfd6f093456254ee56d6c282e658` |
| Previous | `rollback-before-release-20261225T020415Z-c475f27418b6` on the host and GHCR | `sha256:817f11c453aa3975a06312bc0aea82e8d0c09ec26e66f923a500726c82b5b684` |

## Verification

- The clean Release build had zero warnings and errors. All 693 tests passed.
- The running image and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- English and Japanese Magazedia, the culture selector, English Cinepedia and `/about:` returned 200. Cinepedia's `/about:` returned 404 and the downloads API 401, as expected.
- The English sitemap listed 35,703 images across 37,237 URLs (9.4 MB, about 2 seconds). Twelve sampled images returned 200.
- `category:music` carried the share tags, canonical link and `CollectionPage` data. Search stayed `noindex`.
- A category with a header image used it as its share picture in development. No live category has one yet.
- All 28 wiki documentation pages were Current.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261225T020415Z-c475f27418b6'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:817f11c453aa3975a06312bc0aea82e8d0c09ec26e66f923a500726c82b5b684'
```
