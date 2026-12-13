# Plan: copyright agent, takedowns, Terms, Report article and Watch article

Written 2026-12-04. Nothing in this plan has been built or applied yet.

## Where things stand today

| Feature | What a reader sees | What exists behind it |
| --- | --- | --- |
| **Report article** (article "⋯" menu) | A menu item | `href="#"` ([View.cshtml:245](../src/WikiWikiWorld.Web/Pages/Article/View.cshtml)). No page, table or queue. |
| **Watch article** (same menu) | A menu item | `href="#"` ([View.cshtml:227](../src/WikiWikiWorld.Web/Pages/Article/View.cshtml)). The profile Watchlist tab and "Watchlist alerts" card are "Coming soon" placeholders. |
| **Notifications** (account menu) | Owner inbox at `/@user/notifications` | [Talk replies implemented in development](notifications-plan.md). Watching remains planned. |
| **Copyright & DMCA** (footer, sitemap) | A link to `/dmca:` | The route is registered in `Program.cs`, but there is no `Dmca.cshtml`: 404. |
| **Terms of Use** (footer, sitemap) | A link to `/terms:` | Same: route only, 404. |
| **US copyright agent** | Nothing | No agent is registered with the US Copyright Office (as far as the repository records). |

Two further gaps matter for takedowns:

- **Deleting doesn't take a file down.** `ArticleRevisionService.DeleteArticleAsync` soft-deletes the article's
  `ArticleRevisions` only. The uploaded bytes stay in `/app/data/sitefiles` and stay public at their `/sitefiles/...`
  address. `UseStaticFiles` serves that folder without checking the database. The AVIF display copies
  (`.w640.avif` and so on) and the share-preview JPEG beside them stay public too. Older revisions of a File article
  have their own files and stay reachable as well.
- **The app cannot send email.** There is no SMTP or mail package in the solution. Anything that "notifies" someone
  must use the site itself (private messages, the notifications page) or a person's own mailbox.

## Order of work

1. **Phase 0, owner only (no code):** set up the legal entity, mailbox and phone, then register the copyright agent.
2. **Phase 1:** stop the dead links misleading people, and publish the DMCA page.
3. **Phase 2:** takedown tooling, so that a valid notice can actually be acted on, and undone after a counter-notice.
4. **Phase 3:** Terms of Use page.
5. **Phase 4:** Report article.
6. **Phase 5:** Watch article, watchlist and notifications.

Phases 0 to 2 are the legal exposure; 3 to 5 are product features. Phase 1's quick fixes can ship at once.

---

## Phase 0: register a DMCA designated agent (owner action)

**Status (2026-12-04): registered.** Service provider "Magazedia", designation **DMCA-1088518**, Active, expires
2029-12-04 (recorded in [PROJECT.md](../PROJECT.md#copyright-agent-dmca)). Phase 1's DMCA page still needs the filed
details from the owner: legal name, street address, agent name or role, agent address, phone, email, and the
alternate names listed. Step 7, the repeat-infringer policy (D4), is still open.

### Why it matters

Under 17 U.S.C. § 512, a site that hosts material uploaded by users (§ 512(c)), or links to it (§ 512(d), the
DownloadsBox links), is shielded from money damages for that material only if it does all of the following:

- registers a designated agent with the US Copyright Office;
- shows the same agent details on its website;
- removes or disables access to material "expeditiously" when it gets a valid notice;
- adopts, publishes and reasonably enforces a policy of terminating repeat infringers (§ 512(i)).

Magazedia hosts magazine cover scans and links to full copies, so this is the most exposed of the five sites.

**What registration covers here.** § 512(c) protects material stored "at the direction of a user". It does not
protect what the operator posts itself.

- **Covers.** MaggieTheBot is the operator's own account, so the covers it uploads rest on fair use, not on the safe
  harbor. The owner's position (2026-12-04): showing a cover to identify the issue an article is about is fair use,
  and a takedown notice for a cover is unlikely. This plan proceeds on that basis. If a notice for a cover does
  arrive, it goes through the same takedown process as anything else.
- **Downloads.** Members submit files at `/wiki:upload`. An administrator checks each file for malware, checks that
  it matches what the member described, and credits the member as "Provided by". The owner compares this to
  YouTube's checks before a video goes up. A review queue does not by itself lose the safe harbor. In
  [Mavrix v. LiveJournal](https://cdn.ca9.uscourts.gov/datastore/opinions/2017/08/30/14-56596.pdf) (9th Cir.,
  amended 2017, pp. 20–22), the court said manual screening "for infringement or other harmful material" can still
  count as making users' posts accessible. It drew the line at "extensive, manual, and substantive" review.
  LiveJournal's moderators approved about a third of submissions, chosen for their content. To stay on the right side
  of that line:
  - Keep the check to malware, whether the file matches the submission, and whether the claimed copyright exemption
    is credible. Do not pick which issues to accept on editorial grounds.
  - Keep the member as "Provided by", as the queue already does. A download record an administrator adds directly,
    not from a submission, is the operator's own post.
  - What the reviewer sees still counts. Infringement that is "objectively obvious" to a reasonable person is "red
    flag" knowledge (Mavrix, p. 24). When the reviewer sees that, the file has to be rejected, notice or no notice.
    The likeliest case is a recent issue of a magazine still in print, submitted under the fair-use exemption.

Registration is cheap and worth doing either way. What a lawyer should still look at is listed at the end of this
plan.

### Facts checked (2026-12-04)

Sources: [37 CFR 201.38](https://www.law.cornell.edu/cfr/text/37/201.38) and the
[DMCA Designated Agent Directory FAQ](https://www.copyright.gov/dmca-directory/faq.html).

- **Where:** the online DMCA Designated Agent Directory at [dmca.copyright.gov](https://dmca.copyright.gov/), through an
  account you create there. Video tutorials are on the
  [Copyright Office help page](https://help.copyright.gov/Contact/s/dmca-form). Paper filings have not been accepted
  since 2018.
- **Fee:** $6 per designation, amendment or resubmission. Alternate names cost nothing extra. The Copyright Office
  [proposed a new fee schedule in March 2026](https://www.federalregister.gov/d/2026-05529). This plan has not checked
  whether that proposal changes the $6, so look at the fee shown when paying.
- **Expiry:** a designation expires three years after it is registered unless it is amended or resubmitted; either
  starts a new three-year term. The system emails reminders 90, 60, 30 and 7 days before expiry. The FAQ warns that
  service providers "risk losing the safe harbor protections" if it lapses. **Record the expiry date in PROJECT.md** so it
  is not left to one inbox.
- **One designation per legal entity.** Related companies that are separate legal entities each need their own
  designation. One operator running all five sites needs **one** designation, listing every site name and domain as
  an alternate name (see the list below).
- **What the designation contains:**
  1. **Service provider:** full legal name and **physical street address**. A P.O. box is refused "except in
     exceptional circumstances", such as a demonstrable threat to someone's personal safety, and needs a written
     waiver request to the Register of Copyrights (no fee).
  2. **Alternate names:** every name the public would likely use to look you up, including website addresses.
  3. **Designated agent:** a person ("Jane Doe"), a position ("Copyright Agent"), a department, or a third-party
     takedown service. Only one agent per service provider.
  4. **Agent contact:** mailing address (a street address **or a P.O. box**, no waiver needed), telephone number and
     email address.
  5. **Administrative contacts:** a primary contact's name, phone and email, plus the provider's own phone and email.
     These are for the Office only and are not shown publicly.
- **What becomes public:** the directory shows the designation, and 201.38(b)(1) requires the service provider's
  street address to appear on the website too. **If the operator is an individual, that means a home address is
  published** unless another address or a waiver is used (decision D1).
- **Timing:** neither the FAQ nor the regulation says that a designation applies retroactively. Treat protection as
  starting only once the designation is registered, so register first and quickly. It is cheap.

### Alternate names to list

Taken from `appsettings.Production.json` and the certificate list in `doc/server-rebuild.md`:

- Magazedia; magazedia.com, en.magazedia.com, ja.magazedia.com, ar.magazedia.com; magazedia.wiki (redirects to
  magazedia.com); static.magazedia.com (configured as the CDN address, though no code uses it yet)
- Fanfare; fanfare.wiki
- CRTR; crtr.world
- Cinepedia; cinepedia.wiki, en.cinepedia.wiki
- Makers; makers.wiki

Add any culture subdomain that goes live later, which counts as an amendment ($6, and it also renews the term).

### Steps

1. **Decide D1 to D3** below.
2. **Set up the agent mailbox.** Create `copyright@magazedia.com` (suggested), make sure it receives mail, and decide
   who reads it.
   - The repository does not show whether `privacy@…` addresses on the five domains actually deliver. Check them at
     the same time: the privacy page already publishes them.
3. **Get a phone number for the agent.** A VoIP number is fine. It is published, so don't use a personal mobile.
4. **Register.**
   - Create the directory account at [dmca.copyright.gov](https://dmca.copyright.gov/).
   - Enter the service provider, the alternate names above, the agent and the administrative contacts.
   - Pay the fee and save the confirmation, including the designation number on it.
   - Claude must not pay or create the account; the owner does both.
5. **Give the developer the designation details**: the registered agent block, exactly as filed. Phase 1 puts it on
   the site.
6. **Record the registration in PROJECT.md**: the date, the designation number and the expiry date. Put a renewal
   reminder somewhere other than the agent inbox.
7. **Adopt the repeat-infringer policy.** Choose the threshold (D4) before anything is published. The DMCA page and the
   Terms both state it.

---

## Phase 1: quick fixes and the DMCA page

### 1a. Quick fixes (can ship now)

| Item | Interim fix until its phase lands |
| --- | --- |
| **Report article** | Link to `/dmca:` for copyright, and add a plain "Contact us" email link for anything else. No general contact address is configured: only `PrivacyContactEmail` exists, per site. Either use the agent mailbox or add a `ContactEmail` site setting. Hide the item if the DMCA page is not yet live. |
| **Watch article** | Hide the menu item. |
| **Notifications** (account menu) | Keep the inbox link with the Talk notifications release. |
| **Terms of Use** (footer and sitemap) | Leave it until Phase 3, or remove it from the footer and sitemap until then. |

### 1b. `/dmca:` page

- **New files:** `Pages/Dmca.cshtml` and `Dmca.cshtml.cs`. The route already exists.
- **Same pattern as the privacy page:** English on every culture, marked `lang="en" dir="ltr"` with the translated
  "published in English only" note, and the site name from `SiteName`.
- **Config:** add one top-level `CopyrightAgent` section to `appsettings.Production.json`. It is not per site, because
  there is one designation. Fields:
  - `ServiceProviderName`
  - `ServiceProviderAddress`
  - `AgentName`
  - `AgentOrganization` (optional)
  - `AgentAddress`
  - `AgentPhone`
  - `AgentEmail`
  - `DesignationNumber`

  Validate it with options validation. **Render the agent block only when it is configured**, so placeholder details
  are never published. With no agent configured, the page shows the process text only and says no agent is listed.
- **Content** (wording to be supplied or approved by the owner or a lawyer; this plan only lists what it must cover):
  1. **The designated agent**, exactly as registered: name, address, phone, email, and the service provider's name
     and street address.
  2. **How to send a notice**, listing the six elements of § 512(c)(3)(A):
     1. a physical or electronic signature;
     2. identification of the copyrighted work;
     3. identification of the material to remove, with its URLs;
     4. the sender's contact details;
     5. a statement of good-faith belief that the use is not authorised;
     6. a statement that the notice is accurate and, under penalty of perjury, that the sender is authorised to act.
  3. **What happens next:** access is removed or disabled, the uploader is told, and the action is recorded.
  4. **Counter-notices** under § 512(g)(3): the required elements, including consent to federal court jurisdiction,
     and the restore window of 10 to 14 business days unless the claimant reports that they have filed suit.
  5. **The repeat-infringer policy** (D4).
  6. **A warning about misrepresentation** under § 512(f).
  7. **Where other problems go:** anything that is not a copyright claim goes to Report article (Phase 4) or a contact
     email.
- **Also touch:** the Cinepedia footer, if it lacks the link, and the privacy policy. The privacy policy needs a line
  saying that notices, including the sender's name and contact details, may be passed to the person whose material
  was removed.
- **Ship it** once the owner has supplied the registered details from Phase 0.

---

## Phase 2: takedown tooling

The aim is that a valid notice can be acted on in minutes, fully, and undone if a counter-notice succeeds.

### What "take down" must do

For each item named in a notice:

- **File (cover, scan, image):**
  - Move the bytes of **every** `FileRevision` of that file out of `sitefiles/` into a quarantine folder outside the
    served tree, for example `/app/data/takedown-quarantine/{NoticeId}/`. Keep each relative path so the move can be
    reversed.
  - Delete the derived copies (`.w{width}.avif` and the share-image JPEG); they are rebuilt on demand after a restore.
  - Check that `ImageDisplaySizeMiddleware` answers 404, not 500, when the original is gone.
- **Article text** (copied text in an article):
  - Suppress the affected revisions. This needs a new revision state, hidden from everyone except administrators.
  - The suppression must apply wherever revisions are shown: view, history, source, the API, search, the sitemap,
    share previews, the cover grid, the carousel and the home grid.
  - If the current revision is affected, an editor rewrites the article or it is deleted.
- **Download link:** the existing delete on `/Admin/Downloads` already works (it sets `DateDeleted`).
- **Every item:** record who acted, when, and what was moved, in the notice record.

### Data (manual SQL, per [database maintenance](database-maintenance.md))

- **`CopyrightNotices`**, one row per notice:
  - how it arrived and when;
  - the claimant's name, organisation and contact details;
  - the work claimed;
  - whether each statutory element is present;
  - the status: Received, Incomplete, Actioned, Rejected, Counter-noticed, Restored, Closed;
  - the reviewer and notes.
- **`CopyrightNoticeItems`**: the notice, the target (`FileRevision`, `ArticleRevision` or `DownloadUrl`), the action
  taken, the quarantine path, and the person responsible for the material (uploader, author or "Provided by").
- **`CopyrightCounterNotices`**: the notice, when the counter-notice arrived, its details, when it was forwarded, the
  earliest restore date (10 business days later), and when it was restored.
- Each table gets the usual add, precheck and verify scripts, plus `Create.sql` and EF mappings. No startup migrations.

### Screens

- **`/Admin/Copyright`** (Administrator only, under a new `HandleCopyrightNotices` permission):
  - log a notice received by email or post, with a checklist of the six elements;
  - pick the targets by URL;
  - take down, restore, and record a counter-notice;
  - a count on the account menu, as for trusted domains.
- **Telling the uploader:** a private message from a system account (D5). It says what was removed, quotes the
  notice's description of the work, and links to the counter-notice instructions. The app cannot email (see above),
  so replies to claimants go from the agent mailbox by hand.
- **Repeat infringers:** each upheld notice counts against the responsible account. The admin screen shows that
  account's count. Reaching the D4 threshold prompts an administrator to disable the account, using the existing
  disable on `/Admin/Users`.
  - Bot accounts (MaggieTheBot) act for the operator, so strikes against them call for fixing the prompt or
    workflow, not disabling the account.
- **Runbook:** `doc/copyright-takedown-runbook.md`, step by step. It covers:
  - checking a notice is complete;
  - acting within one or two business days;
  - telling the uploader;
  - the counter-notice wait;
  - restoring;
  - recording each case.
- **Optional:** sending notices to the [Lumen database](https://lumendatabase.org/) for transparency. Not required.

### Optional: a web form for notices

A form at `/dmca:notice` that collects the six elements makes complete notices more likely and fills
`CopyrightNotices` directly. Email to the agent must still work, because that is the registered channel. This is
optional, so build it after the admin screen.

---

## Phase 3: `/terms:` page

- **New files:** `Pages/Terms.cshtml` and `Terms.cshtml.cs`. Same English-only pattern and site name as the privacy page.
- **Must cover:**
  - who operates the sites;
  - acceptable use;
  - **the licence contributors grant for what they write and upload** (D6);
  - what the upload page's certifications mean (the copyright-exemption radios on `/wiki:upload`);
  - the copyright policy and the repeat-infringer policy (the same text as the DMCA page);
  - moderation and account termination;
  - disclaimers and governing law;
  - minimum age (the privacy page already says under-13s are not served).
- **The wording is the owner's or a lawyer's.** The developer builds the page around supplied text.

---

## Phase 4: Report article

- **Menu item:** "Report article" opens `/{slug}/report`. The same page serves File articles, so images can be
  reported. Talk posts are out of scope for now.
- **Form:** reasons are a radio group.
  - **Copyright infringement** sends the reader to the DMCA page. A valid copyright notice has statutory elements, so
    it doesn't belong in a general queue.
  - **Personal information or privacy**, **Illegal or harmful content**, **Spam or vandalism**, **Factual error**
    (suggests the talk page or an edit first), and **Other**.
  - A required details box, plus the URL and revision, filled in automatically.
  - Plain POST with antiforgery. Works without JavaScript.
- **Who can report:** signed-in users only by default (D7), rate limited per account. Others get the contact email.
- **Data:** a **`ContentReports`** table, with the add, precheck and verify scripts:
  - site and culture;
  - `CanonicalArticleId` and the revision reported;
  - reason, details and reporter;
  - date and status (Open, Actioned, Dismissed);
  - reviewer, review date and reviewer notes.
- **Queue:**
  - `/Admin/Reports`, under a new `ReviewContentReports` permission granted to Moderator (a role that exists but holds
    no permissions yet) and Administrator;
  - a pending count on the account menu;
  - actions: open the article, edit, delete (for those allowed), dismiss, mark actioned.
- **Tell the reporter** the outcome by private message (optional).
- **Strings** through `L[...]`, then `python scripts/localization.py check`. The Arabic and Japanese drafts need native
  review, like the rest.

---

## Phase 5: Watch article, watchlist and notifications

### Data

**`ArticleWatches`**:

- `UserId`, `SiteId`, `Culture`, `CanonicalArticleId`, `DateCreated`, `DateLastSeen`;
- unique on user and article;
- keyed by canonical id, not slug, so renames keep the watch.

There are no per-edit notification rows. Alerts are computed when read, by finding revisions on watched articles,
written by other people since `DateLastSeen`.

### Behaviour

- **Menu item:** "Watch article" / "Stop watching" toggles in place, using the bookmark pattern:
  - Datastar with the form's antiforgery token;
  - `aria-pressed` for state;
  - no automatic retry;
  - without JavaScript, a plain POST and redirect.
  - Anonymous readers get a sign-in link.
- **Watchlist:** `/@user/watchlist` replaces the "Coming soon" profile tab. It lists watched articles with their latest
  change, marks those changed since last seen, and has "Mark all seen" and "Stop watching" actions. Owner only.
- **Notifications:** integrate grouped changes into the [existing Talk inbox](notifications-plan.md#3-add-watching-without-flooding-the-inbox) at `/@user/notifications`.
  - Merge eligible watchlist changes and direct activity before paging, newest first.
  - It replaces the owner-only "Watchlist alerts" card on the profile.
  - Count each changed watch once in the existing avatar indicator. Measure signed-in header cost.
- **Bot filter:** a "Hide bot edits" filter (Bot role), because MaggieTheBot makes most edits.
- **Auto-watch** (D8): watch pages you create.
- **Email digests:** out of scope, because there is no mail sender. Adding one needs a package or provider (approval
  needed); list it as a later option.

---

## Decisions for the owner

Each has a default that is safe and reversible. Work proceeds on the default unless you say otherwise.

| # | Decision | Default | Needed before |
| --- | --- | --- | --- |
| D1 | **Whose legal name and street address go on the designation and the DMCA page.** Choices: you as an individual (your home address becomes public), an existing company, a new LLC with a business address, or a personal-safety waiver for a P.O. box. | None: this is a legal and privacy choice only you can make. Registration waits for it. | Phase 0 |
| D2 | **Agent identity.** A role ("Copyright Agent") at a P.O. box or virtual mailbox, or a paid third-party takedown service. | A role, a P.O. box, and `copyright@magazedia.com`. | Phase 0 |
| D3 | **Do the five sites belong to one legal entity?** | Yes: one designation, every site listed as an alternate name. | Phase 0 |
| D4 | **Repeat-infringer threshold.** | Disable after 3 upheld notices in 12 months, at an administrator's discretion. | Phase 1 (published on the DMCA page) |
| D5 | **Who sends takedown messages on the site.** | A dedicated system account named for the role (for example "Copyright Agent"), not a personal account. | Phase 2 |
| D6 | **Licence contributors grant for text and uploads.** Choices: an open licence such as CC BY-SA 4.0 (permanent once content is published under it), or a narrower licence to the operator only. | Hold the Terms page until decided; a lawyer should advise. | Phase 3 |
| D7 | **Who can report.** | Signed-in users only, rate limited; anonymous readers get the contact email. | Phase 4 |
| D8 | **Auto-watch.** | Watch pages you create; don't auto-watch pages you edit. | Phase 5 |

### Open questions for a lawyer (not settled by this plan)

- **The download review queue.** Does the queue, as it works now, stay within what Mavrix allows? It screens for
  malware, whether the file matches the submission and the claimed exemption, and it credits the member. How should
  reviewers treat a complete issue submitted under the fair-use exemption? And does pre-screening count as the "right
  and ability to control" in § 512(c)(1)(B)? Mavrix, p. 26, cites prescreening as an example of the "something more"
  that test needs.
- **Covers** (lower priority, by the owner's call). Cover images posted by MaggieTheBot rest on fair use, not the safe
  harbor. Is that fair use still clear when the full-size scan is publicly served, as well as the size shown in the
  article?
- **EU Digital Services Act** ([Regulation 2022/2065](https://eur-lex.europa.eu/eli/reg/2022/2065/oj)). Hosting
  services are expected to provide a notice-and-action mechanism (Art. 16) and statements of reasons (Art. 17).
  Providers outside the EU that offer services in the EU are expected to appoint a legal representative there
  (Art. 13).
  - Whether, and how far, this applies to these sites depends on EU audience and targeting, and on the small-business
    exclusions (Art. 19).
  - This plan's sources on this were secondary, so check the text itself.
  - Art. 16 expects anyone to be able to send a notice. It asks for an explanation, the exact URL, the sender's name
    and email, and a good-faith statement. The Phase 4 form has the first three. If the DSA applies, it would need a
    good-faith checkbox and anonymous reporting (revisiting D7).
- **UK Online Safety Act 2023.** User-to-user services with links to the UK must carry out an illegal-content risk
  assessment and keep records ([Ofcom guidance](https://www.ofcom.org.uk/online-safety/illegal-and-harmful-content/codes-of-practice)).
  Reporting and complaints duties may apply too. Whether the sites have "links to the UK", and what a small,
  low-risk wiki must do, are open.
- **Japan.** With `ja.magazedia.com` live, check whether Japan's information distribution platform law adds anything
  for a site of this size.

## Verification approach

Each phase gets the usual release record in `doc/release-*.md`. Before any release that changes the schema, apply the
scripts to a development copy, then production (with approval).

- **Pages:** check in Chromium with JavaScript on and off, signed in and anonymous, on an English and an Arabic host
  (right to left).
- **Takedown:**
  - upload a file on development, take it down, and check that its `/sitefiles` original, its AVIF copies, its share
    image and every older revision return 404;
  - restore it and check that they come back;
  - check that history, source, search and the API show nothing of a suppressed revision.
- **Report and watch:** submit, review and dismiss a report; watch an article, edit it as another user, check the
  notifications page, then mark it seen.
- **Strings:** `python scripts/localization.py check`.
- **Tests:** end-to-end browser checks as above. Under the standing instructions, no new unit or integration tests
  are written unless asked for.
