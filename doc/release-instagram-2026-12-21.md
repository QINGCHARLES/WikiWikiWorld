# Instagram embeds and links

Production started `85ce4807e1932a627d9b04af10936e44ba6b5f6e` at 06:20:52 UTC on December 21, 2026 (December 21 CST). Its only code change since the unread-messages release `3ac0cac` is `85ce480`; `8168a4c` added that release's record. Articles can use `{{Instagram URL |#| Title=…}}`, a click-to-load embed that requests nothing from Instagram until the reader clicks, and `{{InstagramLink Post=… or Account=… |#| Label=…}}`, an inline link with a small Instagram mark. The CSP's `frame-src` now allows `https://www.instagram.com`. No schema change.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Instagram | `release-20261221T061639Z-85ce4807e193` and `latest` | `sha256:45da0efd779bac501f4ba8252d92ff59c4804351ca9072be3dd6bf1838f89543` |
| Previous unread-messages image | `rollback-before-release-20261221T061639Z-85ce4807e193` on the host and GHCR | `sha256:7f24ff21610737b6e92135b7d8f121ab8b4e5faa3f975ed190565066c50e6157` |

## Verification

- The clean-worktree Release solution build at `85ce480` completed with zero warnings and errors. All 692 tests passed.
- Before the release, on a scratch Development build against the development database: no frame or request to Instagram before a click; click and Enter both loaded the embed and focused it; reels and photo posts resized from Instagram's `MEASURE` messages (881 and 921 px at 540 px wide); a restricted reel kept the default height and showed Instagram's own notice; the frame fit at 375 px; `InstagramLink` worked in paragraphs, an infobox value, a Timeline description and a heading; tracking parameters were dropped and `/tv/` addresses rendered as `/p/`; invalid directives stayed as text with a save warning.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector and English Cinepedia; `api/downloads` returned 401. The article page's CSP `frame-src` lists `https://www.youtube-nocookie.com https://www.instagram.com https://challenges.cloudflare.com`.
- [Playboy (USA) - Spring 2026](https://en.magazedia.com/playboy-usa-spring-2026) gained an `InstagramLink` to Playboy's reel of Miss March Taylor Hale's Bunny-suit fitting, cited, in the Miss March paragraph. The reel is age-restricted, so it is linked rather than embedded. The first save attempt got a 408 (Kestrel timed out reading the request body) and changed nothing; the retry from revision 92739 returned 200 with only the article's two existing PullQuote warnings. The live page renders `a.post-link` with its Instagram mark.
- No `{{Instagram}}` embed is in use on production yet, so the click-to-load embed was checked only on the scratch build.

## Help pages

As MaggieTheBot through the API after the release: `wiki:formatting` was Behind (published from the seed as of `6394537`; the only later seed change was this release's two added Media & Embeds lines) and was updated with `check_wiki_docs.py prod --publish`; `wiki:instagram` was created from its seed entry (Type `Info`). A second `python scripts/check_wiki_docs.py prod` reported every page Current. Both pages return 200, and `wiki:formatting` links to `wiki:instagram` and its "Linking to Instagram in text" section.

The same day the two pull quotes in the Spring 2026 article, which had drawn a save warning on every edit, were given bold phrases ("No more crying." and "I can never be a victim of my circumstances.") on production and in the development copy; both saves returned no warnings.

## Rollback

The previous build shows `{{Instagram…}}` directives as raw text; remove the Spring 2026 link first if rolling back for long.

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261221T061639Z-85ce4807e193'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:7f24ff21610737b6e92135b7d8f121ab8b4e5faa3f975ed190565066c50e6157'
```
