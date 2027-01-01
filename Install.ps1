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
 if ($p.ExitCode -ne 0) {
   $failure=Get-Content "$temp\status.log" -Tail 1
   $reason="Display test failed for $($Width)x$DesktopHeight and $($Width)x$GameHeight at $rates Hz. $failure"
   if ($Width -ne 3840 -or $DesktopHeight -ne 2160 -or $GameHeight -ne 1600 -or
       $failure -notmatch "Unavailable 3840x1600@$rates$") {throw "$reason Check that only one display is active and both modes are available."}

   # Recheck the adapter and driver format inside the elevated process.
   $setup={
     param([switch]$Apply)
     $ErrorActionPreference='Stop'
     Add-Type -AssemblyName System.Windows.Forms
     $active=@(Get-CimInstance Win32_VideoController | Where-Object CurrentHorizontalResolution)
     if ([Windows.Forms.Screen]::AllScreens.Count -ne 1 -or $active.Count -ne 1 -or
         $active[0].PNPDeviceID -notlike 'PCI\VEN_10DE&*' -or
         $active[0].CurrentHorizontalResolution -ne 3840 -or $active[0].CurrentVerticalResolution -ne 2160) {
       throw 'Automatic setup requires one active NVIDIA display running at 3840x2160.'
     }
     $id=Get-ItemPropertyValue -LiteralPath ('HKLM:\SYSTEM\CurrentControlSet\Enum\'+$active[0].PNPDeviceID) -Name Driver
     if ($id -notmatch '^\{4d36e968-e325-11ce-bfc1-08002be10318\}\\\d{4}$') {throw 'Unexpected display driver path.'}
     $path='HKLM:\SYSTEM\CurrentControlSet\Control\Class\'+$id
     $key=Get-Item -LiteralPath $path
     $old=$key.GetValue('NV_Modes')
     if ($old -isnot [string[]] -or $old.Count -ne 1 -or $old[0] -notmatch '^\{\*\}S [^;=]* 2560x1600x32,64( 3840x1600x32,64)?=1;') {
       throw 'Unrecognized NVIDIA scaled mode list. Configure the resolution manually.'
     }
     if ($old[0] -match '3840x1600') {throw 'Already listed by NVIDIA. Restart Windows, check GPU scaling and verify the refresh rate.'}
     $backup='GameDisplay_NV_Modes_Backup'
     if ($null -ne $key.GetValue($backup)) {throw 'Existing mode backup found. Review it before retrying.'}
     $new=$old[0].Replace(' 2560x1600x32,64=1;',' 2560x1600x32,64 3840x1600x32,64=1;')
     if (!$Apply) {return $path}
     New-ItemProperty -LiteralPath $path -Name $backup -PropertyType MultiString -Value $old | Out-Null
     Set-ItemProperty -LiteralPath $path -Name NV_Modes -Value ([string[]]@($new))
     if (($key.GetValue('NV_Modes') -join '|') -cne $new) {throw 'Mode write verification failed.'}
   }
   Write-Host $reason
   $driverPath=& $setup
   Write-Host "Add 3840x1600 to the NVIDIA scaled resolutions for this adapter (all users)?"
   Write-Host "Requires administrator approval. NV_Modes will be backed up as GameDisplay_NV_Modes_Backup in $driverPath"
   if ((Read-Host 'Type YES to add the mode, then restart Windows yourself') -ne 'YES') {throw 'Setup cancelled. No display settings changed.'}
   $command="try { & { $setup } -Apply } catch { Write-Error $_; exit 1 }"
   $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
   $admin=Start-Process "$PSHOME\powershell.exe" -Verb RunAs -ArgumentList "-NoProfile -EncodedCommand $encoded" -Wait -PassThru
   if ($admin.ExitCode) {throw 'NVIDIA setup failed. Check NV_Modes and its backup before retrying.'}
   Write-Host 'Scaled resolution registered. Restart Windows and rerun the same command to test both modes and finish installation.'
   return
 }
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

