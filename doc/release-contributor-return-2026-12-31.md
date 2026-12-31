# Returning to an article after sign-in

Commit `c835313527de436b63e156b5637c7f6cbc4590c3` shipped on 31 December 2026. No account, cookie, permission, database or content changes.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Contributor return | `release-20261231T080640Z-c835313527de` and `latest` | `sha256:3581e0cc51d24a05fe0554c8f63cc4187bc098a4630bcbe9bb14d35ea3e20d0f` |
| Previous release fd8bb64 | `rollback-before-release-20261231T080640Z-c835313527de` | `sha256:19e996004531ad07f5a39dc77cc285ed2be28f41bb9ce7f6927c6ac733a76761` |

## Behaviour

From a current article, Log In and Contribute pass the article path through the existing returnurl parameter. The path comes from the displayed article. Incoming query parameters, including campaign tags and other return URLs, are discarded. The signed-in menu and existing Talk and Edit destinations are unchanged. The desktop Contribute style now follows its class. The phone header still offers Log In with Create an account on the login form.

## Verification

A clean Release build had zero warnings and errors. All 758 tests passed. With central login disabled in a disposable development instance, Chrome completed five sign-ins as the development test user. These included desktop keyboard navigation, touch, JavaScript enabled and disabled, reduced motion, English, Japanese and right-to-left Arabic. Switching between registration and login preserved the issue. Each sign-in returned to the right language and path. Clearing cookies and reloading restored the anonymous header.

The production comparison followed both header links from The Face, The Face Spring 2021, The E Ticket 46, Cinefex 127 and The Best of Fine Cooking 70. Previously the ten forms returned to the homepage. Now each retained the originating article through the central sign-in check and on the switch between forms. Both header destinations also passed on all 33 tracked missing-cover issues. Home, search, file and category controls kept their existing destinations. No production account was created or signed in and email verification was not exercised.

Production started at 08:10:14 UTC as UID 1654 with zero restarts. All ten licensed fonts matched and returned HTTP 200. The Face Spring 2021 retained the expected header visibility at 390 and 1366 px with no horizontal overflow or campaign parameters in the return destination.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261231T080640Z-c835313527de'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:19e996004531ad07f5a39dc77cc285ed2be28f41bb9ce7f6927c6ac733a76761'
```
