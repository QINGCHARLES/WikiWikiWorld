# Production release · 29 November 2026

Production runs commit `51c03ea` as `release-20261129T212528Z-51c03ea`. The release adds embedded citation metadata alongside the two RIS downloads and scopes new GOV.UK portal approvals to `www.gov.uk`. The release and GHCR `latest` digest is `sha256:bd264afd5653d6edd626ebdbcbec68f0aaee931c81d96d235a01edbbe768ac70`.

All 496 Release tests passed before deployment, including SQLite tests for GOV.UK proposal and approval handling. Production checks used read-only requests. The GQ Style Fall 2016 issue supplied its canonical URL and COinS record. The Fast Company entry supplied a working revision permalink. The issue and wiki-page RIS downloads returned their expected media type and record types. All four site homepages returned HTTP 200 and all 22 wiki help pages were current. The container ran as UID 1654 with zero restarts and no startup errors observed.

The previous image is pinned locally on the host and in GHCR. To roll back the running container:

```sh
ssh magazedia '/home/deploy/update.sh ghcr.io/qingcharles/wikiwikiworld:rollback-before-release-20261129T212528Z-51c03ea'
```
