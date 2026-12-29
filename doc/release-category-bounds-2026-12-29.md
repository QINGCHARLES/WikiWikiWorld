# Category pagination and canonical URLs

Production started `b64d1aad88150227a37deb18af4056c5843fe374` at 05:24:22 UTC on 29 December 2026. No schema change was required.

The renderer exposes the largest page count from the member lists it already populated, defaulting to one for a category without a list. This includes SkipLinked exclusions. Requests beyond the last page of a current category redirect there with HTTP 302. A growing list can make a previously out-of-range URL valid. Explicit page one of a written category still redirects permanently to the unnumbered path. Historical views remain separate.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Registry digest |
| --- | --- | --- |
| Category bounds | `release-20261229T051927Z-b64d1aad8815` and `latest` | `sha256:786de3a72810d25fc3208db38676dc0b31223b5242a1f759e7079d7e809073ad` |
| Previous production | `rollback-before-release-20261229T051927Z-b64d1aad8815` on the host and GHCR | `sha256:91387188a09cb16913b14a94c831b2c8c8785a4c1731bd24da6132df002bec8b` |

## Verification

- Before the change, all 53 categories in the English section sitemap served a request for page 1,000,000 with HTTP 200 and an out-of-range canonical. The member lists displayed the final page instead.
- SQLite regression checks failed for an empty category and an unpaginated category before the change. The growing-list test then adds 101 members, checks a real page two and verifies the temporary redirect to it. All 39 focused checks passed.
- Rebased onto the live search title change ed8ca49. The clean Release build had zero warnings or errors and all 715 tests passed. The deployed digest, revision and UID 1654 matched. Zero restarts and no failure, critical or unhandled exception matches in startup logs.
- Rechecked all 53 first and last pages including 37 multi-page categories. Every out-of-range request redirected directly to the expected last URL. The set of valid final URLs was unchanged. Computing pages six and one million both redirected to page five.
- Checked 42 public cases, including the search title, automatic categories, maintenance lists, filter combinations, file articles, historical revisions, Talk, a deleted record and the contributor profile. Apart from the intentional redirect, all 34 other baseline cases retained their status, canonical, robots and link metadata. The language homepages were checked. No translated article pair was available.
- During the host build, profile and home requests timed out under high memory pressure. They recovered after compilation before switching images. The first connection during startup was refused. Retries returned 200 on English and Japanese Magazedia, the language selector and English Cinepedia. The anonymous downloads API returned 401. Check host load and available memory before future builds.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T051927Z-b64d1aad8815'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:91387188a09cb16913b14a94c831b2c8c8785a4c1731bd24da6132df002bec8b'
```
