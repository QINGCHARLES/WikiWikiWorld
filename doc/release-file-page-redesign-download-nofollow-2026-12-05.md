# File page redesign and nofollow download links — December 5, 2026

Production moved to `b0afa598025c` at 4:59 p.m. CST on December 5 (22:59 UTC). The release carries two commits. There is no schema change.

- **File page preview and details** (`0aac87c`). The preview sits on a plate with a caption giving its dimensions and size. With JavaScript, a backdrop toggle switches between Mat, Light, Dark and Checker. The metadata is now a File details card, with the codec and MIME type on one Format line. When a file has more than one version, choosing a row in File History previews that version in place. Without JavaScript, the toggle and the hint stay hidden and the links open the original file.
- **Download box links** (`b0afa59`). The `{{DownloadsBox}}` button used to write `rel="noopener noreferrer"` for every host, so the trusted-domain rule never reached it. It now gets `nofollow noopener noreferrer` unless its host is a trusted link domain, the same rule as other outside links.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261205T225842Z-b0afa598025c` and `latest` | `sha256:aae9f24db6f9b0ec60ac266a9f9642444170dfb5f1aefccc98a487f91d4a7a65` |
| Previous active image (`01e2af23a854`, File page SVG size) | `rollback-before-release-20261205T225842Z-b0afa598025c` (pinned on host and in GHCR) | `sha256:1a1bccd6b31c56821bcb95df73bf9a6b8bd53986a8110df5f0e2e0c19ceff437` |

## Verification

- The Release build was made in a clean worktree of the release commit and had no warnings. All 500 tests passed, and `python scripts/localization.py check` reported nothing missing, empty or unused.
  - Four `CanonicalDomainMiddlewareTests` cases need `appsettings.Development.json`. Git ignores that file, so it was copied into the worktree for the test run and deleted before publishing.
- The download button was rendered from the release source with the trusted list set to `archive.org`.
  - An `ausfile.com` address got `rel="nofollow noopener noreferrer"`.
  - An `archive.org` address got `rel="noopener noreferrer"`.
  - In production, the box on `gq-style-usa-summer-2017` (hash `c3b3ac9d…d305`) rendered its button with `rel="nofollow noopener noreferrer"`. The production record's address for that hash is the placeholder `https://example.com`, while development holds an `ausfile.com` address.
- In production, `file:w-logo` showed the plate, caption, backdrop toggle and File details card at 1200×800.
  - The image rendered at its stored 181×287.
  - Choosing Checker set the plate's matte and moved `aria-pressed` to that button.
  - At 375×812, `file:032c-logo` fitted the screen at 290×84 with the toggle showing, and there was no horizontal overflow.
- The published Linux x64 image uses the .NET 11 `resolute-chiseled-extra` base. In production it ran as UID 1654 with zero restarts and no error lines at startup.
- These pages returned HTTP 200: the English, Arabic and Japanese Magazedia homepages, the Magazedia culture selector, English Cinepedia, `/stern`, `file:w-logo`, `file:032c-logo` and `edge-issue-no-1`.
- `python scripts/check_wiki_docs.py prod` reported all 23 pages **Current**.

## Rollback

The previous image is pinned on the host and in GHCR. The rollback reuses the production data mount.

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261205T225842Z-b0afa598025c'
```

To restore the default deploy tag after a rollback, run this on the host.

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:1a1bccd6b31c56821bcb95df73bf9a6b8bd53986a8110df5f0e2e0c19ceff437
```
