#requires -Version 7.0
# Installs the Postmark server token and the Cloudflare Turnstile keys in the production env file, without showing the
# secrets on screen or writing them to disk on this PC. See doc/account-security-plan.md, "What the release needs".
# The next deployment loads them; the running container is not touched.

$ErrorActionPreference = 'Stop'
$Ssh = Get-Command ssh -CommandType Application -TotalCount 1

<#
.SYNOPSIS
Asks for one value and returns it base64-encoded, so it can travel through SSH standard input without quoting problems.
.PARAMETER Prompt
What to ask for.
.PARAMETER Pattern
The shape a valid value must have.
.PARAMETER Masked
Hides the typed value; the Turnstile site key is public and is shown.
#>
function Read-EncodedValue([string] $Prompt, [string] $Pattern, [switch] $Masked)
{
	for (;;)
	{
		if ($Masked)
		{
			$Secure = Read-Host $Prompt -AsSecureString
			$Buffer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secure)
			try { $Value = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($Buffer) }
			finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($Buffer); $Secure.Dispose() }
		}
		else
		{
			$Value = Read-Host $Prompt
		}

		$Value = $Value.Trim()
		if ($Value -cmatch $Pattern)
		{
			return [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes($Value))
		}

		Write-Host 'That does not look right; paste it again exactly as shown, with nothing else.' -ForegroundColor Yellow
	}
}

$Values = [ordered]@{
	Email__ApiKey = Read-EncodedValue 'Postmark server API token' '\A[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\z' -Masked
	Turnstile__SiteKey = Read-EncodedValue 'Turnstile site key (public)' '\A0x[0-9A-Za-z_-]{10,}\z'
	Turnstile__SecretKey = Read-EncodedValue 'Turnstile secret key' '\A0x[0-9A-Za-z_-]{10,}\z' -Masked
}

# Replaces each setting's line in the env file atomically, keeping every other line.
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
awk '!/^(Email__ApiKey|Turnstile__SiteKey|Turnstile__SecretKey)(=|$)/' "$SecretsFile" > "$TempFile"
for Name in Email__ApiKey Turnstile__SiteKey Turnstile__SecretKey; do
    printf '%s=' "$Name" >> "$TempFile"
    printf '%s' "${!Name}" | base64 --decode >> "$TempFile"
    printf '\n' >> "$TempFile"
done
mv -fT -- "$TempFile" "$SecretsFile"
'@

$SshStart = [Diagnostics.ProcessStartInfo]::new($Ssh.Source)
$SshStart.UseShellExecute = $false
$SshStart.RedirectStandardInput = $true
$SshStart.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
foreach ($Argument in @('-T', '-o', 'BatchMode=yes', 'magazedia', 'bash -s'))
{
	$SshStart.ArgumentList.Add($Argument)
}

$SshProcess = [Diagnostics.Process]::Start($SshStart)
try
{
	foreach ($Entry in $Values.GetEnumerator())
	{
		$SshProcess.StandardInput.Write("$($Entry.Key)='$($Entry.Value)'`n")
	}
	$SshProcess.StandardInput.Write($RemoteScript.Replace("`r`n", "`n") + "`n")
	$SshProcess.StandardInput.Close()
	$SshProcess.WaitForExit()
	if ($SshProcess.ExitCode -ne 0)
	{
		throw "The production env file update failed (SSH exit $($SshProcess.ExitCode))."
	}
}
finally
{
	$Values = $null
	$SshProcess.Dispose()
}

Write-Host 'Installed Email__ApiKey, Turnstile__SiteKey and Turnstile__SecretKey in the production env file. The next deployment loads them.'
