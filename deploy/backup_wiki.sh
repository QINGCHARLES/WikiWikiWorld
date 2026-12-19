#!/bin/bash
set -euo pipefail
umask 077
export LC_ALL=C

# Yield the CPU to visitors. The app runs in its own cgroup, so nice can't lower this job against it, but the
# scope's weight can (the app has 100). Not CPUWeight=idle: on a saturated host that could outlast rclone's
# two-hour limit. If systemd refuses the scope, the backup still runs at normal priority.
LowPriority=(systemd-run --scope --quiet -p CPUWeight=10)
if [[ $EUID == 0 && -z ${WIKI_BACKUP_SCOPED:-} ]]; then
	export WIKI_BACKUP_SCOPED=1
	if "${LowPriority[@]}" true; then
		exec "${LowPriority[@]}" "$BASH" "$0" "$@"
	fi
	echo "Could not lower CPU priority; continuing at normal priority" >&2
fi

DEPLOY=/home/deploy
BACKUPS=$DEPLOY/backups
DATA=/opt/wiki/data
REMOTE=gdrive:ServerBackups/Magazedia
export RCLONE_CONFIG=$DEPLOY/.config/rclone/rclone.conf
STAMP=$(date -u +%Y-%m-%d_%H-%M)
PREFIX=snapshot_$STAMP
NAME=wiki_backup_$STAMP.tar.gz
WORK=
PENDING=
STAGE=startup

# Keep diagnostics in cron's log and report only the stage and archive name to LogWeb.
Alert() {
	local Message="Magazedia backup $NAME failed during $STAGE"
	echo "$Message" >&2
	logger -p user.err -t wiki-backup -- "$Message" || :
	# Keep the credential out of both the command line and the backup.
	local Secrets=$DEPLOY/secrets/wikiwikiworld.env
	if [[ -r $Secrets ]] && grep -q '^LogWeb__ApiKey=.' "$Secrets"; then
		sed -n 's/^LogWeb__ApiKey=/X-Api-Key: /p' "$Secrets" |
			curl -fsS --max-time 10 -H @- -H 'Content-Type: application/json' \
				--data "{\"source\":\"WikiWikiWorld\",\"severity\":\"Error\",\"environment\":\"Production\",\"message\":\"$Message\"}" \
				https://log.iloverats.lol/api/logevent >/dev/null || echo "LogWeb delivery failed" >&2
	fi
}

Finish() {
	local Status=$?
	trap - EXIT
	if [[ -n $WORK ]]; then
		rm -rf -- "$WORK" || Status=1
	fi
	if [[ -n $PENDING ]]; then
		timeout 120 rclone deletefile "$REMOTE/$PENDING" || echo "Check Drive for leftover $PENDING" >&2
	fi
	if (( Status != 0 )); then Alert; fi
	exit "$Status"
}
trap Finish EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
trap 'exit 129' HUP

mkdir -p "$BACKUPS"
exec 9<"$BACKUPS"
STAGE=locking
flock -n 9 || { echo "A backup is already running"; exit 1; }
CpuWeight=$(cat "/sys/fs/cgroup$(cut -d: -f3 /proc/self/cgroup)/cpu.weight" 2>/dev/null || echo unknown)
echo "Starting backup: $NAME (CPU weight $CpuWeight)"

# Require exactly one matching Drive object. A listing failure is fatal even before upload.
DriveHash() {
	timeout 120 rclone md5sum "$REMOTE" --max-depth 1 --include "$1" --low-level-retries 3 |
		awk -v Name="$1" '$2 == Name { print $1 }'
}

STAGE=preflight
(( EUID == 0 )) || { echo "Run with sudo to capture TLS and root's schedule"; exit 1; }
[[ -s $DATA/app.db && -d $DATA/sitefiles ]]
Existing=$(DriveHash "$NAME")
[[ -z $Existing ]] || { echo "Archive already exists on Drive"; exit 1; }
# Only the SQLite snapshot and small recovery files need disk space.
DatabaseBytes=$(stat -c %s "$DATA/app.db")
if [[ -f $DATA/app.db-wal ]]; then
	DatabaseBytes=$((DatabaseBytes + $(stat -c %s "$DATA/app.db-wal")))
fi
RequiredBytes=$((DatabaseBytes + 2 * 1024 * 1024 * 1024 + 67108864))
AvailableBytes=$(df -B1 --output=avail "$BACKUPS" | tail -1)
if (( AvailableBytes < RequiredBytes )); then
	echo "Insufficient space: $AvailableBytes bytes free, $RequiredBytes required"
	exit 1
fi

STAGE=snapshot
WORK=$(mktemp -d "$BACKUPS/.wiki-work.XXXXXXXX")
SNAPSHOT=$WORK/$PREFIX
mkdir -p "$SNAPSHOT/data"
sqlite3 -readonly "$DATA/app.db" ".backup '$SNAPSHOT/data/app.db'"
[[ $(sqlite3 -readonly "$SNAPSHOT/data/app.db" 'PRAGMA quick_check;') == ok ]]
cp -r /opt/wiki/certs "$SNAPSHOT/certs"
[[ -s $SNAPSHOT/certs/key.pem && -s $SNAPSHOT/certs/cert.pem ]]
tar -czf "$SNAPSHOT/letsencrypt.tar.gz" -C /etc letsencrypt
cp "$DEPLOY/update.sh" "$DEPLOY/backup_wiki.sh" "$RCLONE_CONFIG" "$SNAPSHOT/"
crontab -l > "$SNAPSHOT/crontab.txt"

# List only durable inputs before tar starts. Match cache names under revision directories,
# never whole extensions: .avif can be an original and _staging/*.tmp can be a committed upload.
# Video posters are generated at upload time and must survive a restore.
(
	cd "$DATA"
	ImageDir='sitefiles/[0-9]+/images/[[:xdigit:]-]{36}'
	CacheTemp='\.(display|share)-[[:xdigit:]]{32}\.tmp'
	CacheCopy='[0-9]+\.[^./]+\.(w[0-9]+\.avif|(cover|header(-(top|center|bottom))?)-social-v[0-9]+\.jpg)'
	find sitefiles -regextype posix-extended ! -regex "$ImageDir/($CacheTemp|$CacheCopy)" -print0
) > "$WORK/files"
STAGE=streaming
PENDING="$NAME.$(uuidgen).partial"
# FD 3 feeds rclone. The synchronous checksum pipeline makes pipefail cover every writer.
{
	tar -czf - --transform="flags=rh;s,^sitefiles,$PREFIX/data/sitefiles," \
		-C "$WORK" "$PREFIX" -C "$DATA" --no-recursion --null -T "$WORK/files" |
		tee /dev/fd/3 | md5sum > "$WORK/checksum"
} 3>&1 | rclone rcat "$REMOTE/$PENDING" --drive-chunk-size 64M --stats 1m --stats-log-level NOTICE --max-duration 2h

STAGE=verification
read -r Digest _ < "$WORK/checksum"
[[ $Digest =~ ^[0-9a-f]{32}$ ]]
Uploaded=$(DriveHash "$PENDING")
[[ $Uploaded == "$Digest" ]] || { echo "Drive checksum mismatch or missing upload"; exit 1; }

STAGE=publication
rclone moveto --immutable "$REMOTE/$PENDING" "$REMOTE/$NAME"
PENDING=
Published=$(DriveHash "$NAME")
[[ $Published == "$Digest" ]] || { echo "Published checksum mismatch"; exit 1; }
echo "Verified $NAME MD5 $Digest"

STAGE=rotation
rclone delete --max-depth 1 --min-age 60d "$REMOTE" --include 'wiki_backup_*.tar.gz'
echo "Backup process complete: $NAME"
