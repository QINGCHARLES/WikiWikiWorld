# CoverCarousel property warning — release 2026-12-03

Deployed commit `1aca35b46807` at 8:30 p.m. CST on 2026-12-02 (`2026-12-03T02:30Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Change:** a save now warns about any `{{CoverCarousel}}` property other than `CoverImage`, `AltText` or `Caption`, which the carousel ignores: "{{CoverCarousel}} does not recognise Cover=, so it is ignored. Each cover needs CoverImage=file:<slug>, with AltText=… and an optional Caption=…." (`MarkDigExtensions/CoverCarousel.cs`; documented in `MARKDIG_EXTENSIONS.md` and `doc/api.md`). Like the other save warnings, it never stops the save.
- **Why:** between 23:08 and 01:12 UTC an agent saved 93 issue stubs through MaggieTheBot with `{{CoverCarousel Cover=…}}`. They saved without complaint, their article pages showed no cover, and the home page skipped them, so its first batch of 100 candidates showed only 7 cards. All 93 cover files existed. Once the agent stopped, they were repaired through MaggieTheBot (`Cover=` became `CoverImage=file:`, nothing else changed; revision reason "Repair the cover: the carousel reads CoverImage=file:, not Cover=, so the cover did not show"), and the home page showed 100 cards again.
- Before this release, the 1,905 current production articles with a carousel used only `CoverImage`, `AltText` and `Caption`, so none of them gets the new warning.
- Production ran `release-20261203T005727Z-8897540944a3`, the previous release from this session; nothing else had been committed since.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T022907Z-1aca35b46807` (also `latest`) | `sha256:ef02b3dc7c2b3bf9b2d09136dd01b7bcb42303710c954b7aae0e27c56eb13c8d` |
| Previous production image (`8897540944a3`, bookmark note menu) | `rollback-before-release-20261203T022907Z-1aca35b46807` (pinned on host and in GHCR) | `sha256:8a91426d763125d16f04643ebfbc99f1969f3cf559279fd7a0774ab1307db8d4` |

## Verification

- All 504 .NET tests passed in the release worktree, and the localization check reported no missing or unused keys.
- On development, creating a test article with `{{CoverCarousel Cover=cover-of-magnes-5-april-2012 |#| AltText=Test cover}}` returned the new warning; saving it with `CoverImage=file:` and a `Caption` returned none. The test article was then deleted.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `8897540` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites answered 200, and the home page's first batch showed 100 cards.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T022907Z-1aca35b46807'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:8a91426d763125d16f04643ebfbc99f1969f3cf559279fd7a0774ab1307db8d4
```

No content depends on this release.
