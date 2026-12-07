#!/bin/bash
set -euo pipefail

# --- CONFIGURATION ---
BACKUP_DIR="/home/deploy/backups"
TIMESTAMP=$(date +"%Y-%m-%d_%H-%M")
BACKUP_FILENAME="wiki_backup_$TIMESTAMP.tar.gz"
# Local archives are a convenience copy; Drive keeps 60 days. Each archive holds the whole
# sitefiles tree (about 1 GB by December 2026), so 28 days no longer fits on the 38 GB disk.
RETENTION_DAYS=7
CLOUD_RETENTION="60d"
CLOUD_DEST="gdrive:ServerBackups/Magazedia"
# Upload in 64 MiB pieces rather than rclone's default 8 MiB: about 12 requests for a 1 GB
# archive instead of about 120. Without a client_id of its own, rclone shares Google's
# per-minute request quota with every other rclone user, and fewer requests means fewer
# chances to hit it. rclone buffers one piece in memory per transfer.
DRIVE_CHUNK_SIZE="64M"

# The rclone remote is configured under the deploy user. Name it explicitly so this
# script behaves identically whether run as deploy or from the root crontab (root's
# rclone would otherwise look in /root/.config and find no remote).
export RCLONE_CONFIG="${RCLONE_CONFIG:-/home/deploy/.config/rclone/rclone.conf}"

mkdir -p "$BACKUP_DIR"

echo "Starting backup: $BACKUP_FILENAME"

SNAPSHOT_DIR="$BACKUP_DIR/snapshot_$TIMESTAMP"
mkdir -p "$SNAPSHOT_DIR/data"

# Remove the working snapshot however this script exits, including on error.
trap 'rm -rf "$SNAPSHOT_DIR"' EXIT

# 1. Site files.
#    Copy the whole sitefiles tree rather than a whitelist of subdirectories, so that
#    new sites (SiteId 2 = Fanfare, 3 = CRTR) and any new subdirectory type are covered
#    automatically instead of being silently omitted.
echo "Copying sitefiles..."
cp -r /opt/wiki/data/sitefiles "$SNAPSHOT_DIR/data/sitefiles"

# 2. Database.
#    SQLite online backup, safe against the live WAL-mode writer. A plain cp can capture
#    a torn page or miss commits still sitting in the -wal file.
echo "Backing up database..."
sqlite3 /opt/wiki/data/app.db ".backup '$SNAPSHOT_DIR/data/app.db'"

# 3. Deployed certificates.
#    Restored first on a rebuild so HTTPS comes straight back without calling Let's
#    Encrypt, which rate-limits issuance. Reissuing is the fallback, not the default.
#
#    key.pem is mode 0600 owned by UID 1654, so it is unreadable by the deploy user.
#    Copy what is readable and say plainly when the key was missed, rather than aborting
#    the whole backup over it.
if cp -r /opt/wiki/certs "$SNAPSHOT_DIR/certs" 2>/dev/null; then
	echo "Copied deployed certificates."
else
	rm -rf "$SNAPSHOT_DIR/certs"
	echo "NOTE: /opt/wiki/certs not fully readable as $(id -un) - certificates NOT backed up."
	echo "      key.pem is 0600 owned by UID 1654. Run this script from the root crontab."
fi

# 4. certbot state (accounts, archive, renewal config).
#    Without this a rebuilt host can serve a restored certificate but has no renewal
#    lineage, so nothing renews and HTTPS lapses ~90 days later. Root-only.
if [ -r /etc/letsencrypt/archive ]; then
	echo "Copying certbot state..."
	tar -czf "$SNAPSHOT_DIR/letsencrypt.tar.gz" -C /etc letsencrypt
else
	echo "NOTE: /etc/letsencrypt not readable as $(id -un) - certbot renewal state NOT backed up."
	echo "      Run this script from the root crontab to include it."
fi

# 5. The scripts and schedule needed to rebuild the host.
cp /home/deploy/update.sh "$SNAPSHOT_DIR/update.sh"
cp /home/deploy/backup_wiki.sh "$SNAPSHOT_DIR/backup_wiki.sh"
cp /home/deploy/.config/rclone/rclone.conf "$SNAPSHOT_DIR/rclone.conf" 2>/dev/null || true
crontab -l > "$SNAPSHOT_DIR/crontab.txt" 2>/dev/null || true

# 6. Compress. Keep archives owned by deploy even when run as root, so rotation and
#    manual retrieval work the same either way.
tar -czf "$BACKUP_DIR/$BACKUP_FILENAME" -C "$BACKUP_DIR" "snapshot_$TIMESTAMP"
chown deploy:deploy "$BACKUP_DIR/$BACKUP_FILENAME" 2>/dev/null || true
chmod 600 "$BACKUP_DIR/$BACKUP_FILENAME"

# 7. Upload to Google Drive.
#    A failed upload must not stop local rotation: the archives are large enough that
#    skipping it for a few days would fill the disk the live database is on.
echo "Uploading to Google Drive ($CLOUD_DEST)..."
UPLOAD_OK=true
if ! rclone copy --drive-chunk-size "$DRIVE_CHUNK_SIZE" "$BACKUP_DIR/$BACKUP_FILENAME" "$CLOUD_DEST"; then
	UPLOAD_OK=false
	echo "UPLOAD FAILED $(date -u +"%Y-%m-%dT%H:%M:%SZ"): $BACKUP_FILENAME is only on this server."
fi

# 8. Local rotation.
find "$BACKUP_DIR" -name "wiki_backup_*.tar.gz" -mtime +$RETENTION_DAYS -delete

# 9. Cloud rotation.
#    Skipped after a failed upload, so a long run of failures never ages out the last
#    good copies on Drive.
if [ "$UPLOAD_OK" = true ]; then
	echo "Cleaning up old Google Drive backups..."
	rclone delete --min-age $CLOUD_RETENTION "$CLOUD_DEST" --include "wiki_backup_*.tar.gz"
	echo "Backup process complete!"
else
	echo "Skipped Google Drive cleanup because the upload failed."
	echo "Backup process finished WITH ERRORS."
	exit 1
fi
