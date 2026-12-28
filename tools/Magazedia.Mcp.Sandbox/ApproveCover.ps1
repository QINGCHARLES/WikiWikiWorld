# Run locally with PowerShell 7 after placing the JPEG in the sandbox inbox.
param(
    [Parameter(Mandatory)][string]$FileName,
    [Parameter(Mandatory)][string]$Title
)
$ErrorActionPreference = 'Stop'
$Folder = 'D:\Temp\MagazediaUploads'
if ($FileName -cnotmatch '\A[A-Za-z0-9_-]{1,100}\.jpg\z' -or
    [string]::IsNullOrWhiteSpace($Title) -or $Title.Length -gt 120) {
    throw 'Use a simple .jpg name and a title of 1–120 characters.'
}
$Image = Get-Item -LiteralPath (Join-Path $Folder $FileName)
$Grant = "$($Image.FullName).upload.json"
if ((Get-Item -LiteralPath $Folder).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
    $Image.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or $Image.Length -gt 1MB) {
    throw 'Use a regular JPEG up to 1 MiB in the sandbox inbox.'
}
$Data = @{
    Title = $Title
    FileName = $FileName
    Sha256 = (Get-FileHash -LiteralPath $Image.FullName).Hash
    Code = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16))
    ExpiresUtc = [DateTimeOffset]::UtcNow.AddHours(24)
}
$Data | ConvertTo-Json | Out-File -LiteralPath $Grant -Encoding utf8NoBOM -NoClobber
