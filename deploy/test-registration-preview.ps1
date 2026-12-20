#requires -Version 5.1
# Build a private preview of the tested archive. Never mount the live database.
$ErrorActionPreference = 'Stop'
$Archive = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../.local/registration-preview.tar')).ProviderPath
$Hash = 'fcad9cb6cff4653066ab14375346bacb8737174b650f079892fbe31585430834'
$Hasher = [Security.Cryptography.SHA256]::Create()
try { $ActualHash = [BitConverter]::ToString($Hasher.ComputeHash([IO.File]::ReadAllBytes($Archive))).Replace('-', '') }
finally { $Hasher.Dispose() }
if ($ActualHash -ne $Hash) { throw 'Unexpected release archive.' }
$Chrome = Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'
if (!(Test-Path -LiteralPath $Chrome)) { throw 'Chrome is required for the isolated preview.' }
$Inbox = (Read-Host 'Your test inbox for all preview messages').Trim()
if ($Inbox -cnotmatch '^[a-zA-Z0-9_.+%-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$') { throw 'Enter a single email address.' }
$Run = [Guid]::NewGuid().ToString('N')
$RemoteArchive = "/home/deploy/registration-$Run.tar"
$Target = "magazedia:$RemoteArchive"
& scp.exe -q -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=15 $Archive $Target
if ($LASTEXITCODE) { throw 'Archive upload failed.' }
$Remote = @'
set -euo pipefail
umask 077
archive=/home/deploy/registration-__RUN__.tar
name=registration-__RUN__
scratch=$(mktemp -d)
cleanup() {
  docker rm -f "$name" >/dev/null 2>&1 || true
  if [[ "${volume_created:-}" == yes ]]; then docker volume rm "$name" >/dev/null; fi
  rm -f -- "$archive"
  if [[ "$scratch" == /tmp/tmp.* ]]; then rm -rf -- "$scratch"; fi
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM
[[ $(id -un) == deploy ]]
echo "__HASH__  $archive" | sha256sum -c -
[[ $(docker inspect -f '{{.Image}}' wikiwikiworld) == sha256:01604834e4b4848e3fd9d12bd9e27abbb751d39c47ed3e2bd5b97a283d101898 ]] || { echo "Live build changed. Stop for review."; exit 1; }
keys=/home/deploy/secrets/wikiwikiworld.env
for key in Email__Sites__1__ApiKey Turnstile__SecretKey; do
  [[ $(grep -c "^${key}=." "$keys") == 1 ]] || { echo "Check $key"; exit 1; }
done
space() { df -Pk "$1" | awk 'END {print $4}'; }
dockerroot=/opt/wiki/data
[[ $(space "$dockerroot") -gt 3145728 ]] || { echo 'Less than 3 GiB free before build. Stopping.'; exit 1; }
sha=ad38f01ec2ab2b9fd8d5c26638c8d45451de6c7e
image=ghcr.io/qingcharles/wikiwikiworld:registration-preview-${sha:0:12}
docker buildx build --platform linux/amd64 -f deploy/Dockerfile --label "org.opencontainers.image.revision=$sha" --tag "$image" --load - < "$archive"
df -h /opt/wiki/data
[[ $(space /opt/wiki/data) -gt 2097152 ]] || { echo 'Less than 2 GiB left. Stopping.'; exit 1; }
tar -xf "$archive" -C "$scratch" src/WikiWikiWorld.Data/SqliteScripts/Create.sql
docker volume create "$name" >/dev/null
volume_created=yes
docker run --rm -i --pull=never --network=none -v "$name:/data" python:3.14-slim python -B -c 'import os,sqlite3,sys; os.chown("/data",1654,1654); os.setgroups([]); os.setgid(1654); os.setuid(1654); db=sqlite3.connect("/data/app.db"); db.executescript(sys.stdin.read()); db.close()' < "$scratch/src/WikiWikiWorld.Data/SqliteScripts/Create.sql"
export JwtSettings__Secret="$(openssl rand -hex 48)"
export Email__RedirectAllTo='__INBOX__'
docker run -d --rm --name "$name" --env-file <(grep -E '^(Email__Sites__1__ApiKey|Turnstile__SecretKey)=' "$keys") -e JwtSettings__Secret -e Email__RedirectAllTo -e IndexNow__Key= -e ASPNETCORE_ENVIRONMENT=Production -p 127.0.0.1:17443:443 -v "$name:/app/data" -v /opt/wiki/certs:/app/certs:ro "$image" >/dev/null
unset JwtSettings__Secret
probe() { curl --noproxy '*' --resolve en.magazedia.com:17443:127.0.0.1 --max-time 8 -fsS "https://en.magazedia.com:17443/$1"; }
for i in {1..45}; do
  if probe register: > "$scratch/form" 2>/dev/null && grep -q FormIssued "$scratch/form"; then break; fi
  sleep 1
done
grep -q FormIssued "$scratch/form" || { echo 'Preview registration page unavailable.'; exit 1; }
probe confirm-email: > "$scratch/confirm"
grep -q '0x4AAAAAAG5ceKE0u5yfPqcp' "$scratch/confirm"
grep -q 'data-action="signup"' "$scratch/confirm"
echo PREVIEW_READY
sleep 900
'@
$Remote = $Remote.Replace('__RUN__',$Run).Replace('__HASH__',$Hash).Replace('__INBOX__',$Inbox)
$Start = New-Object System.Diagnostics.ProcessStartInfo
$Start.FileName = (Get-Command ssh.exe -CommandType Application -TotalCount 1).Source
$Start.Arguments = '-T -o BatchMode=yes -o StrictHostKeyChecking=yes -o ExitOnForwardFailure=yes -o ServerAliveInterval=20 -L 127.0.0.1:17443:127.0.0.1:17443 magazedia bash -s'
$Start.UseShellExecute = $false
$Start.RedirectStandardInput = $true
$Start.RedirectStandardOutput = $true
$Process = [Diagnostics.Process]::Start($Start)
$Ready = $false
try {
    $Bytes = [Text.Encoding]::UTF8.GetBytes($Remote.Replace("`r`n", "`n") + "`n")
    $Process.StandardInput.BaseStream.Write($Bytes,0,$Bytes.Length)
    $Process.StandardInput.Close()
    while ($null -ne ($Line = $Process.StandardOutput.ReadLine())) {
        if ($Line -ne 'PREVIEW_READY') { Write-Host $Line; continue }
        $Ready = $true
        $Profile = Join-Path $env:TEMP "wiki-preview-$Run"
        Write-Host 'Preview ready for 15 minutes. Keep this window open. Use only the new Chrome window and disposable passwords.'
        Write-Host 'For a link test, copy the link from your email and paste it into that same preview window.'
        Start-Process -FilePath $Chrome -ArgumentList @("--user-data-dir=`"$Profile`"", '--no-first-run','--no-default-browser-check','--disable-sync','--no-proxy-server','"--host-resolver-rules=MAP en.magazedia.com 127.0.0.1"','https://en.magazedia.com:17443/register:')
    }
    $Process.WaitForExit()
    if (!$Ready -or $Process.ExitCode -ne 0) { throw 'Preview did not complete. The live site has not been switched.' }
    Write-Host 'Preview ended. Close the preview Chrome window.'
} finally { $Process.Dispose() }
