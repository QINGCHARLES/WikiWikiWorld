# Firehose link in the footer — release 2026-12-03

Deployed commit `8ee40528f4d1` at 9:38 p.m. CST on 2026-12-02 (`2026-12-03T03:38Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Change:** the home page's "View the Firehose" link moved into the footer as "Firehose", after Sitemap, on every site: the shared footer (Magazedia, Fanfare, CRTR) and Cinepedia's own. It uses the existing translated "Firehose" label. The home page keeps "Create New Article", and the now-unused "View the Firehose" translations were removed.
- Production ran `release-20261203T032112Z-24e3757c7efd`, the previous release from this session; nothing else had been committed since.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T033722Z-8ee40528f4d1` (also `latest`) | `sha256:1c3777b28cea8ecadc4d5858dd10acd146a0f34f25f9d71ca18db37fd5e2706c` |
| Previous production image (`24e3757c7efd`, home grid rows) | `rollback-before-release-20261203T033722Z-8ee40528f4d1` (pinned on host and in GHCR) | `sha256:4864501d0811451266def5c8ae69e1dedc05302bdc732c2febddfd392faee075` |

## Verification

- All 504 .NET tests passed in the release worktree, and the localization check reported no missing or unused keys.
- On development, the footers of Magazedia (English, Japanese, Arabic), Fanfare, CRTR and Cinepedia carried the link, and the home page no longer did.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `24e3757` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites answered 200.
- Live: `en.`, `ja.` and `ar.magazedia.com`, `en.cinepedia.wiki`, `fanfare.wiki` and `crtr.world` show the footer link in their own language, and none shows "View the Firehose".
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T033722Z-8ee40528f4d1'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4864501d0811451266def5c8ae69e1dedc05302bdc732c2febddfd392faee075
```

No content depends on this release.
