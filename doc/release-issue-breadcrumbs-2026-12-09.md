# Issue page breadcrumbs, December 9, 2026

Production started commit `48c6932607b0` at 9:26 p.m. CST on December 9 (03:26 UTC on December 10).
The release uses the existing database schema.

- Issue pages whose `Publication` field links to a current periodical article on the same site and culture now add a
  Schema.org `BreadcrumbList` to their JSON-LD: the periodical, then the issue. The `WebPage` node points at it through
  `breadcrumb` (`…#breadcrumb`). Search engines can show the trail in place of the bare URL; Google prefixes the site
  name itself, so the trail has no home step.
- Periodical pages and issues without a resolved parent get no trail. Nothing visible on the page changed.
- The trail is built in `PublicationHeadBuilder.BuildJsonLd` (`Services/PublicationHead.cs`) from the parent the page
  already resolved for `isPartOf`, so it adds no query.
- Built on the production host by the procedure in [Deploying a release](deploying.md).

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261210T032435Z-48c6932607b0` and `latest` | `sha256:1f86a5fd4351e6ce8955e180481bb5424ed8c86d371b4328a7b774b60df340d3` |
| Previous release (`76767d407ba3`, IndexNow) | `rollback-before-release-20261210T032435Z-48c6932607b0` (pinned on host and in GHCR) | `sha256:4496f46a999ec1b385c34e0464da3cbe47a7a0878beb252bd68a93c025901ee3` |

## Verification

- **Before deploying:** the Release build of a clean worktree of the commit had no warnings, and all 518 tests passed.
  On development, `playboy-usa-vol-1-issue-1` and `gq-style-usa-summer-2017` carried two-step trails to their
  periodicals, and `playboy-usa` had none.
- **Production:**
  - The container runs `1f86a5fd` as UID 1654, labeled with revision `48c6932607b0`, with zero restarts. There were
    no `fail:`, `crit:` or unhandled-exception lines.
  - The English, Japanese and bare-domain Magazedia home pages, English Cinepedia, Fanfare, CRTR, `cinefex` and the
    IndexNow key file returned 200. `api/downloads` returned 401 without a token.
  - `playboy-usa-vol-1-issue-1` serves the trail Playboy (USA) <https://en.magazedia.com/playboy-usa> › Playboy (USA) -
    Vol. 1 Issue 1 <https://en.magazedia.com/playboy-usa-vol-1-issue-1>; `playboy-usa` has none.
  - Google's Rich Results Test on `playboy-usa-vol-1-issue-1` (crawled 9:28 p.m. CST) detected one valid Breadcrumbs
    item with both steps. It lists the trail as "Unnamed item" because a `BreadcrumbList` has no name of its own.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261210T032435Z-48c6932607b0'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4496f46a999ec1b385c34e0464da3cbe47a7a0878beb252bd68a93c025901ee3'
```

Nothing stored depends on this release.
