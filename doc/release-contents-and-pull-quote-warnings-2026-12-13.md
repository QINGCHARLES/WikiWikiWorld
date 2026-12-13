# Contents box and pull quote save warnings, December 13, 2026

Production started commit `c22e62002367190918b328819bde433fc2723f1d` at 19:07:08 UTC (1:07:08 p.m. CST). The release applies two commits from main (`adc0e7e`, `1f4ca12`) to the previous production release, the Magazedia favicon. Development prototypes stayed out of the image. The database schema and host configuration are unchanged.

Saves now warn about two things:

- An `{{IssueContents}}` or `{{IssueCredits}}` box that cannot be read and so shows its raw source instead of the listing. A batch writer published *The Lion King: A Nature Fun and Learn Series* № 1 at 18:32 UTC with a `|~|` before the first entry. The save returned no warnings, and the page showed the raw box until the writer fixed it 56 seconds later. Each renderer now exposes the check it renders with, and the warning uses the same check.
- A `{{PullQuote}}` with nothing in bold. Common prompt 33 asks writers to bold the phrase that carries the point, or leave the quote unbolded only when no phrase stands out and say so in the Notes for the editor. It is a warning, never a refusal.

## Verification

- The clean Release build had zero warnings and errors. All 630 application tests and 14 deployment tests passed.
- On development, saves as DevvyTheBot returned the new warnings:
  - The Lion King № 1 text with a leading `|~|` got the IssueContents warning.
  - A broken IssueCredits box got the IssueCredits warning.
  - A copy with one pull quote's bold removed got the pull quote warning.
  - The corrected text got none of them.
  - All test articles were deleted.
- No production save was made to exercise the warnings. The deployed image carries the tested revision.
- The four home pages and The Lion King № 1 returned 200. Anonymous access to the downloads API returned 401. The expected revision and image ran as UID 1654 with zero restarts and no failure, critical or unhandled exception lines in the startup logs.

| Image | GHCR tag | Registry digest |
| --- | --- | --- |
| Release | `release-20261213T190219Z-c22e62002367` and `latest` | `sha256:01e45527390fd131a6f230c9ea5f921debd503c829624b88eff8bce8f67619d4` |
| Previous release | `rollback-before-release-20261213T190219Z-c22e62002367` | `sha256:123bf74f628b0a3270671cfe11e2ec357a6ef25a07f935ea7ee3d15bc681c382` |

Rolling back only removes the warnings. Common prompt 33 still describes the pull quote warning, which would then not appear.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261213T190219Z-c22e62002367'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:123bf74f628b0a3270671cfe11e2ec357a6ef25a07f935ea7ee3d15bc681c382'
```
