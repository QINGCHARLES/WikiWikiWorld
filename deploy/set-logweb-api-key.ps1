#requires -Version 7.0

$ErrorActionPreference = 'Stop'
$Ssh = Get-Command ssh -CommandType Application -TotalCount 1
$SecureKey = Read-Host 'LoveRats LogWeb API key' -AsSecureString
$KeyBuffer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SecureKey)
try {
	$ApiKey = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($KeyBuffer)
	if ($ApiKey -cnotmatch '\A[!-~]{32,}\z') {
		throw 'Enter the LogWeb API key as shown in My API key, with no spaces or line breaks.'
	}
	$EncodedKey = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes($ApiKey))
}
finally {
	[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($KeyBuffer)
	$SecureKey.Dispose()
	$ApiKey = $null
}

# This script and the encoded key travel through encrypted SSH stdin.
$RemoteScript = @'
set -euo pipefail
umask 077
SecretsFile=/home/deploy/secrets/wikiwikiworld.env
if [[ ! -f "$SecretsFile" || -L "$SecretsFile" || ! -O "$SecretsFile" ]] ||
    ! grep -q '^JwtSettings__Secret=.\{32,\}' "$SecretsFile"; then
    echo "Missing or incomplete $SecretsFile. No changes made." >&2
    exit 1
fi

TempFile=$(mktemp "${SecretsFile}.XXXXXX")
trap 'rm -f -- "$TempFile"' EXIT
awk '!/^LogWeb__ApiKey(=|$)/' "$SecretsFile" > "$TempFile"
printf 'LogWeb__ApiKey=' >> "$TempFile"
printf '%s' "$EncodedKey" | base64 --decode >> "$TempFile"
printf '\n' >> "$TempFile"
mv -fT -- "$TempFile" "$SecretsFile"
'@

$SshStart = [Diagnostics.ProcessStartInfo]::new($Ssh.Source)
$SshStart.UseShellExecute = $false
$SshStart.RedirectStandardInput = $true
$SshStart.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
foreach ($Argument in @('-T', '-o', 'BatchMode=yes', 'magazedia', 'bash -s')) {
	$SshStart.ArgumentList.Add($Argument)
}

$SshProcess = [Diagnostics.Process]::Start($SshStart)
try {
	$SshProcess.StandardInput.Write("EncodedKey='$EncodedKey'`n")
	$SshProcess.StandardInput.Write($RemoteScript.Replace("`r`n", "`n") + "`n")
	$SshProcess.StandardInput.Close()
	$SshProcess.WaitForExit()
	if ($SshProcess.ExitCode -ne 0) {
		throw "The production env file update failed (SSH exit $($SshProcess.ExitCode))."
	}
}
finally {
	$EncodedKey = $null
	$SshProcess.Dispose()
}

Write-Host 'Installed LogWeb__ApiKey in the production env file. The next normal deployment will load it.'
