# Magazine names in issue subject searches

Production started `4517616d58727ad304749771f004ed48f262047c` at 05:54:50 UTC on 29 December 2026. No schema change was required.

Readers can leave off a leading “The” and omit double quotes in a publication name when searching for an issue by subject. SQLite restricts candidate titles, then the visible prose check uses the original subject text. Numeric issue rules still apply. The download list uses the same subject extraction.

| Image | Tag in `ghcr.io/qingcharles/wikiwikiworld` | Digest |
| --- | --- | --- |
| Release | `release-20261229T055030Z-4517616d5872` and `latest` | `sha256:6c5696d62e92d04ee50743a1121053e182334a0890bd4e17f02842d9706f924e` |
| Previous | `rollback-before-release-20261229T055030Z-4517616d5872` | `sha256:786de3a72810d25fc3208db38676dc0b31223b5242a1f759e7079d7e809073ad` |

## Verification

- Four of five new cases failed before the change. The clean Release build had zero warnings and errors. All 720 tests passed, including SQLite count, full results, suggestions and in-memory downloads. Download search was tested locally.
- The host build used `--resource memory=1600m --resource cpu-quota=130000`. The publish step took 176 seconds. The release and latest digests agreed before the swap. The running image matched, UID 1654 with zero restarts. English and Japanese Magazedia, the bare domain and English Cinepedia returned 200. Unauthenticated downloads API returned 401.
- On both public surfaces, “E Ticket” and “The E Ticket” followed by Harriet Burns, Alice Davis or Tony Baxter missed before deployment. Afterward the three target issues (44–46) appeared at positions one, two and three respectively for each spelling, just as with the quoted magazine title. All three numeric queries retained first place.
- All 14 targets across the 11 baseline queries stayed in the first three on both surfaces. The 20 additional Cinefex film and headline searches ranked first on both. The negative control returned nothing. “Face Daft Punk” found The Face number 49 from February 2001 at rank one on both surfaces.
- Cold first results request (“The E Ticket 44”) took 22,484 ms after the swap, then 2,296 ms warm. Across 15 paired queries the observed median rose from 2,000 to 2,203 ms for results and 1,078 to 1,141 ms for suggestions. These single passes include the network and six previously empty queries now returning matches. Monitor latency separately before expanding normalization. No failure, critical or unhandled exception entries were found in the post-swap log check.

## Rollback

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261229T055030Z-4517616d5872'
ssh magazedia 'docker buildx imagetools create --prefer-index=false --tag ghcr.io/qingcharles/wikiwikiworld:latest ghcr.io/qingcharles/wikiwikiworld@sha256:786de3a72810d25fc3208db38676dc0b31223b5242a1f759e7079d7e809073ad'
```
