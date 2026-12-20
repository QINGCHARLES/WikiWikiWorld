# Magazedia registration verification, December 20, 2026

Production promoted the preview image for revision `ad38f01ec2ab2b9fd8d5c26638c8d45451de6c7e`. GHCR reported digest `sha256:14b98169ae2269ca8282facff7fe3d8028e3e4d4c9ce9805cedc8080e68724eb` for `ghcr.io/qingcharles/wikiwikiworld:latest` at release.

The server log at `/home/deploy/registration-5fa9c44035634521b6edfa1a65cc4b95/release.log` holds the timestamped Release and Rollback tags, backup details and UTC writer stop and startup times. The supplied excerpt only covers the final checks.

## Database

The release applied AddEmailVerifications.sql and stopped the old writer before running MarkExistingAccountsVerified.sql. All 148 existing accounts were grandfathered without changing disabled or deleted flags. The initial DateHumanChecked value on those rows records the UTC backfill time. Never repeat the backfill because that would confirm new pending accounts.

## Verification

Preview registration delivered a real Zoho email. Production checks verified the tested image running as UID 1654 with zero restarts and the signup widget on the confirmation page. Origin HTTPS checks returned 200 for en.magazedia.com, ja.magazedia.com, ar.magazedia.com, magazedia.com and en.cinepedia.wiki. Anonymous downloads returned 401. The log reported zero failures, 4.7 GB available and `RESULT=0 phase=verified`. These checks did not send production email.

## Application rollback

With production approval, retrieve the pinned rollback image from the release log and pass it to the existing updater. The previous application lacks the new verification gate. Restrict registration during recovery and review pending accounts before restoring traffic. Preserve the database and backups.

```sh
ssh magazedia 'grep -E "^(Release |Rollback |Stopping old writer |Started )" /home/deploy/registration-5fa9c44035634521b6edfa1a65cc4b95/release.log'
```

Run `/home/deploy/update.sh <full-rollback-image>` on the server with the image from the Rollback line. Verify the prior revision `f433b2f8346b762edb800f3e11dad14a23e067b8` and repeat the origin checks.
