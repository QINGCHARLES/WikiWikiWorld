#!/bin/bash
# Run on Linux with GNU tar, SQLite, uuidgen and rclone. Only use a temporary local remote.
set -euo pipefail
Root=$(mktemp -d)
trap 'rm -rf -- "$Root"' EXIT
cd "$(dirname "$0")"
mkdir -p "$Root"/{certs,letsencrypt,data/sitefiles/2,backups,drive,.config/rclone,bin,secrets}
sed -e "s|^DEPLOY=.*|DEPLOY=$Root|" -e "s|^REMOTE=.*|REMOTE=$Root/drive|" \
	-e "s|/opt/wiki|$Root|g; s|-C /etc |-C $Root |" \
	-e '/^(( EUID == 0 ))/d' -e 's|^STAMP=.*|STAMP=2030-01-03_04-00|' backup_wiki.sh > "$Root/backup_wiki.sh"
cd "$Root"
export PATH="$Root/bin:$PATH"
touch update.sh .config/rclone/rclone.conf
echo key > certs/key.pem
echo pem > certs/cert.pem
echo asset > 'data/sitefiles/2/a b'
ln -s 'sitefiles/example' data/sitefiles/link
sqlite3 data/app.db 'create table Items(Id integer); insert into Items values(42);'
echo 'LogWeb__ApiKey=test' > secrets/wikiwikiworld.env
printf '#!/bin/bash\necho schedule\n' > bin/crontab
printf '#!/bin/bash\necho "$*" >> alerts\n' > bin/logger
printf '#!/bin/bash\ncat >> headers; echo "$*" >> events\n' > bin/curl
chmod +x bin/*
New=wiki_backup_2030-01-03_04-00.tar.gz
Prefix=snapshot_2030-01-03_04-00
Old=wiki_backup_2020-01-01_04-00.tar.gz
echo unique > "backups/$Old"
echo expired > "drive/$Old"
touch -d '90 days ago' "drive/$Old"
echo keep > drive/unrelated
touch -d '90 days ago' drive/unrelated
head -c 2097152 /dev/urandom > data/sitefiles/2/noise

ExpectFailure() {
	if bash backup_wiki.sh > log 2>&1; then cat log; exit 1; fi
	grep -q "failed during $1" log || { cat log; exit 1; }
	grep -q "failed during $1" events
	! compgen -G 'backups/.wiki-work.*' || exit 1
	! compgen -G 'drive/*.partial' || exit 1
	test ! -e "drive/$New"
	test -s "drive/$Old"
	test -s "backups/$Old"
}

(flock -n 9; ExpectFailure locking) 9<backups
printf '#!/bin/bash\necho 1000\n' > bin/df
chmod +x bin/df
ExpectFailure preflight
rm bin/df

# A producer can finish with a valid gzip stream but report a changed input.
printf '#!/bin/bash\n/usr/bin/tar "$@" || exit 1\nif [[ $2 == - ]]; then exit 1; fi\n' > bin/tar
chmod +x bin/tar
ExpectFailure streaming
sed -i 's/then exit 1/then kill -TERM "$PPID"; exit 1/' bin/tar
ExpectFailure streaming
rm bin/tar

RealRclone=$(command -v rclone)
export RealRclone
cat > bin/rclone <<'EOF'
#!/bin/bash
case "$1:$Fault" in
	md5sum:offline) exit 1 ;;
	rcat:disconnect) head -c 4096 >/dev/null; exit 1 ;;
	rcat:corrupt) cat >/dev/null; echo corrupt > "$2"; exit 0 ;;
	moveto:rename) exit 1 ;;
esac
exec "$RealRclone" "$@"
EOF
chmod +x bin/rclone
Fault=offline ExpectFailure preflight
Fault=disconnect ExpectFailure streaming
Fault=corrupt ExpectFailure verification
Fault=rename ExpectFailure publication
rm bin/rclone
grep -q '^X-Api-Key: test' headers

# Simulate cache writers finishing after enumeration. A disappearing original must
# still abort the stream, while cache churn must not affect the restored tree.
export Images=data/sitefiles/2/images/eeb49a7f-cb50-4064-ad96-bd3a39073455
mkdir -p "$Images" data/sitefiles/2/images/_staging/v2
echo staged > data/sitefiles/2/images/_staging/v2/inflight.jpg.tmp
echo avif > "$Images/12.avif"
echo video > "$Images/13.mp4"
echo poster > "$Images/13.mp4.poster.jpg"
echo original > "$Images/14.jpg"
echo unrelated > data/sitefiles/2/14.jpg.w640.avif
cat > bin/tar <<'EOF'
#!/bin/bash
if [[ $2 == - ]]; then
	rm -- "$Images/$Vanish"
fi
exec /usr/bin/tar "$@"
EOF
chmod +x bin/tar
Vanish=14.jpg ExpectFailure streaming
echo original > "$Images/14.jpg"
cp -a data/sitefiles expected
Temp=.display-2b84d636b2eb434194e4d1750bb43512.tmp
touch "$Images/$Temp" "$Images/.share-0123456789abcdef0123456789abcdef.tmp" \
	"$Images/12.avif.w640.avif" "$Images/14.jpg.cover-social-v3.jpg" \
	"$Images/14.jpg.header-center-social-v3.jpg" "$Images/14.jpg.header-social-v1.jpg"
export Vanish=$Temp
bash backup_wiki.sh
rm bin/tar
test ! -e "backups/$New"
test ! -e "drive/$Old"
test -s drive/unrelated
test -s "backups/$Old"
mkdir restore
tar -xzf "drive/$New" -C restore
diff -r --no-dereference expected "restore/$Prefix/data/sitefiles"
test "$(sqlite3 "restore/$Prefix/data/app.db" 'select Id from Items')" = 42
for File in certs/key.pem letsencrypt.tar.gz crontab.txt backup_wiki.sh rclone.conf; do
	test -f "restore/$Prefix/$File"
done
Before=$(md5sum "drive/$New")
if bash backup_wiki.sh > log 2>&1; then exit 1; fi
grep -q 'already exists on Drive' log
test "$Before" = "$(md5sum "drive/$New")"
echo "Backup regression checks passed"
