#requires -Version 5.1
# Release the exact registration preview. SSH disconnects do not interrupt the server-side cutover.
$ErrorActionPreference = 'Stop'
$Archive = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../.local/registration-preview.tar')).ProviderPath
$Script = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'registration-cutover.sh')).ProviderPath
$Hasher = [Security.Cryptography.SHA256]::Create()
try { $Hash = [BitConverter]::ToString($Hasher.ComputeHash([IO.File]::ReadAllBytes($Archive))).Replace('-', '') }
finally { $Hasher.Dispose() }
if ($Hash -ne 'fcad9cb6cff4653066ab14375346bacb8737174b650f079892fbe31585430834') { throw 'Unexpected preview archive.' }
& (Join-Path $PSScriptRoot 'check-registration-release.ps1') -ShowAccounts
Write-Host 'Review the account names above privately. Existing accounts will be grandfathered. Deleted and disabled accounts retain those flags.'
Write-Host 'The deployment briefly stops the site and enables email verification. Use only after testing the link and code in preview.'
if ((Read-Host 'Type LIVE to start, or press Enter to cancel') -cne 'LIVE') { return }
$Options = @('-o','BatchMode=yes','-o','StrictHostKeyChecking=yes','-o','ConnectTimeout=15','-o','ServerAliveInterval=20')
$Folder = '/home/deploy/registration-' + [Guid]::NewGuid().ToString('N')
Write-Host "Release log on server $Folder/release.log"
& ssh.exe @Options magazedia "mkdir -m 700 $Folder"
if ($LASTEXITCODE) { throw 'Could not create a private working directory.' }
& scp.exe @Options -q $Archive "magazedia:$Folder/release.tar"
if ($LASTEXITCODE) { throw 'Archive upload failed.' }
& scp.exe @Options -q $Script "magazedia:$Folder/cutover.sh"
if ($LASTEXITCODE) { throw 'Script upload failed.' }
$Launch = 'cd ' + $Folder + ' || exit 1; umask 077; sed -i ''s/\r$//'' cutover.sh; bash -n cutover.sh || exit 1; : >release.log || exit 1; nohup bash cutover.sh >>release.log 2>&1 </dev/null & pid=$!; echo $pid >pid; tail --pid=$pid -n +1 -f release.log; wait $pid && grep -Fxq ''RESULT=0 phase=verified'' release.log'
& ssh.exe @Options magazedia $Launch
if ($LASTEXITCODE) { throw "Do not rerun. Inspect the release log with: ssh magazedia cat $Folder/release.log" }
Write-Host 'Production checks passed. Share only the release output below the account review.'
