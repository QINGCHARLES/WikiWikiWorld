# Downloads admin

Administrators manage the files that `{{DownloadsBox <hash>}}` offers in articles, and review the files members offer
at `/wiki:upload`. Both pages need the `ManageDownloads` permission, which only the Administrator role holds
(`AppRoles.Grants`); anyone else gets the not-found page, as with the other admin tools.

## `/Admin/Downloads`

- Lists the site's download records (`DownloadUrls`), newest first, 50 per page, with search by filename or the start
  of a hash, a status filter, and a switch to deleted records. Each row shows the articles that cite the hash, in every
  language of the site, linked on that language's host.
- **Hashes with no download** (first page of the unfiltered list): hashes that current articles cite but no active record
  has, so those boxes say "Download file not available." It also catches malformed boxes such as the old
  `{{DownloadsBox Hash=…|Description=…}}` form.
- `/Admin/Downloads/Edit` creates a record; `?id=` edits one. The hash is entered once (64 hexadecimal digits, stored
  lowercase) and is read-only afterwards, because articles cite it: a different file is a new record. The address must
  be an absolute http or https URL. Quality is 1 to 5; "Complete issue" and "Needs OCR" can be left unknown.
  `FilenameChanged` and `NeedsRedeployment` are never changed here.
- "Provided by" in the public box is the record's uploader: the administrator who added it, or the member when it was
  made from a submission.
- Notes: administrators can add notes to a record (`DownloadUrlNotes`); they are never shown publicly.
- Delete sets `DateDeleted`, so the box says the file is not available from the next page rendered. Restore undoes it,
  unless another active record has taken the hash meanwhile; that is refused with a message.

## `/Admin/UploadQueue`

- Shows `PublicationUploadQueue` one status at a time (Submitted, Downloaded, Being checked, Rejected, Accepted,
  Posted), oldest first, for every language of the site, with a count on each status.
- Each submission shows the address, the article it was sent from, the copyright exemption the member chose, their
  notes, and any transfer or archive passwords behind "Show passwords". Passwords never go into a URL or message.
- **Review** sets the status, reviewer notes (not shown to the member) and, for Rejected, a required reason for the
  member. `DateStatusChanged` moves only when the status does; `LastUpdatedByUserId` records the reviewer.
- **Add as download** opens the download form prefilled from the submission (`?fromqueue=`, its id only): address,
  member's notes as the description, status Received. The member becomes "Provided by". The submission's own status is
  not changed automatically; set it to Posted once the article cites the new download.

## Public box behaviour

`DownloadsBoxExtension.EnrichAsync` matches the hash in lowercase and treats a record as unavailable when it is deleted,
its status is REJECTED, or its address is not an absolute http(s) URL. If a site still had two active records for a hash,
the newest is shown instead of failing the page. The link is HTML-encoded. See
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

The model also maps `CopyrightStatus` and `DownloadUrlStatus` to their singular table names. Before this release EF
would have queried `CopyrightStatuses` and `DownloadUrlStatuses`, which do not exist; nothing read them until now.

## Verification

Development, 2026-12-01, signed in as DevvyTheBot (Administrator) and with that role briefly removed:

- Anonymous requests to all three pages redirect to sign-in; a signed-in account without the role gets 404, like
  `/Admin/Users`.
- Create refuses an existing hash (entered in uppercase), a `javascript:` address and missing fields, keeping what was
  typed; a valid record saves and the hash becomes read-only. Edit, note (with line breaks), delete and restore work;
  restoring after another record took the hash is refused.
- An article citing the hash in uppercase shows the box; an address with `&` and quotes is encoded; a REJECTED record
  shows "not available".
- The queue lists submissions in every language with counts; rejecting without a reason is refused; with one, the
  reason and reviewer show. "Add as download" prefills and credits the submitter.
- English and Arabic (right-to-left, phone width) render; `scripts/localization.py check` reports nothing missing; all
  tests pass.
