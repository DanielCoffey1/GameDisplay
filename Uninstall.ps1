$ErrorActionPreference="Stop"
$dir=Join-Path $env:LOCALAPPDATA GameDisplay
$exe=Join-Path $dir GameDisplay.exe
$app=Get-Process GameDisplay -ErrorAction SilentlyContinue | Where-Object Path -eq $exe
if($app){
 New-Item -ItemType File "$dir\stop.request" -Force | Out-Null
 try {Wait-Process -Id $app.Id -Timeout 12} finally {Remove-Item -LiteralPath "$dir\stop.request" -ErrorAction SilentlyContinue}
}
$shortcut=Join-Path ([Environment]::GetFolderPath("Startup")) GameDisplay.lnk
if(Test-Path $shortcut){Remove-Item -LiteralPath $shortcut}
foreach($name in 'GameDisplay.exe','modes.txt','status.log','updates.off','candidate.cs','candidate.exe','swap.exe','previous.exe','include.txt','exclude.txt','Uninstall.ps1'){
 $path=Join-Path $dir $name
 if(Test-Path $path){Remove-Item -LiteralPath $path}
}
if((Test-Path $dir) -and !(Get-ChildItem -Force $dir)){Remove-Item -LiteralPath $dir}
Write-Output "Removed GameDisplay. The configured desktop mode remains saved."

