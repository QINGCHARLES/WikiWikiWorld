# Carousel and timeline separator warnings, December 8, 2026

Production started commit `5b45457f5ba3` at 11:37 p.m. CST on 2026-12-07 (`2026-12-08T05:37Z`). Saves now warn when a `{{CoverCarousel}}` item holds more than one `CoverImage=`, when a `{{Timeline}}` event holds more than one title, and when either block uses a separator-like token other than `|~|` and `|#|`, such as `|@|`. Issue prompt version 27, pushed in the same commit, puts `|~|` on its own line in the multi-cover example and says a line break does not separate covers. This release uses the existing database schema.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261208T053434Z-5b45457f5ba3` and `latest` | `sha256:9cf8dc6fc2f1cc1f9f558f05e6c2d0231c805302df4ee9cee09def282dc4ff75` |
| Previous release (`1c38124ee7d4`) | `rollback-before-release-20261208T053434Z-5b45457f5ba3` (pinned on host and in GHCR) | `sha256:0836ef0926996d4a7b0721149764bc0fa16c9baedad1a7303e676b2791950742` |

## Why

MaggieTheBot wrote multi-cover carousels with each cover on its own line and no `|~|` between them (31 articles), or with an invented `|@|` line between them (9). Either way the parser read the covers as one item. The page showed the first image with the last cover's caption and no arrows, and the other covers' lines ended up inside the first cover's alt text. GPT reported it on *Sneaker Freaker* № 19. A read-only scan of all 3,453 current production carousels found 40 broken: 27 *Sneaker Freaker* issues, 6 *ZEITmagazin*, and one each of *Houstonia*, *Sports Illustrated*, *Vanity Fair*, *MIT Technology Review*, *Entertainment Weekly*, *Take Magazine* and *GQ* (UK). All were MaggieTheBot saves, 37 of them on 7 and 8 December. A scan of the 508 timelines found the same mistake in one, `european-car`, whose ten events showed as one. Nothing warned, so the bot had no way to notice.

## Repair

After the release, `.local/carousel-repair/repair_separators.py` (Git-ignored) saved all 41 articles through the API as MaggieTheBot, as ordinary revisions. Revision reason for the carousels: "Separate the covers with |~|: covers on separate lines with no |~| between them showed as one image with another cover's caption and no arrows (issue prompt 27)". The plan was rebuilt from a fresh scan just before applying, because the bot was active. Each change only inserted `|~|` lines and turned `|@|` lines into `|~|`; this was checked against the live text of all 41. All 106 covers in the repaired carousels resolve to current files. Every save returned no warnings.

## Verification

- All 518 .NET tests passed. The build was made on the production host from a `git archive` of the commit, whose SHA-256 matched after transfer. The host's `update.sh` matched `deploy/update.sh`.
- On development, a test article with both kinds of broken carousel and a broken timeline returned all four new warnings. The corrected text saved with none and rendered two slides, each with its own image, alt text and caption, plus arrows and dots. The test article was deleted.
- Run over all current production text before the release, the new rules flagged exactly the 40 carousels and 1 timeline above, and nothing else.
- The container runs as UID 1654 with zero restarts and no `fail:`, `crit:` or unhandled-exception log lines. The English, Japanese and bare-domain Magazedia home pages, the *Sneaker Freaker* page and English Cinepedia returned 200.
- After the repair, a fresh scan found no merged items or stray separators in any carousel or timeline, and the current revision of all 41 articles is the repair. *Sneaker Freaker* № 19 shows both covers with their own captions; the next arrow moved to the second cover, and the previous arrow requested a one-slide move back and returned to the first. *Entertainment Weekly* № 1408–1409 (formerly `|@|`) shows five covers with their own captions, and `european-car` shows ten timeline events.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261208T053434Z-5b45457f5ba3'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:0836ef0926996d4a7b0721149764bc0fa16c9baedad1a7303e676b2791950742'
```

The repaired articles render correctly under the previous release too; rolling back only removes the warnings.
