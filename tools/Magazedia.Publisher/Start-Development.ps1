# Start the isolated development workflow from the checkout. Requires PowerShell 7.
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path "$PSScriptRoot/../..").Path
$Workspace = Join-Path $Root '.local/gemini-dev'
$Data = Join-Path $Workspace 'data'
$Web = Join-Path $Root 'src/WikiWikiWorld.Web'
$Publisher = Join-Path $PSScriptRoot 'bin/Release/net11.0/Magazedia.Publisher.exe'
$Tunnel = (Get-Command cloudflared.exe).Source
$WebDll = 'bin/Gemini/Release/net11.0/WikiWikiWorld.Web.dll'
foreach ($Path in @($Publisher, (Join-Path $Web $WebDll), "$Data/app.db", "$Workspace/sources")) {
    if (!(Test-Path -LiteralPath $Path)) { throw "Missing development prerequisite: $Path" }
}
if (Get-NetTCPConnection -State Listen -LocalPort 7138,5198,5199 -ErrorAction SilentlyContinue) {
    throw 'Another process is already listening on a development port. Stop the previous test first.'
}
if ($env:Publisher__Issuer) { throw 'Use the separate OAuth configuration for a registered application.' }
$Processes = @()
try {
    $WebSettings = @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        DOTNET_ENVIRONMENT = 'Development'
        ApplicationStartup__DataPath = $Data
        ConnectionStrings__DefaultConnection = "Data Source=$Data/app.db"
        ApplicationStartup__DevelopmentHttpsPort = '7138'
        ApplicationStartup__DevelopmentHttpPort = '5198'
    }
    $Processes += Start-Process -FilePath dotnet -ArgumentList $WebDll -WorkingDirectory $Web -Environment $WebSettings -WindowStyle Hidden -PassThru
    $Key = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $Processes += Start-Process -FilePath $Publisher -WorkingDirectory $Root -Environment @{Publisher__DevelopmentKey=$Key} -WindowStyle Hidden -PassThru
    $Log = Join-Path $Workspace 'tunnel.log'
    $Processes += Start-Process -FilePath $Tunnel -ArgumentList 'tunnel','--url','http://127.0.0.1:5199','--protocol','http2','--no-autoupdate' -RedirectStandardError $Log -WindowStyle Hidden -PassThru
    $Deadline = [DateTime]::UtcNow.AddSeconds(60)
    do {
        Start-Sleep -Milliseconds 500
        if ($Processes.HasExited -contains $true) { throw 'Development startup failed.' }
        if ([DateTime]::UtcNow -gt $Deadline) { throw 'Timed out waiting for the development tunnel.' }
        $Output = Get-Content -LiteralPath $Log -Raw
        $Base = [regex]::Match([string]$Output, 'https://[a-z0-9-]+\.trycloudflare\.com').Value
    } until ($Base -and $Output -match 'Registered tunnel connection')
    "$Base/$Key/mcp" | Set-Content -LiteralPath "$Workspace/Gemini-url.txt"
    Write-Output "Connection saved to $Workspace/Gemini-url.txt"
    $Processes | Select-Object Id, ProcessName
} catch {
    foreach ($Process in $Processes) {
        if (!$Process.HasExited) { Stop-Process -InputObject $Process }
    }
    throw
}
