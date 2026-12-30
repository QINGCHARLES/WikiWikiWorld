#Requires -Version 7.4
<#
.SYNOPSIS
Rebuilds and restarts the preview copy of the site on https port 7127.

.DESCRIPTION
The running site locks its own build output, so each change needs a stop, a build and a start. This does all three
for the preview copy only, then waits until it answers. The preview has its own build folder, so the usual dev server
on 7126 is never stopped. Both use the same dev database.

If another program holds the preview port, nothing is stopped or built. If the build fails, the preview stays stopped.

.PARAMETER TimeoutSeconds
How long to wait for the site to answer after starting.

.PARAMETER Serve
Used by the script itself to run the site in a separate hidden window. Not for direct use.

.EXAMPLE
pwsh -File scripts/restart-preview.ps1
#>
[CmdletBinding()]
param(
	[ValidateRange(5, 600)]
	[int]$TimeoutSeconds = 60,

	[switch]$Serve
)

$ErrorActionPreference = 'Stop'
$HttpsPort = 7127
$HttpPort = 5098
$Root = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $Root 'src' 'WikiWikiWorld.Web'
$Output = Join-Path $Root '.local' 'preview-typography'
$Exe = Join-Path $Output 'Release' 'net11.0' 'WikiWikiWorld.Web.exe'
$Log = Join-Path $Output 'server.log'
$Url = "https://en.magazedia.com.localhost:$HttpsPort/"

if ($Serve)
{
	$env:ASPNETCORE_ENVIRONMENT = 'Development'
	Set-Location -LiteralPath (Split-Path -Parent $Exe)
	& $Exe "--ApplicationStartup:DevelopmentHttpsPort=$HttpsPort" "--ApplicationStartup:DevelopmentHttpPort=$HttpPort" --contentRoot $Project *> $Log
	exit $LASTEXITCODE
}

# Only a process started from the preview's own executable may be stopped. Check every port owner before stopping any.
$Owners = @(Get-NetTCPConnection -State Listen -LocalPort $HttpsPort, $HttpPort -ErrorAction SilentlyContinue |
	Select-Object -ExpandProperty OwningProcess -Unique | ForEach-Object { Get-Process -Id $_ })
foreach ($Owner in $Owners)
{
	if ($Owner.Path -ne $Exe)
	{
		throw "Port $HttpsPort or $HttpPort is in use by $($Owner.ProcessName) (process $($Owner.Id)), which is not the preview. Nothing was stopped."
	}
}
foreach ($Owner in $Owners)
{
	Stop-Process -InputObject $Owner -Confirm:$false
	if (-not $Owner.WaitForExit(15000)) { throw "The old preview (process $($Owner.Id)) did not stop." }
	Write-Host "Stopped the old preview (process $($Owner.Id))."
}

Write-Host 'Building...'
dotnet build $Project -c Release "-p:BaseOutputPath=$($Output.Replace('\', '/'))/" --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'The build failed, so the preview is stopped. Fix the errors above and run this again.' }

# The site runs under a second copy of this script. Started directly with its output redirected, it would hold on to
# this script's own output, and "restart-preview.ps1 | ..." would never finish.
$Launcher = Start-Process pwsh -ArgumentList '-NoProfile', '-File', "`"$PSCommandPath`"", '-Serve' -WindowStyle Hidden -PassThru

$Deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
while ([DateTime]::UtcNow -lt $Deadline)
{
	if ($Launcher.HasExited) { throw "The preview stopped while starting. See $Log." }
	# The dev certificate does not cover these host names, hence --insecure.
	$Status = curl.exe --silent --insecure --max-time 10 --output NUL --write-out '%{http_code}' $Url
	if ($Status -eq '200')
	{
		$Server = Get-NetTCPConnection -State Listen -LocalPort $HttpsPort | Select-Object -First 1
		Write-Host "Preview ready: $Url (process $($Server.OwningProcess), log $Log)"
		exit 0
	}
	Start-Sleep -Milliseconds 500
}
throw "The preview did not answer within $TimeoutSeconds seconds, but may still be starting. See $Log."
