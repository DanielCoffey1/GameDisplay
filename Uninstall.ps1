param([switch]$Register)
$ErrorActionPreference="Stop"
$dir=Join-Path $env:LOCALAPPDATA GameDisplay
$exe=Join-Path $dir GameDisplay.exe
$entry='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GameDisplay'
if ($Register) {
 if (!(Test-Path -LiteralPath $exe)) {throw 'GameDisplay.exe is missing.'}
 $values=@{
   DisplayName='GameDisplay'
   DisplayIcon='"'+$exe+'",0'
   InstallLocation=$dir
   URLInfoAbout='https://github.com/DanielCoffey1/GameDisplay'
   UninstallString='"'+$env:SystemRoot+'\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "'+$PSCommandPath+'"'
 }
 if (!(Test-Path -LiteralPath $entry)) {New-Item -Path $entry -Force | Out-Null}
 foreach ($item in $values.GetEnumerator()) {
   New-ItemProperty -LiteralPath $entry -Name $item.Key -Value $item.Value -PropertyType String -Force | Out-Null
 }
 foreach ($name in 'NoModify','NoRepair') {
   New-ItemProperty -LiteralPath $entry -Name $name -Value 1 -PropertyType DWord -Force | Out-Null
 }
 return
}
$app=Get-Process GameDisplay -ErrorAction SilentlyContinue | Where-Object Path -eq $exe
if($app){
 New-Item -ItemType File "$dir\stop.request" -Force | Out-Null
 try {Wait-Process -Id $app.Id -Timeout 12} finally {Remove-Item -LiteralPath "$dir\stop.request" -ErrorAction SilentlyContinue}
}
$shortcut=Join-Path ([Environment]::GetFolderPath("Startup")) GameDisplay.lnk
if(Test-Path $shortcut){Remove-Item -LiteralPath $shortcut}
foreach($name in 'GameDisplay.exe','modes.txt','status.log','setup.log','updates.off','borderless.off','methods.txt','candidate.cs','candidate.exe','swap.exe','previous.exe','include.txt','exclude.txt','Uninstall.ps1'){
 $path=Join-Path $dir $name
 if(Test-Path $path){Remove-Item -LiteralPath $path}
}
if(Test-Path -LiteralPath $entry){Remove-Item -LiteralPath $entry}
if((Test-Path $dir) -and !(Get-ChildItem -Force $dir)){Remove-Item -LiteralPath $dir}
Write-Output "Removed GameDisplay. The configured desktop mode remains saved."

