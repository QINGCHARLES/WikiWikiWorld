#requires -Version 7.4

<#
.SYNOPSIS
Saves one Arrow 2.5 vectorization of a prepared masthead crop for local review.
.EXAMPLE
pwsh -File scripts/vectorize-logo-with-quiver.ps1 -InputPng .local/masthead.png
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory)]
	[string] $InputPng
)

$ErrorActionPreference = 'Stop'
$Model = 'arrow-2.5'
$MaxInputBytes = 12582912
$MaxOutputTokens = 12000
$TimeoutSeconds = 130
$LocalDirectory = Join-Path (Split-Path -Parent $PSScriptRoot) '.local'

if (-not (Test-Path -LiteralPath $InputPng -PathType Leaf)) {
	throw 'Provide the path to a prepared masthead PNG.'
}
$Crop = Get-Item -LiteralPath $InputPng
if ($Crop.Extension -ine '.png' -or $Crop.Length -lt 8 -or $Crop.Length -gt $MaxInputBytes) {
	throw 'The crop must be a PNG no larger than 12 MiB.'
}
$CropBytes = [System.IO.File]::ReadAllBytes($Crop.FullName)
if ($CropBytes.Length -lt 8 -or $CropBytes.Length -gt $MaxInputBytes -or
	[Convert]::ToHexString($CropBytes, 0, 8) -cne '89504E470D0A1A0A') {
	throw 'The crop must be a PNG no larger than 12 MiB.'
}

# Arrow draws everything it is given. A colour crop with a photo, cover lines or paper texture is redrawn in
# full and can run out of output tokens before the letters are done (Rolling Stone, 4 December 2026), so
# accept only a black-on-white mask such as the arrow-input.png that scripts/trace_masthead.py writes.
$MaxSaturation = [double] (& magick $Crop.FullName -colorspace HSL -channel G -separate +channel -format '%[fx:maxima]' info:)
$GrayLevels = [double] (& magick $Crop.FullName -colorspace Gray '(' +clone -threshold 50% ')' -compose difference -composite -format '%[fx:mean]' info:)
if ($LASTEXITCODE -ne 0) {
	throw 'ImageMagick could not read the crop.'
}
if ($MaxSaturation -gt 0.1 -or $GrayLevels -gt 0.02) {
	throw 'The crop must be black ink on white with nothing else in it. Make it with scripts/trace_masthead.py and send its arrow-input.png.'
}

$CropSha256 = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($CropBytes)).ToLowerInvariant()
$ResultDirectory = Join-Path $LocalDirectory 'quiver-logos' $Model $CropSha256
$null = [System.IO.Directory]::CreateDirectory($ResultDirectory)
$RunPath = Join-Path $ResultDirectory 'run.json'
$SvgPath = Join-Path $ResultDirectory 'raw.svg'

# Hold the lock through the API call and cache write so a second invocation cannot pay for the same crop.
try {
	$RunLock = [System.IO.File]::Open((Join-Path $ResultDirectory 'request.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
} catch [System.IO.IOException] {
	throw "Cannot lock the local result directory. If a request for this crop is running, wait for it to finish. $ResultDirectory"
}

try {
	$Reused = [System.IO.File]::Exists($RunPath)
	if ($Reused) {
		$Run = Get-Content -LiteralPath $RunPath -Raw | ConvertFrom-Json
		if ($Run.model -cne $Model -or $Run.input_sha256 -cne $CropSha256 -or
			$Run.svg -isnot [string] -or [string]::IsNullOrWhiteSpace($Run.svg)) {
			throw "The saved Quiver result is incomplete. Review $RunPath before running another paid request."
		}
	} else {
		if ([System.IO.File]::Exists($SvgPath)) {
			throw "A raw SVG exists without its usage record. Review $ResultDirectory before running another paid request."
		}
		$KeyPath = Join-Path $LocalDirectory 'quiver-api-key.txt'
		if (-not (Test-Path -LiteralPath $KeyPath -PathType Leaf)) {
			throw "Save a Quiver live API key in $KeyPath."
		}
		$Key = [System.IO.File]::ReadAllText($KeyPath).Trim()
		if (-not $Key.StartsWith('sk_live_', [StringComparison]::Ordinal)) {
			throw "Save a Quiver live API key with Arrow 2.5 access in $KeyPath."
		}
		$Token = ConvertTo-SecureString $Key -AsPlainText -Force
		Remove-Variable Key
		$TraceId = [Guid]::NewGuid().ToString('N')
		try {
			$Body = @{
				model = $Model
				image = @{ base64 = [Convert]::ToBase64String($CropBytes) }
				auto_crop = $false
				stream = $false
				max_output_tokens = $MaxOutputTokens
			} | ConvertTo-Json -Depth 4 -Compress

			try {
				$Response = Invoke-RestMethod -Method Post -Uri 'https://api.quiver.ai/v1/svgs/vectorizations' `
					-Authentication Bearer -Token $Token -ContentType 'application/json' -Body $Body `
					-Headers @{ 'x-trace-id' = $TraceId } -ResponseHeadersVariable ResponseHeaders `
					-MaximumRedirection 0 -MaximumRetryCount 0 `
					-ConnectionTimeoutSeconds $TimeoutSeconds -OperationTimeoutSeconds $TimeoutSeconds
			} catch {
				$Status = $_.Exception.Response.StatusCode
				$Failure = if ($null -ne $Status) { "returned HTTP $([int] $Status)" } else { 'did not return a response' }
				throw "Quiver $Failure for request $TraceId. Check Quiver Usage before deciding whether to retry."
			}

			if ($ResponseHeaders['x-quiver-environment'] -contains 'test' -or $Response.data.Count -ne 1 -or
				$Response.data[0].svg -isnot [string] -or [string]::IsNullOrWhiteSpace($Response.data[0].svg)) {
				throw "Quiver returned an unexpected result for request $TraceId. Check Quiver Usage before deciding whether to retry."
			}
			$Run = [pscustomobject] @{
				model = $Model
				input_sha256 = $CropSha256
				trace_id = $TraceId
				recorded_utc = [DateTimeOffset]::UtcNow.ToString('O')
				usage = $Response.usage
				svg = $Response.data[0].svg
			}
			# Commit the response first so a missing SVG can be recreated without a second request.
			[System.IO.File]::WriteAllText("$RunPath.tmp", ($Run | ConvertTo-Json -Depth 8))
			[System.IO.File]::Move("$RunPath.tmp", $RunPath)
		} finally {
			$Token.Dispose()
		}
	}
	if (-not [System.IO.File]::Exists($SvgPath)) {
		[System.IO.File]::WriteAllText("$SvgPath.tmp", $Run.svg)
		[System.IO.File]::Move("$SvgPath.tmp", $SvgPath)
	} elseif ([System.IO.File]::ReadAllText($SvgPath) -cne $Run.svg) {
		throw "The raw SVG differs from the cached response. Move the edited copy out of $ResultDirectory, then run again to restore raw.svg."
	}

	[pscustomobject] @{
		SvgPath = $SvgPath
		RunPath = $RunPath
		Reused = $Reused
		Usage = $Run.usage
	}
} finally {
	$RunLock.Dispose()
}
