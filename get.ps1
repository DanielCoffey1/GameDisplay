& {
    $ErrorActionPreference = 'Stop'
    $version = '23efef8a6a17f6d12d54a5440756033e54c019c7'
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

