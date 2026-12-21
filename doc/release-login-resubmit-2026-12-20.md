# Repeated login submit

Production started `45260ffffee9858a1ee56dd31b8f59ac07b322bd` at about 04:14 UTC on December 21, 2026 (December 20 CST). It is one commit on top of `784fe2a`, the VIP Talk record, and the code it replaced was `f249037`. The later local commit `1c452c0` (unread conversations in the account menu) is not part of it: it needs `AddPrivateMessageReads.sql` on production first. No schema change.

A login form sent twice, or sent again after Back, used to answer an empty 400 once the first submit had signed the browser in, because its antiforgery token belonged to the signed-out visitor. The login page now checks the token itself: signed in, it goes on to the return address; signed out, it shows the form again with "The login form had expired. Please enter your password again." A small script sends the form once per page view. A bad or missing token still signs no one in.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Login resubmit | `release-20261221T040902Z-45260ffffee9` and `latest` | `sha256:2c4aeba69fc53ed4a6dec1260552879d44873c1f170b1179ba07094eaebebff0` |
| Previous VIP Talk image | `rollback-before-release-20261221T040902Z-45260ffffee9` on the host and GHCR | `sha256:4e65f524c88ee6be0dd05a0ad08259abe8c23bb31bcaab8bbf88517084b001f1` |

## Verification

- The clean-worktree Release solution build at `45260ff` completed with zero warnings and errors. All 692 tests passed.
- Before the release, on a local server: the same form sent twice redirected both times (the old build gave 400 on the second); a wrong password still showed the error; a stale token while signed out showed the expired message and a fresh form that then signed in; three quick clicks sent the form once, and `pageshow` re-enabled it.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector, English Cinepedia, central login discovery and `wiki:finding-magazines`. Downloads returned 401.
- `https://wikiwikiworld.org/Account/Login` serves the send-once script, and a POST there without a token returns 200 with the expired message instead of an empty 400.
- A real double submit through the full central sign-in redirect chain was not tried on production, since it needs a password.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261221T040902Z-45260ffffee9'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:4e65f524c88ee6be0dd05a0ad08259abe8c23bb31bcaab8bbf88517084b001f1'
```
