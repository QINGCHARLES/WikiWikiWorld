# Downloads admin

Administrators manage the files that `{{DownloadsBox <hash>}}` offers in articles, and review the files members offer
at `/wiki:upload`. Both pages need the `ManageDownloads` permission, which only the Administrator role holds
(`AppRoles.Grants`); anyone else gets the not-found page, as with the other admin tools.

NitroFlare's upload, rename and delete behaviour has several traps (dropped leading words, a 7-day delete limit,
silent no-op deletes); they are written up in `nitroflare-quirks.md`.

## `/wiki:admin/downloads`

- Lists the site's download records (`DownloadUrls`), newest first, 50 per page, with search by filename or the start
  of a hash, a status filter, and a switch to deleted records. Each row shows the articles that cite the hash, in every
  language of the site, linked on that language's host.
- **Hashes with no download** (first page of the unfiltered list): hashes that current articles cite but no active record
  has, so those boxes say "Download file not available." It also catches malformed boxes such as the old
  `{{DownloadsBox Hash=…|Description=…}}` form.
- `/wiki:admin/downloads/Edit` creates a record; `?id=` edits one. The hash is entered once (64 hexadecimal digits, stored
  lowercase) and is read-only afterwards, because articles cite it: a different file is a new record. The address must
  be an absolute http or https URL. Quality is 1 to 5; "Complete issue" and "Needs OCR" can be left unknown.
  `FilenameChanged` and `NeedsRedeployment` are never changed here.
- "Provided by" in the public box is the record's uploader: the administrator who added it, or the member when it was
  made from a submission.
- Notes: administrators can add notes to a record (`DownloadUrlNotes`); they are never shown publicly.
- Delete sets `DateDeleted`, so the box says the file is not available from the next page rendered. Restore undoes it,
  unless another active record has taken the hash meanwhile; that is refused with a message.

## `/wiki:admin/upload-queue`

- Shows `PublicationUploadQueue` one status at a time (Submitted, Downloaded, Being checked, Rejected, Accepted,
  Posted), oldest first, for every language of the site, with a count on each status.
- Each submission shows the address, the article it was sent from, the copyright exemption the member chose, their
  notes, and any transfer or archive passwords behind "Show passwords". Passwords never go into a URL or message.
- **Review** sets the status, reviewer notes (not shown to the member) and, for Rejected, a required reason for the
  member. `DateStatusChanged` moves only when the status does; `LastUpdatedByUserId` records the reviewer.
- **Add as download** opens the download form prefilled from the submission (`?fromqueue=`, its id only): address,
  member's notes as the description, status Received. The member becomes "Provided by". The submission's own status is
  not changed automatically; set it to Posted once the article cites the new download.

## `api/downloads`

The same records through the API, for scripts. Every call needs a bearer token (`POST /api/auth/token`) for an account
holding `ManageDownloads`, which means the Administrator role. Without a token the answer is 401, and with a token for
another account it is 403. The rules are those of the admin pages (`DownloadAdminService`). Refusals are 400 with an
English message, and an unknown id is 404. JSON property names are PascalCase.

| Call | Does |
| --- | --- |
| `GET api/downloads?Search=&Deleted=&Page=` | Lists one page of 50 records, newest first. `Search` matches the filename or the start of a hash. |
| `GET api/downloads/{id}` | Gets one record, deleted or not, with `UsedBy`: the current articles whose boxes cite its hash. |
| `POST api/downloads` | Creates a record (201). The body has `HashSha256`, `Filename`, `MimeType`, `FileSizeBytes` and `DownloadUrl`, plus optional `OriginalFilename`, `Quality`, `NeedsOcr`, `IsComplete`, `Description`, `CopyrightStatusId`, `DownloadUrlStatusId` and `UploadedByUserName`. The named account becomes "Provided by"; without one, the caller does. |
| `PUT api/downloads/{id}` | Replaces the record's details with the body, and fields left out are cleared, except `UploadedByUserName`: send it to change "Provided by", or leave it out to keep the uploader. A different `HashSha256` is refused. |
| `DELETE api/downloads/{id}` | Deletes the record, as the admin page does. |
| `POST api/downloads/{id}/restore` | Restores a deleted record. |
| `POST api/downloads/{id}/link-check` | Records a link check, with the body `{"Online": true}` or `{"Online": false}`. The server stamps the time. |

**Link checks.** Each record has two dates, both returned by the calls above. Neither is ever sent in a create or
update body.

| `DateLinkChecked` | `DateLinkOnline` | Meaning |
| --- | --- | --- |
| null | null | Never checked. |
| set | null | Checked, but never found online. |
| set | same as checked | Online at the last check. |
| set | earlier than checked | Offline now; last seen online at `DateLinkOnline`. |

A check moves `DateLinkChecked` every time and `DateLinkOnline` only when the file is online, and leaves `DateModified`
alone. A `PUT` that changes the address clears both, since they described the old address. `CK_DownloadUrls_LinkCheck`
keeps `DateLinkOnline` from being set without `DateLinkChecked` or later than it. NitroFlare's public `getFileInfo`
(file IDs only, at most 100 per call) reports whether a file is online; it removes files with no views or downloads for
90 days.

**A file whose hash changed** (a different copy of the issue) is a new record:

1. Create a record with the new hash and size. Copy the old record's `UploadedByUserName` (Magzilla for the site's own
   uploads), or the caller becomes "Provided by".
2. Change each article in the old record's `UsedBy` to the new hash with `PUT api/article/{slug}`.
3. Delete the old record.

Each step is a separate call, so a failure partway leaves the old box working: either the article still cites the old
record, or it already cites the new one.

## Public box behaviour

`DownloadsBoxExtension.EnrichAsync` matches the hash in lowercase and treats a record as unavailable when it is deleted,
its status is REJECTED, or its address is not an absolute http(s) URL. If a site still had two active records for a hash,
the newest is shown instead of failing the page. The link is HTML-encoded, and it is `nofollow` unless its host is a
trusted link domain. Clicks on the button are recorded in Umami as the `Download` event, with the file's hash and
filename (English Magazedia only, where the tracker loads). See
[MARKDIG_EXTENSIONS.md](../MARKDIG_EXTENSIONS.md#downloadsbox).

## Schema

`UX_DownloadUrls_SiteId_HashSha256_Active` makes a hash unique among a site's active records (deleted records may repeat
it). The code enforces the same rule, so the application runs correctly before or after the index exists; the index is
the backstop for concurrent saves. Apply with the [maintenance runner](database-maintenance.md):

```bash
/home/deploy/db-maintenance/db-update.sh production /opt/wiki/data/app.db \
  /home/deploy/db-maintenance/<folder>/AddDownloadUrlsUniqueActiveHash.sql \
  /home/deploy/db-maintenance/<folder>/VerifyDownloadUrlsUniqueActiveHash.sql \
  /home/deploy/db-maintenance/<folder>/CheckDownloadUrlsUniqueActiveHashBefore.sql
```

The precheck refuses when the index already exists or two active records share a site and hash; investigate duplicates
rather than bypassing it. The change is additive: older builds are unaffected, and rollback needs no schema change.
`Create.sql` and the EF model include the index.

### Link-check dates

`DateLinkChecked` and `DateLinkOnline` are nullable UTC text columns, with `CK_DownloadUrls_LinkCheck` on the second.
Apply the change with the [maintenance runner](database-maintenance.md) **before** deploying a build that reads them,
because that build selects both columns:

```bash
/home/deploy/db-maintenance/db-update.sh production /opt/wiki/data/app.db \
  /home/deploy/db-maintenance/<folder>/AddDownloadUrlsLinkCheck.sql \
  /home/deploy/db-maintenance/<folder>/VerifyDownloadUrlsLinkCheck.sql \
  /home/deploy/db-maintenance/<folder>/CheckDownloadUrlsLinkCheckBefore.sql
```

The precheck refuses when either column already exists. The change is additive, so the running build and a rollback
are unaffected; `Create.sql` and the EF model include both columns and the constraint.

The model also maps `CopyrightStatus` and `DownloadUrlStatus` to their singular table names. Before this release EF
would have queried `CopyrightStatuses` and `DownloadUrlStatuses`, which do not exist; nothing read them until now.

## Verification

Development, 2026-12-01, signed in as DevvyTheBot (Administrator) and with that role briefly removed:

- Anonymous requests to all three pages redirect to sign-in; a signed-in account without the role gets 404, like
  `/wiki:admin/users`.
- Create refuses an existing hash (entered in uppercase), a `javascript:` address and missing fields, keeping what was
  typed; a valid record saves and the hash becomes read-only. Edit, note (with line breaks), delete and restore work;
  restoring after another record took the hash is refused.
- An article citing the hash in uppercase shows the box; an address with `&` and quotes is encoded; a REJECTED record
  shows "not available".
- The queue lists submissions in every language with counts; rejecting without a reason is refused; with one, the
  reason and reviewer show. "Add as download" prefills and credits the submitter.
- English and Arabic (right-to-left, phone width) render; `scripts/localization.py check` reports nothing missing; all
  tests pass.
