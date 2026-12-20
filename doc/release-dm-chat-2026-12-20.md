# Private messages in Chat

Production started `152c502a5cf8ca337db688bb018599e78541f7ed` at 22:55:39 UTC on December 20, 2026. The local branch `codex/dm-chat-release` adds the DM changes to `b8585c1`, the documentation follow-up to the running central login release `066dfd1`. No database or settings changes were required. VIP Talk work is excluded.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Chat | `release-20261220T225016Z-152c502a5cf8` and `latest` | `sha256:551f79440206f1a6da1ad5001a68eff36f8da0e98407513dc3b4f417ca8d42bc` |
| Previous central login image | `rollback-before-release-20261220T225016Z-152c502a5cf8` on the host and GHCR | `sha256:f479739cca9acde056290d76e7f38880f8704a8850b0cb053bfd93aa298acf1c` |

## Verification

- The isolated Release solution build completed with zero warnings and errors. All 692 tests passed.
- Local browser checks covered narrow and wide Chat layouts, right-to-left alignment, long messages, anchors and Markdown controls. Repeated form submissions on a disposable database created one conversation and one reply.
- The previous container experienced homepage timeouts during the host build. CPU use remained high after replacement. At 22:56 UTC the host HTTPS checks returned 200 for the English homepage in 0.52 seconds, 302 for the new-message route in 0.11 seconds and 200 for the message stylesheet in 0.17 seconds.
- The deployed digest and revision matched, with UID 1654, zero restarts and no failure, critical or unhandled exception log matches.
- Public HTTPS returned 200 for English and Japanese Magazedia, the culture selector, English Cinepedia, central login discovery and the New Yorker Talk page. Downloads returned 401 and the prototype returned 404. The message and composer CSS and Talk JavaScript served the new rules and submit guard.
- Signed-out requests for a conversation and the new-message form reached the central login form. No authenticated production message was read or sent.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261220T225016Z-152c502a5cf8'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:f479739cca9acde056290d76e7f38880f8704a8850b0cb053bfd93aa298acf1c'
```
