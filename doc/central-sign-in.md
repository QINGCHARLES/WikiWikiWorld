# Central login (wikiwikiworld.org)

Built December 20, 2026. **Not deployed; off until `CentralSignIn:Authority` is set.**

One login covers every wiki, every language edition, and magazedia.org. Login, registration, email confirmation and password reset happen only on `https://wikiwikiworld.org`. That host is served by this same application and is not a wiki: it answers account pages, the login endpoints and static files, and 404 for everything else.

## What visitors see

- **Log in** or **Contribute** on any site opens the login site, and afterwards returns to the page they came from. Someone already logged in there comes straight back without a form.
- Editions of one wiki (`en.`, `ja.`, `ar.magazedia.com`) share a session cookie, so a login on one is a login on all at once. A separate domain, such as Cinepedia, needs one click on Log in, with no password. Browsers do not let one domain read another's cookies.
- **Log out** ends that wiki's session and the login site's. Sessions already open on other domains stay until they expire or are logged out there. A password change or disabled account ends all of them (within 15 minutes on magazedia.org).
- The login site uses the language of the wiki the visitor came from.
- A "Remember me" session older than 14 days asks "Log out?" on the login site before finishing, because the daily cleanup has removed the record its logout relies on. Checked locally on 2026-12-20, as was an ordinary logout with an expired ID token, which returns straight to the wiki.

Turning the feature on changes the session cookie's name and domain, so **everyone logs in once more**. Turning it off again does the same.

## How it works

OpenID Connect authorization code flow with PKCE. [OpenIddict](https://documentation.openiddict.com/) is the server; ASP.NET Core's OpenID Connect handler is the client. The code is in `src/WikiWikiWorld.Web/SignIn`; `CentralSignInSetup` registers it.

| Client | Type | Learns |
| --- | --- | --- |
| `wikis` | Public, PKCE. All hosts in `SiteConfiguration`, registered at startup | The account ID; the rest comes from the shared database |
| `magazedia-org` | Confidential, PKCE | Account ID, username, picture address, and `catalogue_access` (`view` or `edit`) |

- The wikis run in the same process as the login site, so they reach it over loopback (`UseLoopbackBackchannel`). TLS still checks the certificate's name.
- magazedia.org keeps an 8-hour session and repeats the `/connect/userinfo` request every 15 minutes. A removed role, disabled or deleted account, or new security stamp therefore takes effect there within 15 minutes.
- Signing and encryption keys are created in `data/signin-keys`. They are not in the nightly backup. Losing them only interrupts logins in progress and makes magazedia.org users log in again.
- Codes and tokens are in the four `OpenIddict*` tables. Old ones are pruned daily.
- The session cookie is sent to every subdomain of a multi-edition wiki, including `stats.magazedia.com`. It is HttpOnly, Secure and encrypted. Do not point a subdomain at a service run by someone else.

## Roles for the magazedia.org catalogue

**Catalogue Viewer** may look; **Catalogue Editor** may also make changes. Administrators can do both. Assign them as described in [roles and trusted domains](roles-and-trusted-domains.md). Nobody else gets past the "You don't have access" page.

## Settings

| Setting | Value |
| --- | --- |
| `CentralSignIn__Authority` | `https://wikiwikiworld.org` |
| `CentralSignIn__Clients__0__ClientId` | `magazedia-org` |
| `CentralSignIn__Clients__0__DisplayName` | `Magazedia collection catalogue` |
| `CentralSignIn__Clients__0__BaseUrl` | `https://magazedia.org` |
| `CentralSignIn__Clients__0__MayReadCatalogueAccess` | `true` |
| `CentralSignIn__Clients__0__Secret` | Host secrets file only; the same value is `SignIn__ClientSecret` on the magazedia.org server |
| `Email__Sites__0__FromAddress` | `accounts@magazedia.com` (already in the host secrets file) |
| `Email__Sites__0__ApiKey` | Host secrets file only: the same Zoho Agent key as `Email__Sites__1__ApiKey` (already there) |

Every sign-up and password reset happens on the login site, which is site 0. Account email is sent per site, so the login site needs its own `Email:Sites:0` sender, or it reports "Registration is currently unavailable on this site." The owner chose on 2026-12-20 to reuse Magazedia's Zoho sender rather than set up `wikiwikiworld.org` in Zoho, so emails come from `accounts@magazedia.com` under the name WikiWikiWorld. Both settings were added to the host secrets file that day; they take effect at the next restart and are unused while the login is off. Keep them out of `appsettings.Production.json`: in production, every configured sender must have a key or the app won't start. The sender's display name is `CentralSignIn:SiteName` (WikiWikiWorld). For local testing, set `Email__Sites__0__FromAddress` to any address; development writes the mail to files.

## Launch checklist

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

`tests/e2e/central-sign-in.mjs` drives headless Chromium through 28 checks in about a minute: registration with the emailed code, every site, both roles, role removal, logout, a lost login cookie, Remember me, password reset and a disabled account. It creates accounts and edits them directly, so run it only on a disposable copy of the development database. Its header lists the environment variables; run the wiki with `Email__Sites__0__FromAddress` set, and magazedia.org with `SignIn__CheckIntervalSeconds=3` so role changes appear quickly.

Not covered locally: the production certificate, real Turnstile hostname checks, Zoho delivery and Safari or Firefox.
