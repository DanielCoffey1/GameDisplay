& {
    $ErrorActionPreference = 'Stop'
    $head = Invoke-RestMethod "https://api.github.com/repos/DanielCoffey1/GameDisplay/commits/main?cache=$([guid]::NewGuid())" -Headers @{'Cache-Control'='no-cache'} -UseBasicParsing
    $version = $head.sha
    if ($version -isnot [string] -or $version -cnotmatch '^[0-9a-f]{40}$') { throw 'Could not resolve the latest GameDisplay commit.' }
    Write-Host "GameDisplay setup from latest main ($version)"
    $dir = Join-Path $env:LOCALAPPDATA GameDisplay
    if (Get-Process GameDisplay -ErrorAction SilentlyContinue | Where-Object Path -eq "$dir\GameDisplay.exe") {
        Write-Output 'GameDisplay is already running. Exit from the tray before reinstalling.'
        return
    }
    $tmp = Join-Path $env:TEMP ("GameDisplay-" + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $tmp | Out-Null
    try {
        Invoke-WebRequest "https://github.com/DanielCoffey1/GameDisplay/archive/$version.zip" -UseBasicParsing -OutFile "$tmp\app.zip"
        Expand-Archive "$tmp\app.zip" -DestinationPath $tmp
        powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$tmp\GameDisplay-$version\Install.ps1"
        if ($LASTEXITCODE) { throw 'GameDisplay installation failed.' }
    } finally {
        Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
    }
}

