#!/usr/bin/env bash
# One-time cutover from the Talk link release to the tested registration image.
set -euo pipefail
umask 077
cd "$(dirname "$0")"
exec 9>/home/deploy/.registration-release.lock
flock -n 9 || { echo 'Another registration release is running.'; exit 1; }
sha=ad38f01ec2ab2b9fd8d5c26638c8d45451de6c7e
old=sha256:01604834e4b4848e3fd9d12bd9e27abbb751d39c47ed3e2bd5b97a283d101898
repo=ghcr.io/qingcharles/wikiwikiworld
preview=$repo:registration-preview-ad38f01ec2ab
rel=release-$(date -u +%Y%m%dT%H%M%SZ)-ad38f01ec2ab
rollback=$repo:rollback-before-$rel
db=/opt/wiki/data/app.db
sql=src/WikiWikiWorld.Data/SqliteScripts
keys=/home/deploy/secrets/wikiwikiworld.env
phase=checking
finish() {
    result=$?
    trap - EXIT
    set +e
    if ((result != 0)); then
        echo "Release stopped during $phase. Do not repeat the migration. Inspect this log."
        if [[ $phase == backfill ]]; then
            docker start wikiwikiworld || echo 'ERROR: original container could not be restarted'
        elif [[ $phase == switching || $phase == startup ]]; then
            echo 'Restoring the previous application image. Database backups are retained.'
            /home/deploy/update.sh "$rollback" || echo 'ERROR: application rollback failed'
        fi
    fi
    echo "RESULT=$result phase=$phase"
    exit "$result"
}
trap finish EXIT
check_live() {
    [[ $(docker inspect -f '{{.Image}} {{.State.Status}}' wikiwikiworld) == "$old running" ]] || { echo 'Live build changed.'; exit 1; }
    [[ $(docker inspect -f '{{range .Mounts}}{{if eq .Destination "/app/data"}}{{.Source}}{{end}}{{end}}' wikiwikiworld) == /opt/wiki/data ]]
}
space() {
    available=$(df -Pk /opt/wiki/data | awk 'END {print $4}')
    size=$(stat -c %s "$db")
    echo "Free KiB $available"
    ((available > $1 * (size / 1024 + 1) + 1048576)) || { echo 'Insufficient space for backups and working room.'; exit 1; }
}
echo "Release $rel revision $sha"
echo "Rollback $rollback digest $old"
[[ $(id -un) == deploy && -x /home/deploy/update.sh ]]
check_live
echo 'fcad9cb6cff4653066ab14375346bacb8737174b650f079892fbe31585430834  release.tar' | sha256sum -c -
tar -xf release.tar deploy/db-update.sh deploy/db_update.py "$sql/AddEmailVerifications.sql" "$sql/CheckEmailVerificationsBefore.sql" "$sql/VerifyEmailVerifications.sql" "$sql/MarkExistingAccountsVerified.sql" "$sql/VerifyExistingAccountsVerified.sql"
chmod 644 deploy/db_update.py "$sql"/*.sql
chmod 755 deploy/db-update.sh
for key in Email__Sites__1__ApiKey Turnstile__SecretKey JwtSettings__Secret; do
    [[ $(grep -ic "^$key=" "$keys") == 1 ]] && grep -q "^$key=." "$keys" || { echo "Check $key"; exit 1; }
done
if grep -Ei '^(Email__|Turnstile__|ASPNETCORE_ENVIRONMENT=|DOTNET_ENVIRONMENT=|ConnectionStrings__DefaultConnection=|ApplicationStartup__DataPath=)' "$keys" |
    grep -Eiv '^(Email__Sites__1__ApiKey=.+|Turnstile__SecretKey=.+|Turnstile__SiteKey=0x4AAAAAAG5ceKE0u5yfPqcp|Email__Delivery=Zoho|Turnstile__VerifyHostname=true|Email__RedirectAllTo=|(ASPNETCORE|DOTNET)_ENVIRONMENT=Production|ApplicationStartup__DataPath=/app/data|ConnectionStrings__DefaultConnection=Data Source=/app/data/app.db)$' >/dev/null; then
    echo 'Unexpected production overrides. Review settings privately.'; exit 1
fi
[[ $(docker image inspect -f '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$preview") == "$sha" ]]
image=$(docker image inspect -f '{{.Id}}' "$preview")
docker image inspect python:3.14-slim >/dev/null
space 2
docker run --rm --network=none --pull=never --read-only --user 1654:1654 -i -v /opt/wiki/data:/data:ro python:3.14-slim python -B - <<'PY'
import sqlite3
db=sqlite3.connect("file:/data/app.db?mode=ro",uri=True)
if db.execute("SELECT count(*),count(DateDeleted),sum(IsDisabled) FROM Users").fetchone() != (148,117,12):
    raise SystemExit("Account totals changed since review. Check accounts again.")
if db.execute("SELECT 1 FROM sqlite_schema WHERE name='EmailVerifications'").fetchone():
    raise SystemExit("Verification schema already present. Stop for inspection.")
PY
phase=pinning
docker buildx imagetools create --prefer-index=false --tag "$rollback" "$repo@$old"
docker tag "$old" "$rollback"
docker tag "$image" "$repo:$rel"
docker push "$repo:$rel"
docker pull "$repo:$rel"
[[ $(docker image inspect -f '{{.Id}}' "$repo:$rel") == "$image" ]]
echo "Tested image $image"
check_live
space 2
phase=schema
deploy/db-update.sh production "$db" "$sql/AddEmailVerifications.sql" "$sql/VerifyEmailVerifications.sql" "$sql/CheckEmailVerificationsBefore.sql"
cat > before-backfill.sql <<'SQL'
SELECT NOT EXISTS (SELECT 1 FROM EmailVerifications)
 AND NOT EXISTS (SELECT 1 FROM Users WHERE DateHumanChecked IS NOT NULL)
 AND NOT EXISTS (SELECT 1 FROM Users WHERE coalesce(trim(NormalizedEmail),'')='')
 AND NOT EXISTS (SELECT NormalizedEmail FROM Users GROUP BY NormalizedEmail HAVING count(*)>1)
 AND (SELECT count(*) FROM Users)=148;
SQL
chmod 644 before-backfill.sql
space 1
check_live
phase=backfill
echo "Stopping old writer $(date -u +%FT%TZ)"
docker stop wikiwikiworld
[[ $(docker inspect -f '{{.State.Running}}' wikiwikiworld) == false ]]
deploy/db-update.sh production "$db" "$sql/MarkExistingAccountsVerified.sql" "$sql/VerifyExistingAccountsVerified.sql" before-backfill.sql
phase=switching
/home/deploy/update.sh "$repo:$rel"
phase=startup
probe() { curl --noproxy '*' --resolve "$1:443:127.0.0.1" --max-time 12 -fsS "https://$1/$2"; }
ready=no
for i in {1..40}; do
    if probe en.magazedia.com register: > form.html 2>/dev/null && grep -q FormIssued form.html; then ready=yes; break; fi
    sleep 1
done
[[ $ready == yes ]]
[[ $(docker inspect -f '{{.Image}} {{.State.Status}} {{.RestartCount}} {{.Config.User}}' wikiwikiworld) == "$image running 0 1654" ]]
probe en.magazedia.com confirm-email: > confirm.html
grep -q 'data-action="signup"' confirm.html
grep -q '0x4AAAAAAG5ceKE0u5yfPqcp' confirm.html
rm -f -- form.html confirm.html
phase=live
docker inspect -f 'Started {{.State.StartedAt}} revision {{index .Config.Labels "org.opencontainers.image.revision"}} user={{.Config.User}} restarts={{.RestartCount}}' wikiwikiworld
docker tag "$image" "$repo:latest"
docker push "$repo:latest"
for host in en.magazedia.com ja.magazedia.com ar.magazedia.com magazedia.com en.cinepedia.wiki; do
    status=$(curl --noproxy '*' --resolve "$host:443:127.0.0.1" --max-time 20 -sS -o /dev/null -w '%{http_code}' "https://$host/")
    echo "$host $status"
    [[ $status == 200 ]]
done
status=$(curl --noproxy '*' --resolve en.magazedia.com:443:127.0.0.1 --max-time 15 -sS -o /dev/null -w '%{http_code}' https://en.magazedia.com/api/downloads)
echo "Anonymous downloads $status"
[[ $status == 401 ]]
errors=$(docker logs wikiwikiworld 2>&1 | awk '/fail:|crit:|Unhandled/{n++} END{print n+0}')
echo "Logged failures $errors"
[[ $errors == 0 ]]
df -h /opt/wiki/data
phase=verified
