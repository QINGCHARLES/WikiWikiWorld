#requires -Version 5.1
[CmdletBinding()]
param([switch]$ShowAccounts)
$ErrorActionPreference = 'Stop'
$Candidate = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\.local\mail-release')).ProviderPath.Replace('\', '/')
# The isolated checkout belongs to the build account. Scope trust to this one read.
$Revision = git -c "safe.directory=$Candidate" -C $Candidate rev-parse --verify 'HEAD^{commit}'
if ($LASTEXITCODE -ne 0 -or $Revision -ne 'ad38f01ec2ab2b9fd8d5c26638c8d45451de6c7e') {
    throw 'The release candidate is unavailable or differs from the tested registration build.'
}
Write-Host "Local release candidate $Revision"
& (Join-Path $PSScriptRoot 'set-registration-keys.ps1') -CheckOnly
$Remote = @"
set -euo pipefail
[[ "`$(id -un)" == deploy ]]
echo "Production check (UTC) `$(date -u +%FT%TZ)"
docker inspect --format 'Live revision {{index .Config.Labels "org.opencontainers.image.revision"}} status={{.State.Status}} restarts={{.RestartCount}} image={{.Image}}' wikiwikiworld
[[ "`$(docker inspect --format '{{range .Mounts}}{{if eq .Destination "/app/data"}}{{.Source}}{{end}}{{end}}' wikiwikiworld)" == /opt/wiki/data ]]
test -x /home/deploy/update.sh
docker buildx version
df -h /opt/wiki/data | tail -1
docker run --rm -i --pull=never --network=none --read-only --user 1654:1654 --mount type=bind,src=/opt/wiki/data,dst=/data,readonly python:3.14-slim python -B - <<'PY'
import sqlite3, os, json
db=sqlite3.connect("file:/data/app.db?mode=ro",uri=True,timeout=5)
db.execute("PRAGMA query_only=ON")
db.execute("BEGIN")
def scalar(sql):
    return db.execute(sql).fetchone()[0]
print("Database MiB",round(os.path.getsize("/data/app.db")/1048576,1))
table=scalar("SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='EmailVerifications'")
column=scalar("SELECT count(*) FROM pragma_table_info('Users') WHERE name='DateHumanChecked'")
print("EmailVerifications",table,"DateHumanChecked",column)
if table:
    print("Existing email verification records",scalar("SELECT count(*) FROM EmailVerifications"))
print("Accounts, unconfirmed, disabled, deleted, missing address",*db.execute("SELECT count(*),count(*) FILTER(WHERE EmailConfirmed=0),count(*) FILTER(WHERE IsDisabled=1),count(DateDeleted),count(*) FILTER(WHERE coalesce(trim(NormalizedEmail),'')='') FROM Users").fetchone())
print("Duplicate email groups",scalar("SELECT count(*) FROM (SELECT NormalizedEmail FROM Users WHERE coalesce(trim(NormalizedEmail),'')<>'' GROUP BY NormalizedEmail HAVING count(*)>1)"))
if $($ShowAccounts.IsPresent):
    print("Private account review - do not paste these names into chat")
    for user,created,disabled,deleted in db.execute("SELECT UserName,DateCreated,IsDisabled,DateDeleted FROM Users ORDER BY DateCreated DESC"):
        print(json.dumps(user),str(created)[:10],"disabled" if disabled else "","deleted" if deleted else "")
db.close()
PY
"@
$Start = New-Object System.Diagnostics.ProcessStartInfo
$Start.FileName = (Get-Command ssh.exe -CommandType Application -TotalCount 1).Source
$Start.Arguments = '-T -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=12 magazedia bash -s'
$Start.UseShellExecute = $false
$Start.RedirectStandardInput = $true
$Process = [Diagnostics.Process]::Start($Start)
try {
    $Bytes = [Text.Encoding]::UTF8.GetBytes($Remote.Replace("`r`n", "`n") + "`n")
    $Process.StandardInput.BaseStream.Write($Bytes, 0, $Bytes.Length)
    $Process.StandardInput.Close()
    $Process.WaitForExit()
    if ($Process.ExitCode -ne 0) { throw 'Production inspection failed. No changes applied.' }
} finally { $Process.Dispose() }
