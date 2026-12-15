# Sign-up abuse, email verification and password reset: plan

Drafted 2026-12-13. **Phase 1 deployed 2026-12-13** ([release note](release-auth-rate-limits-2026-12-13.md)); see [PROJECT.md](../PROJECT.md#sign-up-and-sign-in-abuse-limits). Phases 2–4 are **built and tested in development, not committed or deployed** (2026-12-14); see [what was built and what the release needs](#phases-24-as-built). Phases 5–6 are not started.

## Goal

Stop bots creating accounts and using them, without making sign-up painful for real people:

1. Every new account proves it owns its email address, by a link **or** a 6-digit code.
2. After that, one human check (a captcha) runs once, and then never again for that account.
3. Password reset works.
4. Repeated attempts from one place are slowed down and, if needed, blocked at the server's firewall.
5. Accounts that never finish verifying are cleaned up.

## What exists today

Checked in the code on 2026-12-13:

- **Accounts:** ASP.NET Core Identity (`User : IdentityUser<Guid>`, `AddIdentity` with `AddDefaultTokenProviders` in `Program.cs`). Usernames are unique; emails are unique (`RequireUniqueEmail = true`).
- **Register** (`Pages/Account/Register.cshtml.cs`): creates the user, creates their `@page` article and **signs them in at once**. No email check, no captcha, no rate limit. `SignIn.RequireConfirmedAccount = false`.
- **Login** (`Pages/Account/Login.cshtml.cs`) and **API token** (`POST api/auth/token`): username and password, with Identity lockout (5 failures, 5 minutes). Neither is rate limited by IP, so one IP can try many usernames.
- **Email:** the app cannot send any. There is no SMTP or mail package, and no mail secret on the server. ([reports-watchlist-takedown-plan.md](reports-watchlist-takedown-plan.md) records the same.)
- **Password reset, change password, change email:** none. `Pages/Settings` has only Theme.
- **What a new account can do immediately:** edit and create articles (`[Authorize]` on `Article/CreateEdit`), post on Talk, send private messages, queue uploads (`Wiki/Upload`), and request API tokens.
- **Network edge:** Kestrel serves 80/443 directly from Docker (`deploy/update.sh`: `-p 80:80 -p 443:443`) on a Hetzner host. DNS for en.magazedia.com points straight at the host (A `128.140.38.19`, AAAA `2a01:4f8:1c1c:967d::1`), not through Cloudflare or another proxy.
- **Content-Security-Policy** (`Program.cs` around line 640): `frame-ancestors 'none'; frame-src https://www.youtube-nocookie.com`. A captcha widget's iframe would be blocked until its origin is added.
- **Schema:** manual SQL through `deploy/db-update.sh` ([database maintenance](database-maintenance.md)); no EF migrations.
- **Five sites** share one user table: Magazedia (en, ja, ar), Fanfare, CRTR, Cinepedia, Makers.

## Decisions needed

Each has a default and a date. If you haven't answered by the date, work goes ahead on the default. D2, D3 and D5 defaults are reversible. D1 and D4 can't simply go ahead on a default: D1 spends money and needs you to act, and D4 deletes data.

| # | Decision | Default | By | Why it matters |
|---|---|---|---|---|
| D1 | **Email provider.** Transactional services: Postmark, Amazon SES, Resend, Brevo, Mailgun, or your own SMTP server. | **Postmark**, called through its HTTP API with `HttpClient` (no new package). Second choice: Amazon SES (cheaper, but setup is fiddlier and new accounts start in a sandbox). | 2026-12-20 | **Phases 2–4 are blocked until you open the account, add the DNS records and set the key.** Nothing proceeds on this default without you. Hetzner may block outbound port 25 (it does on new Cloud servers), so running our own mail server is the hard road. |
| D2 | **Captcha provider.** Cloudflare Turnstile, hCaptcha, Google reCAPTCHA. | **Cloudflare Turnstile.** Free, usually no puzzle for people, no Google tracking, and published test keys for development. | 2026-12-20 | Changes the Privacy page wording and the CSP. reCAPTCHA sends visitor data to Google, which the Privacy page would have to say. |
| D3 | **Existing accounts.** All of them currently have `EmailConfirmed = 0`, including MaggieTheBot. | **Treat them as verified.** First list them for you to eyeball for spam; then a `db-update.sh` script sets `EmailConfirmed = 1` for every account created before the release (see the ordering in Phase 3). | Before Phase 3 ships | Otherwise every existing editor, and Maggie's API access, is locked out the moment verification is required. |
| D4 | **Unverified account clean-up.** | **List only; delete nothing.** A daily job logs unverified accounts older than 7 days with no revisions, posts, messages or uploads. Deleting them waits for your yes. | Before Phase 5 ships | Deleting accounts deletes data and frees their usernames. |
| D5 | **fail2ban.** | **Not at first.** App-level rate limiting (Phase 1) does the job and needs no host changes. Add fail2ban in Phase 6 only if the logs show it is still needed. Separately, a `sshd` jail on the host is a cheap win if one isn't there already. | 2027-01-15, after a month of auth logs | See 💡 below. Host firewall changes are a production change. |
| D6 | **IPv6 client addresses in production.** Docker's IPv6 is off, so every IPv6 visitor reaches the app as `172.17.0.1` (checked 2026-12-13). | **Leave the host alone; exempt that address from rate limits** (built). IPv6 traffic still gets the registration bot checks and per-account lockout, but no per-client limit. The fix is `"ipv6": true`, a fixed IPv6 prefix and `ip6tables` in `/etc/docker/daemon.json`, then a Docker restart (a few seconds of downtime), then removing `AuthRateLimits:SharedAddresses`. | Before Phase 3 ships | A host change, so yours. Until then a bot using IPv6 is not rate limited, and fail2ban could not tell IPv6 visitors apart either. |

## 💡 Recommended alternative: rate limiting in the app first, fail2ban second

**fail2ban** watches a log file and, after N bad lines from one IP, adds a firewall rule banning that IP for a while. It works, but here it has three traps:

1. **Docker bypasses the normal firewall chain.** Docker-published ports are NATed before the `INPUT` chain, so the default fail2ban actions ban nothing. Bans must go in the `DOCKER-USER` chain.
2. **The log file moves every deploy.** `update.sh` removes and recreates the container, so `/var/lib/docker/containers/<id>/…-json.log` changes each time. The app would need to write its own auth log to the data mount (`/opt/wiki/data/logs/auth.log`) for fail2ban to follow.
3. **IPv6 visitors may all share one address.** The site has an AAAA record. Unless Docker's IPv6 is switched on, Docker's userland proxy can forward IPv6 connections so the app sees them all as coming from the bridge gateway (172.17.0.1 or similar). fail2ban would then ban *every* IPv6 visitor at once, and per-IP rate limits would lump them together. **Check this first** (Phase 1, step 1).

**ASP.NET Core's built-in rate limiter** (`AddRateLimiter`, already in the framework, no package) runs in the app, sees each request, needs no host changes, and can't lock out the whole internet by mistake. It slows a bot to a crawl. fail2ban adds value only when traffic is so heavy that even answering "429 Too Many Requests" costs too much, which is unlikely at our scale.

So: rate limiter now; fail2ban later if the auth log shows sustained attacks.

## Phases

Each phase is its own release, with a release record under `doc/` and a line in `PROJECT.md`, following [Deploying a release](deploying.md).

### Phase 0: owner tasks (no code)

- Answer D1–D5, or let the defaults stand.
- Open the email provider account (D1).
- Add the provider's SPF, DKIM and a DMARC record to the DNS of each **sending** domain. Suggested: send all mail from `magazedia.com` (`no-reply@magazedia.com`) to start with, and add per-site senders (`no-reply@cinepedia.wiki`…) later. Each site domain still needs a DMARC record of its own if it's to send.
- Create the Turnstile site (D2) with all five site domains plus their culture subdomains as allowed hostnames.
- Put the secrets in `/home/deploy/secrets/wikiwikiworld.env` (`Email__ApiKey`, `Turnstile__SecretKey`), using a masked-prompt script like `deploy/set-logweb-api-key.ps1`. The Turnstile *site* key is public and can live in `appsettings.Production.json`.

### Phase 1: rate limiting and the real client IP (no dependencies; can start now)

Done in development on 2026-12-13, with these differences from the steps below: the production check found Docker IPv6 off, so every IPv6 visitor arrives as `172.17.0.1`; that address is configured as shared and exempt from the limits (see D6) rather than changing the host. The forgot-password, resend and code-entry limits wait for those pages (Phases 3–4).

1. **Check which client IP the app sees.** Log `RemoteIpAddress` for a known IPv4 and a known IPv6 request in production. If IPv6 arrives as a Docker gateway address, fix that before anything else uses IPs: either turn on IPv6 in the Docker daemon (`"ipv6": true` with a fixed `/64` or ULA prefix, and `ip6tables`) or switch the userland proxy off. Both are host changes and need your approval.
2. **Add `AddRateLimiter`** with per-IP partitions, grouping IPv6 by its `/64` (one home or server usually owns a whole /64). Suggested limits, all tunable in config:

   | Endpoint | Limit per IP |
   |---|---|
   | `POST` Register | 5 per hour |
   | `POST` Login, `POST api/auth/token` | 10 per minute, 50 per hour |
   | `POST` Forgot password | 5 per hour |
   | `POST` Resend verification | 3 per hour |
   | `POST` Verification code entry | 10 per 15 minutes |

   Rejections return 429 with a localized "Too many attempts, try again in N minutes" page.
3. **Auth event log.** One structured log line per failed login, rejected registration, rate-limit hit and captcha failure, with the IP, the endpoint and the reason (never the password or the full email). This gives us evidence for whether fail2ban is ever needed, and is the line it would match.
4. **Registration honeypot and timing.** A hidden field that people never fill in, and a signed timestamp that rejects forms submitted under ~3 seconds after loading. Rejected bots get a normal-looking error. These cost nothing and stop the dumbest bots before any email is sent.

### Phase 2: sending email (needs D1)

1. An `IEmailSender`-style service, `TransactionalEmailService`, that sends one message through the provider's HTTP API with a typed `HttpClient` (standard resilience handler, retries off for the send POST since a retry could double-send unless the provider takes an idempotency key).
2. **Templates:** plain-text plus simple HTML, localized through `SharedResource` (en, ja, ar), branded with the site's name, and linking back to **the domain and culture the person signed up on** (store that site and culture on the account at sign-up, or put it in the verification record).
3. **Development must never mail real people.** The dev database is a copy of live and holds real addresses. In Development the service writes each message as an `.eml` file to `data/dev-mail/` instead of sending. An `Email__RedirectAllTo` setting can send everything to one test inbox for end-to-end checks on staging.
4. **Send caps per recipient**, so nobody can use our forms to flood a stranger's inbox: at most 3 verification or reset emails per address per hour and 10 per day, regardless of IP.
5. Bounce and complaint handling: start with the provider's dashboard. Add a webhook later only if bounces become a problem.

### Phase 3: email verification by link or code, then a one-off captcha (needs Phases 1 and 2, and D2, D3)

**Flow:**

1. Person submits Register. We create the account **unverified** and **don't sign them in**. We send one email that contains both a link and a 6-digit code, then show a "Check your email" page with a box to type the code, a "Resend" button (with a 60-second cooldown) and a "Wrong address?" link that lets them correct the email on the same pending account (their username stays theirs) and sends a fresh email.
2. The person either clicks the link (on any device) or types the code on the page they're already on.
3. Either way they land on **"One last check"**: the Turnstile widget and a Continue button. Passing it confirms the email, records `HumanCheckedAtUtc`, signs them in (on that device) and creates their `@page`.
4. The captcha never appears again for that account.

**Details that matter:**

- **The link's GET changes nothing.** Outlook Safe Links, Gmail and corporate scanners open links in emails before the person does. If the GET verified the account, a scanner would do it and the "one human check" would be skipped. So the GET only shows the captcha page; the **POST** after the captcha does the verifying. This is the reason the captcha sits after the link, as you suggested.
- **The code works on another device.** The "Check your email" page knows which account is waiting from a short-lived encrypted cookie (Data Protection) set at registration. On a different device, the person clicks the link instead, or goes to "Enter a code" and gives their username or email plus the code.
- **Storage:** a new table `EmailVerifications` (manual SQL via `db-update.sh`): `UserId`, `Purpose` (Verify / Reset / ChangeEmail), `Email` it was sent to, `LinkTokenHash` (32 random bytes, SHA-256), `CodeHash` (6 digits, HMAC with a server key), `CreatedUtc`, `ExpiresUtc` (link 24 hours, code 15 minutes), `FailedAttempts`, `ConsumedUtc`. Both link and code are single-use; sending a new one voids the old one. Five wrong codes voids it and the person must resend. Identity's built-in email-code provider is not used because it can't count failed tries or be voided after use.
- **Gate sign-in on verification:** set `IdentityOptions.SignIn.RequireConfirmedEmail = true`. Identity's `PreSignInCheck` applies it to both `PasswordSignInAsync` (the Login page) and `CheckPasswordSignInAsync` (`api/auth/token`), which then return `IsNotAllowed`. Login shows "Verify your email first" with a resend button; the token API returns 403 with a clear message.
- **Turnstile:** verify the token server-side against Cloudflare's `siteverify` endpoint with `HttpClient`, checking `success`, `hostname` and that the token hasn't been used. Add `https://challenges.cloudflare.com` to `script-src` (if a script-src is ever added) and to `frame-src` in the CSP. Development uses Cloudflare's published always-pass test keys. If Cloudflare is unreachable, fail **closed** with "Try again in a minute", because the whole point is the check.
- **Accessibility:** Turnstile supports keyboard and screen readers; the page also says which address the email went to and offers the resend.
- **Existing accounts (D3), and the release order:** the `db-update.sh` script that marks existing accounts verified and human-checked runs **before** the new image starts, because that image turns on `RequireConfirmedEmail`; in the other order MaggieTheBot's token requests fail until the script runs. The script selects accounts by "created before this moment" rather than a fixed list, and the release record notes the time it ran. `DevelopmentAccountSeeder` already sets `EmailConfirmed = true` for DevvyTheBot.
- **Admin:** `Admin/Users` shows Verified / Unverified and sign-up date, with a filter for unverified accounts.
- **Privacy page:** add the captcha provider and that the email address is used to send account emails.

### Phase 4: password reset (needs Phase 2; can ship before or with Phase 3)

1. **"Forgot password?"** link on Login. The form takes a username **or** email.
2. **Same answer either way:** "If an account matches, we've sent an email." No hint whether the account exists. Rate limited (Phase 1) and send-capped (Phase 2).
3. The email has a link and a 6-digit code, like verification, using the same `EmailVerifications` table with `Purpose = Reset`. Link lasts 1 hour, code 15 minutes.
   - **The reset code works only in the browser that asked for it** (the same encrypted pending cookie as verification). On another device, use the link. Don't loosen this: if anyone who knows a username could request resets and type codes, then 5 guesses per code and 10 emails a day give about 50 guesses a day at a 1-in-a-million code, roughly a 2% chance a year of taking over any given account, admins included. For email verification the code may be entered on another device, because an unverified account has nothing worth taking.
4. The link's GET shows the "Choose a new password" form; only the POST changes anything (same scanner reason).
5. Resetting a password:
   - also confirms the email (they've just proved they can read it), so a stranded unverified user can recover;
   - updates the security stamp, which the existing cookie validator and JWT check already use, so every other session and API token is signed out;
   - clears any lockout;
   - sends a "Your password was changed" notice to the address.
6. Disabled accounts (`IsDisabled`) get no reset email.

### Phases 2–4 as built

Built 2026-12-14 and checked end to end in development (Files delivery, Turnstile test keys). Where it differs from the plan above:

- **One rate limit for every email-sending form** (`AccountEmail`, 5 an hour per client): Resend, Wrong address and Forgot password share it, instead of separate resend and forgot limits. Code entry, the captcha page and the reset form share a second one (`Code`, 10 per 15 minutes).
- **Codes are hashed with SHA-256 and a random per-row salt**, not HMAC with a server key. The 5-try limit per code and the code-entry rate limit are what protect a 6-digit code; a server key would only matter if the database leaked within the code's 15 minutes.
- **No site or culture is stored.** Links use the host of the request that sent them, so they go back to the site and language the person was on.
- **The "Wrong address?" fix skips the 60-second cooldown** so the first email to the corrected address goes at once. The per-address caps still apply.
- **A leftover verification link stops working once the account is verified** (by another link, a code, or a password reset), so it can never sign anyone in later.
- **A password reset on an account never checked by a person shows the captcha** on the "Choose a new password" form. That closes the gap where a bot signs up, ignores the verification email, and uses Forgot password to get in without the check.
- **Not done yet:** the Verified column and filter on `Admin/Users` (another session is editing that page), and a webhook for bounces.

**What the release needs, in order:**

1. **D1:** the Postmark server token in `/home/deploy/secrets/wikiwikiworld.env` as `Email__ApiKey`, and the sending domain verified in Postmark (DKIM and Return-Path DNS records). Change `Email:FromAddress` in `appsettings.Production.json` if the address differs.
2. **D2:** a Turnstile widget covering every production hostname (check Cloudflare's per-widget hostname limit against every site and language host), with `Turnstile__SiteKey` and `Turnstile__SecretKey` in the same secrets file. **The new image refuses to start without them** (options are validated at startup); this is deliberate, so a missing key shows up at deploy rather than as a broken sign-up page.
3. **Schema:** `AddEmailVerifications.sql` through `deploy/db-update.sh`, with `CheckEmailVerificationsBefore.sql` and `VerifyEmailVerifications.sql`. The table and column are unused by the running image, so this can go first.
4. **D3:** review the current account list, then run `MarkExistingAccountsVerified.sql` (check with `VerifyExistingAccountsVerified.sql`) **just before** starting the new image, and note the time in the release record.
5. The Postmark request has only been tested against the file sink. Postmark's test server token accepts a request without delivering it; use it once to check the payload before the real token goes in.
6. Deploy the image, then sign up a test account on production, verify it by link and by code, reset its password, and delete it.

### Phase 5: account settings and clean-up (after Phase 3)

- **Settings → Account:** change password (needs current password), change email (sends a code to the **new** address and only switches after it's entered; tells the **old** address it happened), and "Sign out everywhere" (updates the security stamp).
- **Unverified-account clean-up (D4):** a hosted service that runs daily and, once approved, deletes accounts that are unverified, older than 7 days and have no content. Until approved it logs what it would delete.
- **@page creation moves** from Register to the moment of verification, so bots never get a user article.

### Phase 6: hardening, only if the logs show a need

- **fail2ban** (D5), using the Phase 1 auth log at a stable path, banning in `DOCKER-USER`, IPv4 and IPv6, with a ban time of an hour and an allow-list for your own IPs.
- **Disposable email domains:** reject sign-ups from throwaway mail services, using a blocklist file kept in `data/` so it can be updated without a release.
- **Breached-password check:** reject passwords found in Have I Been Pwned's Pwned Passwords range API (k-anonymity: only the first 5 characters of the SHA-1 hash leave the server). With that in place, the uppercase/lowercase/symbol rules could be relaxed in favour of length, as NIST SP 800-63B recommends.
- **New-account limits:** for the first few days, or until N accepted edits, cap private messages per day, hold uploads for review, and limit how many external links an edit may add. This is where wiki spam usually comes from once bots get past sign-up.
- **Admin tools:** "Disable and revert all edits" for a spam account.

## Order and dependencies

```
Phase 0 (owner) ─┬─► Phase 2 (email) ─┬─► Phase 3 (verify + captcha) ─► Phase 5
                 │                     └─► Phase 4 (reset)
Phase 1 (rate limits, IP check) ───────────► Phase 3
Phase 6: only on evidence
```

Phase 1 can start today. Phases 2–4 wait on the email provider account and DNS records.

## Checks for each phase

- Build, analyzers and existing tests pass.
- End-to-end checks in the browser on the dev site with DevvyTheBot and throwaway accounts: register → `.eml` in `data/dev-mail/` → link on a second browser profile → captcha (test key) → signed in; the same with the code; resend cooldown; five wrong codes; expired code; reset by username and by email; reset for an unknown address gives the same page; old sessions and API tokens stop working after reset; 429 after the limit; unverified login refused on the page and the API.
- ja and ar pages show translated text and the right direction.
- Production after each release: one real sign-up and one real reset to an inbox you control, and DMARC reports clean.

## Not in this plan

- Social or passkey sign-in.
- Two-factor authentication (worth a later plan; Identity supports authenticator apps out of the box).
- Moving DNS behind Cloudflare's proxy. It would add bot filtering at the edge, but changes TLS, the ACME flow and the client-IP handling, so it's its own decision.
