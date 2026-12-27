# Redacted VIP-only Talk topics

Production started `c3dd435306023c4fcf8ca77c4ea21ddde4a31ace` at 21:00:49 UTC on December 27, 2026. The other commits since the previous production revision `41156368fe7e` change only documentation, writing prompts and `scripts/wiki_api.py`. No schema change was required.

Readers without `ViewRestrictedTalk` now see that a VIP-only topic exists. Its row in the article's topic list keeps the author, date, reply count and badges, shows one bar per title word, and says who can read it. The row has no link, and the title, slug and text are removed on the server. The Talk tab counts these topics for everyone. The thread address still returns 404 to those readers.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Redacted VIP topics | `release-20261227T205644Z-c3dd43530602` and `latest` | `sha256:2da3813ad4e77b88922e672faa7aedf9e5d20f21f6fb006bcf6c80ee4f15e9dc` |
| Previous production | `rollback-before-release-20261227T205644Z-c3dd43530602` on the host and GHCR | `sha256:0a27d5448ac24f13b12ea34124f9ef12218643171ccb2f3e0502b72f8e623b50` |

## Verification

- The clean-worktree Release build had zero warnings and errors. All 704 tests passed.
- On the development site, the raw HTML was checked signed out, as a signed-in member without roles, and as an administrator. Only the administrator received titles, slugs or text. An article whose only topic is VIP-only shows the row and stays `noindex`. Phone width, light and dark themes, a Japanese title and an Arabic page were checked by eye.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector and English Cinepedia. Anonymous access to the downloads API returned 401.
- Signed out on production, the topic lists for `another-man` and `category:japanese-magazines` each showed one redacted row with no title, slug or text in the HTML. Both thread addresses returned 404, and the Talk tabs read 1 Thread and 2 Threads. A signed-in VIP viewer still saw the full topic.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261227T205644Z-c3dd43530602'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:0a27d5448ac24f13b12ea34124f9ef12218643171ccb2f3e0502b72f8e623b50'
```
