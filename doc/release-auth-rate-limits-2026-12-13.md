# Sign-in and sign-up rate limits and bot traps, December 13, 2026

Production started commit `22b96a428c62a790b2b198001063b3218a267580` at 05:31:10 UTC on 2026-12-14 (11:31:10 p.m. CST on 2026-12-13). This is Phase 1 of the [account security plan](account-security-plan.md): per-client POST limits on login, `api/auth/token` and registration; a honeypot and a minimum fill time on registration; and the auth event log (event IDs 7001–7003). No schema or host configuration changes were required. `appsettings.Production.json` exempts `172.17.0.1`, the address every IPv6 visitor arrives as while Docker IPv6 is off (decision D6).

The commit holds only the Phase 1 hunks. Other sessions' uncommitted work in `Program.cs` and the resource files (the profile route and "Back to profile" strings) was left out.

## Verification

- The clean-worktree Release build (`22b96a4`) produced zero warnings and errors. All 611 tests in `WikiWikiWorld.Web.Tests` passed.
- Before release, on a development build: each bot trap refused the form; the 6th registration POST got the "Too many attempts" page; the 11th `api/auth/token` POST got 429 with `Retry-After: 60`, and login then shared that bucket; the Japanese 429 page and honeypot label were translated; an exempted address was not limited.
- Live: `/account/register` serves the `FormIssued` and `SignupNote` fields. One registration POST over IPv4, sent at once after loading the form, was refused with "We couldn't create your account. Please try again." and logged as `Auth registration refused from 207.48.242.219: SubmittedTooFast`. IPv4 visitors therefore reach the app with their real address. No account was created.
- English and Japanese Magazedia, the language selector, English Cinepedia, `/account/register` and `/account/login` returned 200; `/api/downloads` returned 401.
- The running container matched revision `22b96a428c62a790b2b198001063b3218a267580` and digest `sha256:35075bfd9e8f8205835355ce48bd9896c166337662328a50c5082504033a79be`, running as UID 1654 with zero restarts and no `fail:`, `crit:`, or `Unhandled` log lines.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261214T052809Z-22b96a428c62` and `latest` | `sha256:35075bfd9e8f8205835355ce48bd9896c166337662328a50c5082504033a79be` |
| Previous release | `rollback-before-release-20261214T052809Z-22b96a428c62` | `sha256:ed402a48586f3e8501212a9f3615840945660912db7cd613bb2824618e2cd646` |

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261214T052809Z-22b96a428c62'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:ed402a48586f3e8501212a9f3615840945660912db7cd613bb2824618e2cd646'
```
