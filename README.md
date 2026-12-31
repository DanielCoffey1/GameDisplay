# GameDisplay

Windows tray utility that switches a single display to ultrawide while a detected game runs. It saves the desktop mode in Windows and applies the gaming mode temporarily. No launcher integration, account, or network connection required.

## One-command setup from GitHub

Run in PowerShell as your normal user. This downloads and runs the current main branch from DanielCoffey1/GameDisplay. Review the source first. Exit an existing copy from the tray before updating.

```powershell
$d=Join-Path $env:TEMP ([guid]::NewGuid()); New-Item -ItemType Directory $d -ErrorAction Stop | Out-Null; Invoke-WebRequest https://github.com/DanielCoffey1/GameDisplay/archive/refs/heads/main.zip -UseBasicParsing -OutFile "$d\app.zip" -ErrorAction Stop; Expand-Archive "$d\app.zip" $d -ErrorAction Stop; powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$d\GameDisplay-main\Install.ps1"
```

The tray monitor is blue on the desktop, green while gaming and amber when paused.

## Local install

On 64-bit Windows 10 or 11 with .NET Framework 4.x, download and extract this repository. Open PowerShell in the folder containing Install.ps1 and run as your normal Windows user.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Install.ps1
```

The default desktop is 3840 x 2160 and gaming is 3840 x 1600. Both use the current integer refresh rate. Windows must already offer both modes on one active display. The installer checks them before applying changes. To choose different supported modes, for example:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Install.ps1 -Width 2560 -DesktopHeight 1440 -GameHeight 1080 -Hz 144
```

The installer compiles GameDisplay.cs locally, starts the app in %LOCALAPPDATA%\GameDisplay and adds GameDisplay.lnk to your personal Startup folder. For updates, exit from the tray before rerunning the installer.

## Controls

| Shortcut | Action |
| --- | --- |
| Ctrl+Alt+F10 | Pause at desktop resolution or resume automatic detection |
| Ctrl+Alt+F11 | Always include the focused executable and resume detection |
| Ctrl+Alt+F12 | Exclude the focused executable and resume detection |

Right-click the tray icon to pause or exit. Rules use absolute executable paths. The latest shortcut replaces the previous rule for that path. Avoid including a shared host like javaw.exe unless you want every app using that executable to trigger switching.

## Detection and limitations

The utility checks once per second for common game and emulator process names, included paths, and foreground apps in common game folders or with engine files. It keeps the gaming mode through Alt+Tab and restores the desktop after the last tracked process exits and three empty checks. It can miss short-lived windows, protected games and unusual installs, or mistake other software for games. Try the shortcuts above. Local status.log records detected process names and display changes. Keep that log and personal rules out of your repository.

Use borderless fullscreen for games that follow the desktop. Exclusive fullscreen can override resolution. Some games read the desktop only at launch and may require manual in-game settings. For black bars, use aspect-ratio scaling on the GPU or monitor. The app does not change scaling or create custom modes. A short blank screen during mode changes is normal.

## Remove

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\GameDisplay\Uninstall.ps1"
```

Removal clears local rules, logs and startup shortcut. The configured desktop resolution remains saved. You can change it in Windows Display settings.

