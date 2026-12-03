# Magazedia organization markup and site footers — release 2026-12-03

Deployed commit `11f3e1ff1342` at 9:12 p.m. CST on 2026-12-02 (`2026-12-03T03:12Z`), built from a clean worktree of that commit. The release requires no schema change, and rollback preserves every edit made after it.

- **Organization markup:** Magazedia's language home pages carry an `Organization` (ID `https://magazedia.com/#organization`, URL `https://magazedia.com/`, logo `https://magazedia.com/sitefiles/1/logo.svg`) with its six official profiles as `sameAs`: X, Instagram, Facebook, Tumblr, YouTube and Pinterest. Each home page also describes its language edition as a `WebSite` that the organization publishes. Publication pages name the organization by ID as their `publisher`. The profile URLs live in `Services/MagazediaIdentity.cs`, which the footer reads too. The GitHub source link stays in the footer only, because it is not a Magazedia profile. Other sites, and later "Show more" batches of the home page, carry no organization markup.
- **Footers:** Fanfare and CRTR use the shared footer, which showed Magazedia's tagline, social links and copyright. They now show their own description ("Explore Fanfare, a community-edited wiki.") and copyright ("© 2026 Fanfare"), without Magazedia's profiles. Magazedia's and Cinepedia's footers are unchanged.
- Production ran `release-20261203T022907Z-1aca35b46807`, the previous release from this session; nothing else had been committed since.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| This release | `release-20261203T031120Z-11f3e1ff1342` (also `latest`) | `sha256:8399785af2c5f5910adc2f06521ac2be2c55a1746ed6e03bb63a4c39aec568c1` |
| Previous production image (`1aca35b46807`, carousel key warning) | `rollback-before-release-20261203T031120Z-11f3e1ff1342` (pinned on host and in GHCR) | `sha256:ef02b3dc7c2b3bf9b2d09136dd01b7bcb42303710c954b7aae0e27c56eb13c8d` |

## Verification

- All 504 .NET tests passed in the release worktree, and the localization check reported no missing or unused keys.
- Before the release, all six profile URLs and the logo URL answered 200.
- On development, the home page JSON-LD parsed with the organization and `WebSite`; `vogue-poland` named the organization by ID as publisher; a later home batch and Cinepedia carried none. The four sites' footers were compared, and Fanfare's was checked in the browser.
- Host `/home/deploy/update.sh` matched `deploy/update.sh` (`9e96f7d71f3848bb…`), and the deploy confirmed production was still on `1aca35b` before pinning it. Container running as UID `1654` with `restarts=0` and zero `fail:`, `crit:` or unhandled-exception log entries. The main sites answered 200.
- Live: `en.` and `ja.magazedia.com` carry the organization (six `sameAs` profiles) and their own `WebSite`; `en.magazedia.com/vogue-poland` names the organization by ID as publisher. `fanfare.wiki` and `crtr.world` show their own copyright and no Magazedia profile links.
- GHCR `latest` promoted to the release digest after these checks.

## Rollback

```sh
ssh deploy@magazedia.wiki '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261203T031120Z-11f3e1ff1342'
```

Then point GHCR `latest` back at the previous digest from a machine with Buildx and package write access (the production host has both):

```sh
docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ef02b3dc7c2b3bf9b2d09136dd01b7bcb42303710c954b7aae0e27c56eb13c8d
```

No content depends on this release.
