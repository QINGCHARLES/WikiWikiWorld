# Centred subtitle — release 2026-11-28

Deployed commit `4db1714035fe` at 10:05 p.m. CST on 2026-11-28 (`2026-11-29T04:05:42Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Subtitle placement:** the `{{Subtitle}}` line sat left-aligned in the heading group, which is about twice the text column's width, so it drifted out past the article's left edge (for example on *411 Video Magazine* № 1). It is now centred under the title, kept to the text column's measure and set at `--step-1` in italic (`wwwroot/css/components/media.css`). The Trusted domains and Submit a Publication pages, which use the same class in their heading groups, are fixed too.
- Issue prompt version 9 (same commit) says when an issue article uses a Subtitle: the issue's own name, its place in the run, a special or milestone issue, or what happened to it.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261129T040500Z-4db1714035fe` (also `latest`) | `sha256:b42df26b3ba10d1f94ac06de157ae50f2959e3d8583fa52fbedff0009abda20a` |
| Previous production image (`4d9b8974a288`, the Log Out fix) | `rollback-before-release-20261129T040500Z-4db1714035fe` (pinned on host and in GHCR) | `sha256:89f181910cb3c1875d7b49267abd78081a0f813a9c369b6b5825cd5282b578c0` |

## Verification

- All 474 .NET tests and `python scripts/localization.py check` passed in the release worktree (with the Git-ignored `appsettings.Development.json` copied in).
- On development: a subtitle sat centred under the title with and without a header image, and a long subtitle wrapped in balanced, centred lines, at desktop and phone widths.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bbf93b665a071b9ed20bb81064b0c3b9eeb9495db428a93cba`). The previous image was pinned and the release tag pulled before the old container stopped.
- Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries.
- HTTP 200 over public HTTPS for `en.magazedia.com/`, `magazedia.com/`, `ja.magazedia.com/`, `ar.magazedia.com/`, `en.cinepedia.wiki/`, `fanfare.wiki/`, `crtr.world/`, `en.magazedia.com/playboy` and `en.magazedia.com/411-video-magazine-no-1-july-august-1993`; HTTP 404 for a missing slug.
- Production served the new `.subtitle` rule in the versioned `media.css`, and *411 Video Magazine* № 1 showed "Extra Fat Premier Issue" centred under its title.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T040500Z-4db1714035fe'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:89f181910cb3c1875d7b49267abd78081a0f813a9c369b6b5825cd5282b578c0
```

No content depends on this release: after a rollback, subtitles are left-aligned again.
