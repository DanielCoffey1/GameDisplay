param([int]$Width=3840,[int]$DesktopHeight=2160,[int]$GameHeight=1600,[int]$Hz=0)
$ErrorActionPreference="Stop"
$dir=Join-Path $env:LOCALAPPDATA GameDisplay
$exe=Join-Path $dir GameDisplay.exe
$startup=Join-Path ([Environment]::GetFolderPath("Startup")) GameDisplay.lnk
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $compiler)) {throw "Requires Windows x64 and .NET Framework 4.x"}
if (Get-Process GameDisplay -ErrorAction SilentlyContinue | Where-Object Path -eq $exe) {throw "Exit GameDisplay from the tray before reinstalling."}
$temp=Join-Path $env:TEMP ([guid]::NewGuid().ToString())
New-Item -ItemType Directory $temp | Out-Null
try {
 $test=Join-Path $temp GameDisplay.exe
 & $compiler /nologo /target:winexe "/out:$test" "/resource:$PSScriptRoot\GameDisplay.cs,AppSource" "$PSScriptRoot\GameDisplay.cs"
 if ($LASTEXITCODE) {throw "Build failed"}
 $rates=if($Hz){$Hz}else{& {
   $p=Start-Process $test probe -WindowStyle Hidden -Wait -PassThru
   $initial=Get-Content "$temp\status.log" -First 1
   if($initial -match 'Initial \d+x\d+@(\d+)'){[int]$Matches[1]}else{throw "Cannot determine refresh rate"}
 }}
 @($Width,$DesktopHeight,$GameHeight,$rates) | Set-Content "$temp\modes.txt" -Encoding ASCII
 $p=Start-Process $test probe -WindowStyle Hidden -Wait -PassThru
 if ($p.ExitCode -ne 0) {throw "Both modes must be supported at $rates Hz with one active display. Use -Width, -DesktopHeight, -GameHeight and -Hz to select supported modes."}
 New-Item -ItemType Directory $dir -Force | Out-Null
 Copy-Item $test,$("$temp\modes.txt"),"$PSScriptRoot\Uninstall.ps1" -Destination $dir -Force
 $app=Start-Process $exe install -WindowStyle Hidden -PassThru
 Start-Sleep -Seconds 2
 if($app.HasExited){throw "Startup failed. Check $dir\status.log"}
 $link=(New-Object -ComObject WScript.Shell).CreateShortcut($startup)
 $link.TargetPath=$exe
 $link.WorkingDirectory=$dir
 $link.Save()
 Write-Output "GameDisplay started at $rates Hz. Startup shortcut installed."
} finally {
 foreach($item in 'GameDisplay.exe','modes.txt','status.log'){Remove-Item -LiteralPath (Join-Path $temp $item) -ErrorAction SilentlyContinue}
 Remove-Item -LiteralPath $temp -ErrorAction SilentlyContinue
}

