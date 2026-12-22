# Central login (wikiwikiworld.org)

Live since December 20, 2026, at first with its forms on `wikiwikiworld.org`. The version described here, with the forms on each site, was [deployed on December 22, 2026](release-sign-in-on-each-site-2026-12-22.md). The reasons are in [the plan](sign-in-on-each-site-plan.md).

One login covers every wiki, every language edition, and magazedia.org. Visitors log in, register, confirm their email and reset their password on the site they are using. `https://wikiwikiworld.org`, the platform's own address, is the SSO site: browsers are redirected through it, and it shows no page on the way. It is served by this same application and is not a wiki. It answers the login endpoints, a short home page and static files, sends old account addresses to Magazedia, and answers 404 for everything else.

## What visitors see

- **Log in** or **Contribute** first asks the SSO site whether it knows the browser. If so, the visitor is logged in without a form. If not, the site shows its own form.
- Editions of one wiki (`en.`, `ja.`, `ar.magazedia.com`) share a session cookie, so a login on one is a login on all at once. A separate domain, such as Cinepedia, needs one click on Log in, with no password. Browsers do not let one domain read another's cookies.
- A wiki without an email sender cannot verify addresses or reset passwords, so its registration and reset pages open on `FormsHost` (Magazedia). Registration returns to the wiki it began on, logged in. A reset ends at Magazedia's login form. Someone who logs in there with an unverified account can follow a link to Magazedia's login form, which offers a new email, and returns once verified.
- magazedia.org has no forms of its own. Its visitors use Magazedia's and return.
- **Log out** ends that wiki's session and the shared one. Sessions already open on other domains stay until they expire or are logged out there. A password change or disabled account ends all of them (within 15 minutes on magazedia.org).
- If the browser refuses or deletes the SSO site's cookies, each site's own login still works. Only being recognised on the next site is lost.

## How it works

**The check.** `AccountPageFilter` sends a logged-out visitor who opens Login or Register to `/connect/session/check`, which returns them with `sso=found` or `sso=none`. With `none`, the wiki shows its form. With `found`, it logs them in through OpenID Connect with `prompt=none`; any failure ends at the form.

**Sharing a new session.** After a login or a confirmed email, `SessionController` redirects the browser through four addresses:

1. SSO site `/connect/session/start`: stores a random value in a `__Host-` cookie.
2. Wiki `/signin-handoff`: proves its session with a code holding that value, the account, its security stamp and "Remember me". The code lasts one minute.
3. SSO site `/connect/session/finish`: compares the code with the cookie, checks the account again, deletes the cookie and starts the shared session.
4. The page the visitor wanted.

The random value makes a code useless in any other browser, so a link cannot log someone in to a stranger's account. Codes are Data Protection values, with nothing stored. Visitors are only ever sent to configured wiki hosts.

**Logging out.** The wiki sends the SSO site a one-minute code naming the account. A link without one logs nobody out.

**Outside clients.** Authorization code flow with PKCE. [OpenIddict](https://documentation.openiddict.com/) is the server; ASP.NET Core's OpenID Connect handler is the client. When nobody is logged in, `/connect/authorize` sends the visitor to `FormsHost`, and `/signin-continue` there resumes the waiting request. A request that returns still unrecognised gets `login_required` instead of another form, so blocked cookies cannot cause a loop. A client cannot demand the password again (`prompt=login` is refused).

The code is in `src/WikiWikiWorld.Web/SignIn`; `CentralSignInSetup` registers it.

| Client | Type | Learns |
| --- | --- | --- |
| `wikis` | Public, PKCE. All hosts in `SiteConfiguration`, registered at startup | The account ID; the rest comes from the shared database |
| `magazedia-org` | Confidential, PKCE | Account ID, username, picture address, and `catalogue_access` (`view` or `edit`) |

- The wikis run in the same process as the SSO site, so they reach it over loopback (`UseLoopbackBackchannel`). TLS still checks the certificate's name.
- magazedia.org keeps an 8-hour session and repeats the `/connect/userinfo` request every 15 minutes. A removed role, disabled or deleted account, or new security stamp therefore takes effect there within 15 minutes.
- Signing and encryption keys are created in `data/signin-keys`. They are not in the nightly backup. Losing them only interrupts logins in progress and makes magazedia.org users log in again.
- Codes and tokens for clients are in the four `OpenIddict*` tables. Old ones are pruned daily.
- The session cookie is sent to every subdomain of a multi-edition wiki, including `stats.magazedia.com`. It is HttpOnly, Secure and encrypted. Do not point a subdomain at a service run by someone else.
- Log event 7104 records, per wiki, whether a check recognised the browser. A falling share can mean browsers are deleting the SSO site's cookie. Event 7105 records a login that was not shared.

## Roles for the magazedia.org catalogue

**Catalogue Viewer** may look; **Catalogue Editor** may also make changes. Administrators can do both. Assign them as described in [roles and trusted domains](roles-and-trusted-domains.md). Nobody else gets past the "You don't have access" page.

## Settings

| Setting | Value |
| --- | --- |
| `CentralSignIn__Authority` | `https://wikiwikiworld.org` |
| `CentralSignIn__FormsHost` | `en.magazedia.com`, in `appsettings.Production.json`. Must be a configured wiki domain, and able to send email |
| `CentralSignIn__Clients__0__ClientId` | `magazedia-org` |
| `CentralSignIn__Clients__0__DisplayName` | `Magazedia collection catalogue` |
| `CentralSignIn__Clients__0__BaseUrl` | `https://magazedia.org` |
| `CentralSignIn__Clients__0__MayReadCatalogueAccess` | `true` |
| `CentralSignIn__Clients__0__Secret` | Host secrets file only; the same value is `SignIn__ClientSecret` on the magazedia.org server |
| `Email__Sites__0__FromAddress` | `accounts@magazedia.com` (already in the host secrets file) |
| `Email__Sites__0__ApiKey` | Host secrets file only: the same Zoho Agent key as `Email__Sites__1__ApiKey` (already there) |

Each wiki sends its own account emails, so its forms need an `Email:Sites:{SiteId}` sender. Only Magazedia (1) has one. In production, every configured sender must have a key or the app won't start. The SSO site no longer sends email: once this version has proved itself, remove both `Email__Sites__0__` settings from the host secrets file. Keep them until then, because a rollback needs them.

A wiki that gets its own sender also needs its host in the Cloudflare Turnstile widget's hostnames. Magazedia's worked on 2026-12-20; the others have not been checked.

## Launch checklist (first launch, December 20, 2026)

Each step needs the owner's approval. Steps 1–3 change nothing visitors can see.

1. Apply `AddCentralSignIn.sql` with `CheckCentralSignInBefore.sql` and `VerifyCentralSignIn.sql` through the [maintenance runner](database-maintenance.md). It adds two roles and four tables.
2. Release this build with the feature off. Logins work as before.
3. Add `wikiwikiworld.org` and `www.wikiwikiworld.org` to the certificate (the app already answers the HTTP challenge for any host), and add `wikiwikiworld.org` to the Cloudflare Turnstile widget's hostnames. Without the second, registration and password reset fail.

   **Steps 1–3 done 2026-12-20:** the database script and the switched-off release ([record](release-central-sign-in-off-2026-12-20.md)), the certificate (valid to 2027-03-20, 25 names) and the Turnstile hostname. The login site's email sender is in the host secrets file. Step 4 is next.

   **Steps 4–5 done 2026-12-20 at 22:29 UTC:** the login settings and a new client secret (generated on the host, copied host to host, never displayed) are in the secrets file, and the container was recreated with `update.sh` on the same image so Docker reread the file. The login keys were created in `/opt/wiki/data/signin-keys`. magazedia.org was released from its `central-sign-in` branch as `magazedia-org:20261220-223143001-eae34c3d6dfa` with `SignIn__ClientSecret` in `/home/deploy/magazedia.env`. Checked over public HTTPS: discovery on `wikiwikiworld.org`, and Login, Register and Forgot password on the wikis and the magazedia.org catalogue all reach the login site's forms. A real login, sign-up, logout and reset were left to the owner. Secrets-file backups from before each change sit beside the file on the host.
4. Add the remaining settings above to `/home/deploy/secrets/wikiwikiworld.env` and restart. Check login, registration, logout and reset on Magazedia and Cinepedia.
5. Add the secret to `/home/deploy/magazedia.env` on the magazedia.org server and release that site.

**Rollback:** remove `CentralSignIn__Authority` from the secrets file and run `/home/deploy/update.sh <running image tag>`; a plain `docker restart` does not reread the file. The tables and roles can stay.

Before step 4, check whether the [DMCA agent registration](../PROJECT.md) should list the new domain.

## Local testing

`create-dev-cert.ps1` now includes `wikiwikiworld.org.localhost`. It replaces the trusted development certificate, so run it yourself when convenient. Until then, `https://ar.localhost:<port>` works as the login site because the existing certificate covers it.

`tests/e2e/central-sign-in.mjs` drives headless Chromium through 62 checks in about a minute and a half: registration on a wiki, from a wiki without email and from magazedia.org; every site; both roles and role removal; logout; a repeated login form; Remember me; password reset; a disabled account; codes that are stolen, reused, changed, stale or expired; forged links; and lost or blocked cookies. It also checks that no page is ever shown on the SSO site. It creates accounts and edits them directly, so run it only on a disposable copy of the development database. Its header lists the environment variables; run the wiki with `CentralSignIn__FormsHost=en.magazedia.com.localhost` and the test addresses in `AuthRateLimits__SharedAddresses`, and magazedia.org with `SignIn__CheckIntervalSeconds=3` so role changes appear quickly.

Not covered locally: the production certificate, real Turnstile hostname checks, Zoho delivery and Safari or Firefox. Development turns the Turnstile hostname check off, so these checks passed while production refused every sign-up on the login site from 2026-12-20 to 2026-12-22 (`TurnstileVerifier` accepted only wiki hosts). To exercise the check, run a disposable copy with `Turnstile__VerifyHostname=true`, `Turnstile__VerifyEndpoint` pointing at a local stub, and `magazedia.com` and `en.magazedia.com` added (in that order) to the first site's domains, reached with `curl --resolve`: the verifier refuses names ending in `.localhost`. Checked this way on 2026-12-22.

Also start the build once with `--environment Production` before a release that changes these settings, on a disposable database with dummy secrets, and follow `/Account/Login` and `/Account/Register` on every host. Development hides differences such as the hostname check. Done on 2026-12-22: it starts, refuses to start when `FormsHost` is not a wiki domain, and every host ends at a form on the right wiki.
