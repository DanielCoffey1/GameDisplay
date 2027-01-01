param([int]$Width=3840,[int]$DesktopHeight=2160,[int]$GameHeight=1600,[int]$Hz=0,[switch]$Resume)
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
   if ($Resume) {
     # Allow the driver to finish initializing at sign-in.
     foreach ($delay in 3,5,8) {
       Start-Sleep -Seconds $delay
       $p=Start-Process $test probe -WindowStyle Hidden -Wait -PassThru
       if ($p.ExitCode -eq 0) {break}
     }
   }
 }
 if ($p.ExitCode -ne 0) {
   $failure=Get-Content "$temp\status.log" -Tail 1
   $reason="Display test failed for $($Width)x$DesktopHeight and $($Width)x$GameHeight at $rates Hz. $failure"
   if ($Resume) {throw "$reason Automatic setup stopped. Check NVIDIA GPU scaling and supported modes."}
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
   if ((Read-Host 'Type YES to add the mode, then restart Windows for automatic installation at sign-in') -ne 'YES') {throw 'Setup cancelled. No display settings changed.'}
   $command="try { & { $setup } -Apply } catch { Write-Error $_; exit 1 }"
   $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
   # get.ps1 removes the downloaded archive on exit. Keep a private offline copy.
   $stage=Join-Path $dir ("Setup-"+[guid]::NewGuid())
   $runOnce='HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce'
   $launch='"'+$PSHOME+'\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "'+$stage+'\Resume.ps1" '+$rates
   if ($launch.Length -gt 260) {throw 'Setup path is too long for Windows RunOnce.'}
   New-Item -ItemType Directory -Path $stage -Force | Out-Null
   $registered=$false
   try {
     foreach ($file in 'Install.ps1','GameDisplay.cs','Uninstall.ps1') {
       Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $stage
     }
     @'
param([int]$Rate)
$ErrorActionPreference='Stop'
$log=Join-Path (Split-Path -Parent $PSScriptRoot) 'setup.log'
try {
  "Resuming installation at $(Get-Date)" | Set-Content -LiteralPath $log
  $result=& "$PSScriptRoot\Install.ps1" -Resume -Hz $Rate
  $result | Add-Content -LiteralPath $log
  Write-Host $result
} catch {
  $message="GameDisplay installation failed: $_"
  Write-Host $message
  $message | Add-Content -LiteralPath $log
  Read-Host "Details in $log. Press Enter to close"
  exit 1
} finally {
  foreach ($file in 'Install.ps1','GameDisplay.cs','Uninstall.ps1','Resume.ps1') {
    Remove-Item -LiteralPath (Join-Path $PSScriptRoot $file) -ErrorAction SilentlyContinue
  }
  [IO.Directory]::Delete($PSScriptRoot)
}
'@ | Set-Content -LiteralPath "$stage\Resume.ps1" -Encoding ASCII
     if (!(Test-Path $runOnce)) {New-Item -Path $runOnce | Out-Null}
     $admin=Start-Process "$PSHOME\powershell.exe" -Verb RunAs -ArgumentList "-NoProfile -EncodedCommand $encoded" -Wait -PassThru
     if ($admin.ExitCode) {throw 'NVIDIA setup failed. Check NV_Modes and its backup before retrying.'}
     New-ItemProperty -Path $runOnce -Name GameDisplaySetup -PropertyType String -Value $launch -Force | Out-Null
     $registered=$true
   } finally {
     if (!$registered) {
       foreach ($file in 'Install.ps1','GameDisplay.cs','Uninstall.ps1','Resume.ps1') {
         Remove-Item -LiteralPath (Join-Path $stage $file) -ErrorAction SilentlyContinue
       }
       [IO.Directory]::Delete($stage)
     }
   }
   Write-Host 'Scaled resolution registered. Restart Windows and sign back into this account. GameDisplay setup will finish automatically.'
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

