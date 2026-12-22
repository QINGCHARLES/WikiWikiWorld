# Move `sitefiles` to a Hetzner volume

Status: **done.** The volume is mounted over `sitefiles`, and the old copy was deleted on 2026-12-22 after all 82,681 files matched byte for byte. The reboot in step 4 and the mount check under "Afterwards" are not recorded as done. Before the move the server had 4.8 GB free of 38 GB,
`sitefiles` was 20 GB (16.9 GB of originals) and was growing by about 3 GB a day. Pause bulk uploads
until this is done.

Only `sitefiles` moves. `app.db`, keys and certificates stay on the local disk. The volume is mounted
beside the app data and bind-mounted over `/opt/wiki/data/sitefiles`, so the container, `update.sh` and
`backup_wiki.sh` keep their paths. Source images are copied unchanged.

Every server step needs `sudo` and its password: connect with `ssh -t magazedia`.

## 0. Before starting

- Stop any import or upload job.
- Check that last night's backup finished, and how long it took (`--max-duration` is 2 hours):

      sudo tail -30 /home/deploy/wiki_backup.log
      sudo rclone --config /home/deploy/.config/rclone/rclone.conf about gdrive:

  The job also stops at its preflight when under about 2.7 GB is free, so it fails before the disk is full.

## 1. Create the volume (Hetzner console, costs money)

Server `magazedia` > Volumes > Create Volume: at least **50 GB** (about EUR 2.90 a month; about 9 days of room at 3 GB a day), **ext4**,
**automatic** mount. It appears as `/mnt/HC_Volume_<id>`. Watch `df -h "$V"`; grow it in the console, then run `sudo resize2fs /dev/disk/by-id/scsi-0HC_Volume_<id>`. It cannot shrink.

    V=/mnt/HC_Volume_<id>          # set in every new shell
    D=/opt/wiki/data/sitefiles
    mountpoint "$V" && df -h "$V" && grep HC_Volume /etc/fstab

## 2. First copy, site still running

    sudo install -d -o 1654 -g 1654 -m 755 "$V/sitefiles"
    sudo rsync -aHAX --numeric-ids --info=progress2 "$D/" "$V/sitefiles/"

## 3. Switch over (site is down for a few minutes)

Run one line at a time and stop at the first error. Keep clear of the 04:00 backup.

    docker stop wikiwikiworld
    sudo rsync -aHAX --numeric-ids --delete "$D/" "$V/sitefiles/"
    sudo rsync -aHAXnci --numeric-ids --delete "$D/" "$V/sitefiles/"   # checksum compare: must print nothing
    sudo mv "$D" "$D.old"
    sudo mkdir "$D"
    sudo chattr +i "$D"            # nothing can write here if the volume is ever missing
    sudo cp /etc/fstab /etc/fstab.before-sitefiles
    echo "$V/sitefiles $D none bind,nofail,x-systemd.requires-mounts-for=$V 0 0" | sudo tee -a /etc/fstab
    sudo systemctl daemon-reload
    sudo mount "$D"
    findmnt "$D"                   # must show the volume
    docker start wikiwikiworld     # start, not update.sh, which would also pull a new image

## 4. Verify

- Old cover images load, and one new test upload appears under `$V/sitefiles`.
- `df -h / "$V"`.
- Reboot once, then repeat `findmnt "$D"` and load a page.
- After the next backup, its log ends with `Backup process complete`. The job already follows the mount,
  so volume files are included. Hetzner server backups and snapshots do **not** include volumes.

## 5. Free the old copy

Only after step 4 passes, and with the owner's explicit go-ahead (this cannot be undone):

    sudo rm -rf /opt/wiki/data/sitefiles.old

## Rollback (before step 5)

    docker stop wikiwikiworld
    # Only if anything was uploaded since the switch (check that it fits on / first):
    sudo rsync -aHAX --numeric-ids "$D/" "$D.old/"
    sudo umount "$D" && sudo chattr -i "$D" && sudo rmdir "$D"
    sudo mv "$D.old" "$D"
    sudo cp /etc/fstab.before-sitefiles /etc/fstab && sudo systemctl daemon-reload
    docker start wikiwikiworld

## Afterwards

- `backup_wiki.sh` would archive an empty tree without complaint if the volume were missing. Add
  `mountpoint -q "$DATA/sitefiles"` to its preflight.
- The nightly job re-uploads every original and keeps 60 days of archives. At this size, check Drive
  space and the 2-hour limit, and consider syncing originals incrementally instead.
