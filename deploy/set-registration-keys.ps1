#requires -Version 5.1
# Run from an interactive PowerShell window. No keys in arguments, files or history.
[CmdletBinding()]
param([switch]$CheckOnly)

$ErrorActionPreference = 'Stop'
$SshPath = (Get-Command ssh.exe -CommandType Application -TotalCount 1).Source
$Names = [ordered]@{
    'Email__Sites__1__ApiKey' = 'Zoho CPaaS Magazedia Agent API key'
    'Turnstile__SecretKey' = 'Cloudflare Turnstile secret key'
}

function Invoke-RegistrationHost {
    param([string]$ScriptText)
    $Start = New-Object System.Diagnostics.ProcessStartInfo
    $Start.FileName = $SshPath
    $Start.Arguments = '-T -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=12 magazedia bash -s'
    $Start.UseShellExecute = $false
    $Start.RedirectStandardInput = $true
    $Start.RedirectStandardOutput = $true
    $Process = [Diagnostics.Process]::Start($Start)
    try {
        $Bytes = [Text.Encoding]::UTF8.GetBytes($ScriptText.Replace("`r`n", "`n") + "`n")
        $Process.StandardInput.BaseStream.Write($Bytes, 0, $Bytes.Length)
        $Process.StandardInput.Close()
        $Result = $Process.StandardOutput.ReadToEnd()
        $Process.WaitForExit()
        if ($Process.ExitCode -ne 0) { throw 'SSH or server check failed. Run with -CheckOnly to inspect the current state.' }
        return $Result.Trim()
    }
    finally { $Process.Dispose() }
}

$Preflight = @'
set -euo pipefail
umask 077
file=/home/deploy/secrets/wikiwikiworld.env
[[ "$(id -un)" == deploy && -f "$file" && ! -L "$file" && -O "$file" ]]
grep -q '^JwtSettings__Secret=.\{32,\}' "$file"
if grep -iq '^Turnstile__SiteKey=' "$file" && ! grep -qx 'Turnstile__SiteKey=0x4AAAAAAG5ceKE0u5yfPqcp' "$file"; then
    echo "Existing Turnstile site key override conflicts with the production widget." >&2
    exit 1
fi
if grep -Eiq '^Email__RedirectAllTo=.+|^Email__Delivery=([^Zz]|$)|^Turnstile__VerifyHostname=false' "$file"; then
    echo "Check production mail overrides and hostname verification before continuing." >&2
    exit 1
fi
'@
$Check = $Preflight + "`n" + @'
for name in Email__Sites__1__ApiKey Turnstile__SecretKey; do
    count=$(grep -ic "^$name=" "$file" || true)
    if (( count > 1 )); then echo "Duplicate setting $name" >&2; exit 1; fi
    if grep -Eiq "^$name=[^[:space:]]+" "$file"; then echo "$name"; fi
done
echo checked
'@
$Present = (Invoke-RegistrationHost $Check) -split '\r?\n'
if ($Present -notcontains 'checked') { throw 'Could not verify the production secrets file.' }
$Assignments = ''
foreach ($Name in $Names.Keys) {
    if ($Present -contains $Name) { Write-Host "$Name installed"; continue }
    Write-Host "$Name missing"
    if ($CheckOnly) { continue }
    $Secure = Read-Host $Names[$Name] -AsSecureString
    $Buffer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secure)
    try {
        $Value = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($Buffer).Trim()
        if ($Name -eq 'Email__Sites__1__ApiKey') { $Value = $Value -replace '^Zoho-enczapikey\s+', '' }
        if ($Value -cnotmatch '^[!-~]+$' -or $Value -eq 'Zoho-enczapikey' -or
            ($Name -like 'Turnstile__*' -and $Value -match '^[123]x0{10,}')) {
            throw 'Use a production key without quotes, spaces or line breaks. Nothing has been installed.'
        }
        $Assignments += "install_key $Name " + [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes($Value)) + "`n"
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($Buffer)
        $Secure.Dispose()
        $Value = $null
    }
}
if ($CheckOnly -or !$Assignments) { return }

$Install = @'
exec 9>"$file.registration.lock"
flock -n 9
temp=$(mktemp "$file.XXXXXX")
trap 'rm -f -- "$temp"' EXIT
awk '{print}' "$file" > "$temp"
install_key() {
    local name=$1 encoded=$2
    if grep -Eiq "^$name=[^[:space:]]+" "$file"; then
        echo "Setting changed during setup. Run again." >&2
        exit 1
    fi
    sed -i "/^$name=/Id" "$temp"
    printf '%s=' "$name" >> "$temp"
    printf '%s' "$encoded" | base64 --decode >> "$temp"
    printf '\n' >> "$temp"
}
'@
try {
    $Apply = $Preflight + "`n" + $Install + "`n" + $Assignments + @'
for name in Email__Sites__1__ApiKey Turnstile__SecretKey; do
    grep -Eiq "^$name=[^[:space:]]+" "$temp"
done
chmod 600 "$temp"
mv -fT -- "$temp" "$file"
echo installed
'@
    if ((Invoke-RegistrationHost $Apply) -ne 'installed') { throw 'Check installation with -CheckOnly.' }
}
finally { $Assignments = $null; $Apply = $null }
Write-Host 'Both secrets are present. The next deployment will load them. The running site is unchanged.'
