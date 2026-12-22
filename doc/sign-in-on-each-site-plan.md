# Plan: account forms on the site you're on, one login behind them

Drafted 2026-12-22. **Phase 1 was [deployed on 2026-12-22](release-sign-in-on-each-site-2026-12-22.md).** Phase 0's separate captcha fix was never released, because phase 1 includes the repair. Phase 3's redirects and home page were built with it. How it works now is described in [central-sign-in.md](central-sign-in.md); this page keeps the reasons and what is left.

Two things differ from the plan below: the check before showing a form is a plain redirect rather than an OpenID Connect request, which would have logged an error and left cookies behind on every logged-out click; and wikis without an email sender use Magazedia's forms automatically.

## Goal

- Login, sign-up, email confirmation and password reset happen on the site the visitor is using, in its own design and address.
- A login on one site still counts on the others.
- Every login passes through `wikiwikiworld.org`, the platform's SSO address, without stopping on a page there.

## What visitors would see

| Situation | Today | After |
| --- | --- | --- |
| Log in on Magazedia | Form on wikiwikiworld.org | Form on Magazedia |
| Sign up on Magazedia, open the emailed link, pass the captcha | All on wikiwikiworld.org | All on Magazedia |
| Click Log in on Cinepedia when already logged in on Magazedia | Logged in, no form | The same |
| Click Log in on Cinepedia when logged in nowhere | Form on wikiwikiworld.org | Form on Cinepedia |
| Log in on magazedia.org (the catalogue) | Form on wikiwikiworld.org | Form on Magazedia, then back |

Browsers do not let one domain read another's cookies. So "already logged in" can only be discovered by a quick redirect through a shared address: `wikiwikiworld.org`, called **the SSO site** below. The redirect has no page of its own; its address may flash in the address bar.

## How it works

**1. Clicking Log in: ask first, then show the form.**
The site sends the browser to the SSO site with the standard "don't show anything" request (OpenID Connect `prompt=none`, which `ConnectController.AuthorizeAsync` already answers). If there is a session there, the visitor returns logged in. If not, the visitor returns with `login_required` and the site shows its own form. `RetryOnceAsync` must treat `login_required` as normal rather than as a failure. A marker on the return address stops a second check, so blocked cookies cannot cause a loop.

**2. After logging in, signing up or confirming an email: tell the SSO site.**
The site checks the password itself (every site shares the database) and starts its own session. The browser then makes a round trip:

1. site → SSO site, which stores a random value in a short-lived cookie
2. SSO site → site, which proves the session with a code tied to that value, valid for 60 seconds
3. site → SSO site, which checks the code against its cookie and starts the shared session
4. SSO site → the page the visitor wanted

The random value matters. Without it, someone could send a victim a link that silently logs them in to the attacker's account. The code also carries "Remember me" and the account's security stamp, and is refused if the account is disabled or its password has changed. It uses Data Protection, so there is no schema change. Return addresses are limited to configured sites.

If the round trip fails, the visitor is still logged in to the site they used. Only the automatic login elsewhere is lost.

**3. Logging out.**
The site ends its own session, then sends the SSO site a signed 60-second logout request for that account. This replaces today's reliance on a stored token, and with it the extra "Log out?" question after 14 days. As now, sessions already open on other domains stay open.

**4. magazedia.org.**
It is a separate application and stays an ordinary client. When it needs a form, the SSO site sends the visitor to Magazedia's form and then resumes.

## Decided: wikiwikiworld.org is the SSO address

Decided by the owner on 2026-12-22. WikiWikiWorld is the platform under every site, so every login passes through it, including logins on Magazedia. No site is special, and magazedia.org keeps its current login address.

**Known limit.** Safari's tracking prevention is on by default. It [counts redirects of this kind and deletes data](https://webkit.org/tracking-prevention/) for domains it has classified as trackers when the visitor has not interacted with them in 30 days of browser use. Firefox has a similar protection in strict mode, and Chrome when third-party cookies are blocked ([MDN](https://developer.mozilla.org/en-US/docs/Web/Privacy/Guides/Bounce_tracking_mitigations)). No exemption for logins is documented, and whether `wikiwikiworld.org` would be classified is not known. If it were, that visitor would see the login form on the second site instead of being logged in automatically. The site they logged in to is unaffected.

So the design must never depend on the shared session being there. Log counts of silent checks that found a session and those that did not, without account names, so a problem shows up.

## Still open: what does "automatically" mean?

- **On clicking Log in (default).** One click, no password. This is what happens today.
- **Also on arrival from one of our other sites (optional, phase 4).** When a logged-out visitor follows a link from Magazedia to Cinepedia, Cinepedia checks once and they arrive logged in. Limited to page views whose referrer is one of our sites, and once per browser session.
- **Not recommended: checking every new visitor.** It redirects every first visit, slows it down, interferes with page caching and search engines, and is the behaviour tracking protection looks for.

## Work

**Phase 0: now.** Release the captcha host fix already in the working tree. Sign-ups fail until then. It is a small change and does not commit us to anything below.

**Phase 1: forms on each site.**
- `AccountPageFilter`: stop sending wikis' account pages away; Log in and Contribute do the silent check first.
- `CentralSignInSetup`: handle `login_required`.
- New round-trip endpoints for login and logout, called after Login, Confirm email and Logout. A password reset ends at the login form, as now.
- `ConnectController.AuthorizeAsync`: send interactive requests from magazedia.org to Magazedia's form.
- `SignInHostMiddleware`: the SSO site answers only the login endpoints, its home page and redirects from old account addresses. `CentralSignInOptions` gains the host whose form magazedia.org uses, `en.magazedia.com`.

**Phase 2: configuration.**
- Email: sending is set up per site, and only Magazedia and the login site have it. Cinepedia, Fanfare, CRTR and Makers each need a sender before their sign-up and reset forms work. Default: reuse Magazedia's Zoho sender with the site's own name, as was done for the login site. Until a site has one, its Contribute and Forgot password links should go to Magazedia's forms.
- Captcha: check that the Cloudflare widget lists every host that shows a form. Magazedia's worked on 2026-12-20; the others are unchecked.

**Phase 3: release and tidy up.**
- Old `wikiwikiworld.org` account addresses redirect to Magazedia. Emailed links keep working, because browsers carry the part after `#` through a redirect.
- Keep a short home page at `wikiwikiworld.org/` for anyone who looks the address up: what WikiWikiWorld is, and links to its sites.
- Remove the SSO site's form styling and email sender once nothing uses them.
- Update `PROJECT.md`, `central-sign-in.md` and the Privacy page if it names the login site.

**Phase 4 (optional).** Automatic login on arrival from a sister site.

## Checks before release

- Rework `tests/e2e/central-sign-in.mjs`: every form stays on the site it was opened on; the address never rests on the SSO site; login carries to a second domain; logout; Remember me; reset; disabled account; blocked cookies; both magazedia.org roles.
- Attack checks: a code used in another browser, reused, expired, or for a disabled account; a return address outside our sites; a forged logout link.
- Run the captcha with its host check **on**, against a local stand-in. Leaving it off in development is how the 2026-12-20 fault was missed.
- Safari and Firefox by hand, since the automated run uses Chromium only.
- After release: one real sign-up, login, reset and logout on Magazedia, plus Cinepedia and magazedia.org.

## Effect on people and rollback

The wikis' session cookie keeps its name and domain, so nobody on a wiki is logged out by the release. magazedia.org needs no release. Passwords saved in browsers for Magazedia before 2026-12-20 will be offered again; ones saved for `wikiwikiworld.org` will not.

There is no schema change, so rollback is the previous image.

## Alternative considered: switch the central login off

Removing `CentralSignIn__Authority` puts the forms back on Magazedia with no new code. It would also stop magazedia.org logins, end login sharing between sites, and log everyone out once. It is a fallback, not the fix.
