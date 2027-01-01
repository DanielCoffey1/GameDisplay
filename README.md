# GameDisplay

Windows tray utility that switches a single display to ultrawide while a detected game runs. It saves the desktop mode in Windows and applies the gaming mode temporarily. Display switching works offline. Automatic updates use GitHub.

## One-command setup from GitHub

Run in PowerShell as your normal user. Review [get.ps1](get.ps1) first. Setup queries GitHub for the current main commit on each run, prints its ID and downloads that exact archive. If the lookup fails, setup stops. Exit an existing copy from the tray before reinstalling.

```powershell
irm https://raw.githubusercontent.com/DanielCoffey1/GameDisplay/main/get.ps1 | iex
```

The tray monitor is blue on the desktop, green while gaming and amber when paused.

## Automatic updates

GameDisplay checks GitHub about ten seconds after launch and every four hours while running. Checks and restarts wait for desktop mode if a game is detected or switching is paused. Offline checks can fail without interrupting display switching.

Right-click the tray icon to use **Check for updates** or toggle **Automatic updates**. The toggle persists across restarts. Update activity is recorded in %LOCALAPPDATA%\GameDisplay\status.log.

Updates trust GameDisplay.cs on the main branch of DanielCoffey1/GameDisplay. Anyone who can change that file on main can run code under your Windows account. Builds are downloaded as source over HTTPS and compiled locally without independent signature verification. Protect write access to main. Disable automatic updates if you prefer manual review.

The app compares its embedded source with GitHub, tests both display modes with the new build, and restarts when ready. It attempts to restore the previous executable if the new one fails to start or exits within five seconds. Display settings and game rules stay in place. Changes to documentation and setup scripts alone do not trigger updates.

## Local install

On 64-bit Windows 10 or 11 with .NET Framework 4.x, download and extract this repository. Open PowerShell in the folder containing Install.ps1 and run as your normal Windows user.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Install.ps1
```

The default desktop is 3840 x 2160 and gaming is 3840 x 1600. Both use the current integer refresh rate. Both modes must pass a Windows test on one active display before the tray app installs.

If 3840x1600 is missing on a single NVIDIA display running at 3840x2160, setup can offer to add a GPU-scaled resolution. Save your work and close GPU apps. Type YES and approve elevation to restart only the active NVIDIA adapter. The screen may go black briefly. If the resolution is already registered, setup keeps the existing mode list and backup. Installation continues immediately if Windows accepts both modes. Type LATER to skip the adapter restart. If you choose LATER or the test still fails, restart Windows manually and sign back into the same account. In that case setup stages a local copy and uses the current user’s Windows RunOnce entry (GameDisplaySetup) to finish automatically at next sign-in. It rechecks both modes at the original refresh rate and removes the staged files. If the driver still rejects the mode, setup stops without scheduling another restart. Check `%LOCALAPPDATA%\GameDisplay\setup.log` for details. For black bars choose aspect ratio scaling on the GPU. The driver may still reject the requested rate.

This optional change uses the driver-specific NV_Modes registry list and affects all users of that adapter. Only a recognized list format is supported. Driver updates may reset it. Uninstalling the tray app leaves it in place. To undo it, open Registry Editor at the adapter key printed during setup (HKLM means HKEY_LOCAL_MACHINE). If the driver list has otherwise stayed unchanged, copy the contents of GameDisplay_NV_Modes_Backup into NV_Modes, verify the restored value, delete the backup value and restart. Avoid restoring an old list over newer driver changes.

 To choose different supported modes, for example:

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

## Automatic borderless

The tray option **Automatic borderless** starts enabled. GameDisplay checks closed games at startup in the default Steam library and your included paths. It also checks detected games when they exit. Excluded paths are skipped. If a game creates settings on first launch, close and reopen it to use the new mode.

- Call of Duty HQ uses the display mode and preference in recognized s.*.cod*.txt files.
- Dead Space (2023) on Steam uses the existing GstRender.FullscreenMode entry in Documents\Dead Space (2023)\settings\steam\ProfileOptions_profile. GameDisplay skips resizing its temporary startup window.
- Unity games with app.info and the standard Screenmanager fullscreen mode use FullScreenWindow.
- Unreal Shipping executables with matching project names use Windowed Fullscreen in existing Windows or WindowsNoEditor GameUserSettings.ini files.

These edits persist. Turning the option off stops future changes. To undo them, disable the option and select the desired mode in the game. The first changed text file is backed up alongside it with a .GameDisplay.bak suffix. Unity's original number is saved as GameDisplayOriginalMode in the same per-game registry key.

For focused games with a resizable title bar, GameDisplay also removes the frame and fits the main window to the gaming resolution. Pause, disable the option or exit to restore the frame. This cannot take a game out of true exclusive fullscreen. Games with custom settings, cloud overrides or protected windows may still require choosing borderless or windowed mode manually.

## Detection and limitations

The utility checks once per second for common game and emulator process names, included paths, and foreground apps in common game folders or with engine files. It keeps the gaming mode through Alt+Tab and restores the desktop after the last tracked process exits and three empty checks. It can miss short-lived windows, protected games and unusual installs, or mistake other software for games. Try the shortcuts above. Local status.log records detected process names and display changes. Keep that log and personal rules out of your repository.

Use borderless fullscreen for games that follow the desktop. Exclusive fullscreen can override resolution. Some games read the desktop only at launch and may require manual in-game settings. For black bars, use aspect-ratio scaling on the GPU or monitor. The tray app leaves scaling settings unchanged. A short blank screen during mode changes is normal.

## Remove

Open **Settings > Apps > Installed apps**, find **GameDisplay**, and choose **Uninstall**. This removes the app for your Windows account and leaves NVIDIA scaled resolutions intact. You can also use PowerShell.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\GameDisplay\Uninstall.ps1"
```

Removal clears local rules, logs and startup shortcut. The configured desktop resolution remains saved. You can change it in Windows Display settings.

