# Home grid last-row fade, December 12, 2026

Production started commit `c0474e69cf9e9f12d582e3af9dc6467bf79e2d52` at 9:23 p.m. CST on December 12 (03:23:18 UTC on December 13). While "Show more" remains, the home grid's last visible row is cut to half height and fades out, with the button over the fade, like an issue's mats and long citation lists. A row that is the only one is not faded. Focusing a faded cover shows the row whole. Print and pages without JavaScript are unchanged. The home grid entry in [PROJECT.md](../PROJECT.md) describes the behaviour.

The release applies only this change (`b70c3fa` on local `main`) on top of production revision `7c0eeb8`, the notification release and its record. The maintenance-runner fix, DMCA notes and development prototypes committed beside it were left out.

No schema or host configuration changes were required.

## Verification

- The clean Release build of the release commit had zero warnings and errors. All 621 tests passed.
- Development checks at 4 and 7 columns showed the last row clipped and faded with "Show more" over it. The fade moved to the new last row after "Show more" loaded a batch, survived a category change, and was absent from a category with no further batch and from a grid cut to a single row.
- The production container ran as UID 1654 with the release revision, zero restarts and no failure, critical or unhandled exception lines. English and Japanese Magazedia, the bare domain and English Cinepedia returned 200. The downloads API returned 401. The notifications inbox still redirected to sign-in.
- The live `home.css` and `home-grid.js` matched the release commit apart from CRLF line endings. At 2000 px the live home page showed seven columns with the seven covers of the last row faded under "Show more".

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T032042Z-c0474e69cf9e` and `latest` | `sha256:a52488715913f78fadafcafcce5994af8440ea68bb505c5d026736b1898cab51` |
| Previous release | `rollback-before-release-20261213T032042Z-c0474e69cf9e` | `sha256:efdd52abce518e9d06fa5d47147170fe9c6bc7219ac7d5f81d7439642c46274a` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T032042Z-c0474e69cf9e'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:efdd52abce518e9d06fa5d47147170fe9c6bc7219ac7d5f81d7439642c46274a'
```

Rolling back restores the notification release unchanged.
