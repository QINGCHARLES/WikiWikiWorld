# NitroFlare quirks

What we have learned about NitroFlare while uploading, renaming and deleting issue downloads. Everything here was observed on our own account (December 2026); NitroFlare publishes no documentation for the member ajax calls, so re-test before relying on any of it after a long gap. The workflow itself (squish, upload, record, box) is in `downloads-admin.md` and the upload-and-record memory notes.

## Upload

- `GET https://nitroflare.com/plugins/fileupload/getServer` returns a server URL that includes a port (for example `https://s95.nitroflare.com:8443/index.php`). Post to exactly that URL.
- Post with curl: `-F "user=<hashfile" -F "files=@\"path\";type=application/pdf"`. The account hash lives in `.local/tokens/nitroflare-user-hash.txt` and is passed from the file, never on a command line.
- Connections to the chosen server sometimes fail (`curl: (7)`). Retrying with a fresh `getServer` works; make the uploader resumable (record each finished file) and never run two copies of it at once, or every file is uploaded twice.
- **A filename that starts with a non-ASCII word loses that word.** `Плејбој Македонија [x].pdf` is stored as `Македонија [x].pdf`, `פלייבוי ישראל …` as `ישראל …`, and `Плејбој.pdf` as `pdf`. The upload response and the link it returns still show the full name, so the problem is invisible until you read the stored name back. A leading space keeps the whole name (`filename=" Плејбој …"`); NitroFlare trims it, and the link text then carries a stray leading `_`, which we strip from the record. A leading underscore also works but stays in the name; a zero-width space, LRM or BOM does not help. Names that start in ASCII (`Marie Claire … №`) are stored whole.
- Always read the stored name back with `getFileInfo` before updating a record.
- **Retrying a failed row.** `scripts/issue_download_pipeline.py` keeps each row's progress in `state.json` and skips the upload once a row has its `Url`, so a retry never uploads twice. Never delete a row to retry it: that throws the `Url` away and the next run uploads the file again. Before each upload the script marks the row `Uploading`; if a connection drops after NitroFlare stored the file but before its reply arrived, the row has that mark and no `Url`, and the next run holds it (`held: upload outcome unknown`) instead of uploading again. Look the file up in the NitroFlare listing: if it is there, put its `Url` in the row; if not, set `Uploading` to false. Then rerun.

## Reading file information

- `GET https://nitroflare.com/api/v2/getFileInfo?files=ID1,ID2,…` is public (no account), at most 100 ids per call. It answers curl but returned 403 to Python's urllib. It occasionally leaves an id out of a large answer: retry until every id is present before treating one as missing.
- Reading the whole file list: from the logged-in tab, `POST ajax/member.php` with `method=fetch&perPage=1000&page=N`. Paging quickly trips Cloudflare error 1015 (rate limit) after a few pages; leave 4 to 8 seconds between pages.

## Rename (member ajax, from the logged-in tab)

- `POST ajax/member.php`, form-urlencoded, with `method=rename&fileId=<id>&newName=<name>`; an empty reply means success. Send it with `fetch` from the `member?s=files` tab (`credentials: 'same-origin'`, header `X-Requested-With: XMLHttpRequest`). The session cookie is never extracted or copied out of the browser.
- Rename strips every non-ASCII character and `+ ! ' & #`. Letters, digits, space and `_ , ; . ( ) [ ] -` survive. An ASCII-only name can be renamed in place; anything with `№`, accents or a non-Latin script must be re-uploaded under the right name, the record updated, and the old file deleted.
- Pace calls about 3 seconds apart; roughly 19 quick calls hit Cloudflare 1015.
- The file id and hash do not change on rename, so the download record's hash and the article boxes stay valid; update the record's `Filename`, `OriginalFilename` and `DownloadUrl`.

## Delete (member ajax)

- The delete call returns an empty reply, which looks like success, but silently does nothing when the page's `#token` is stale. What works: reload `member?s=files`, type the start of the file name into `#search` (it matches the start of the name only, so old and new names need separate searches), wait about 4 seconds, tick only the target `input.file` rows (the value is the file id), then send the page's own `$.ajax({url:'ajax/member.php', type:'post', data:{method:'delete', files:$('.file:checked').serialize(), folders:$('.folder:checked').serialize(), token:$('#token').val()}})`.
- Check afterwards with `getFileInfo`; the files show as offline after about 30 seconds.
- **Files older than 7 days cannot be deleted.** The reply is `0 You can't delete files older than 7 days.` Delete a superseded copy within a week of replacing it; older ones can only expire on their own.

## Expiry

- Files that are not downloaded for 90 days are deleted by NitroFlare. A check-and-reupload job is due before about 2027-03-06 (see the `nitroflare-inactivity-expiry` memory note).

## Links

- The file id is what matters in a `view` link; the name part of the link is cosmetic. Our records store it with underscores for spaces and `%28 %29` for parentheses, for example `…/view/5D0655F610AADD1/Playboy_%28South_Africa%29_-_April_2012.pdf`.
