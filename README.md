<p align="center">
  <img src="logo_preview.png" alt="Crosshair Overlay logo" width="520">
</p>

# Crosshair Overlay

A free crosshair overlay for **Valorant** and FPS games on Windows. Pick from our curated library of iconic pro crosshairs, Studio Originals, Aim Styles and Fun & Meme designs — or craft your own and copy valid Valorant crosshair codes (`0;P;...`) in one click.

**[⬇ Download the latest version](https://github.com/Jinglebell050/crosshair-overlay/releases/latest)** (file: `CrosshairOverlay-Setup.exe`)

## Features

- **Curated Library**: 98 hand-picked crosshairs across **Featured**, **Pro Roster** (56 iconic VCT & Thai pros), **Originals** (16 exclusive designs), **Aim Styles** (12 playstyles), and **Fun & Meme** (14 creative crosshairs)
- **One-Click Valorant Code Copy**: copy valid `0;P;...` Valorant codes from any card, the Live Preview panel, or the Editor
- **Editor**: inner lines, outer lines, center dot, circle, outline, colors, rainbow mode, rotation
- **Saved**: keep your own designs and favorites; import Valorant (`0;P;...`) or app codes
- **Pixel-exact**: placed on the exact center of the screen with Valorant-accurate pixel rules
- **Click-to-Bind Hotkeys**: press any key directly in Settings to rebind show/hide crosshair (`F8`) and window (`F9`)
- Studio Light (white + orange) and Studio Dark (carbon + teal) themes with custom colorful vector icons
- Starts with Windows (optional), runs quietly in the tray, updates itself from GitHub Releases

## Install

1. Download `CrosshairOverlay-Setup.exe` from [Releases](https://github.com/Jinglebell050/crosshair-overlay/releases/latest) and run it.
2. If Windows shows **"Windows protected your PC"**, click **More info → Run anyway**. This appears because the file is not signed with a paid code-signing certificate.
3. In Valorant, set **Settings → Video → Display Mode** to **Windowed Fullscreen**, and turn off the in-game crosshair.

Works on Windows 10 and 11. No admin rights needed. Uninstall any time from **Settings → Apps → Installed apps**.

## Is it safe?

- The app **only draws on top of your screen**, like any overlay window. It does **not** read or change game files or game memory, and it does not inject anything into the game.
- The only internet access is a check of this repository's latest release (GitHub API), to show the **Update** button when a new version exists. Nothing about you or your PC is sent.
- Settings are stored on your PC in `%APPDATA%\CrosshairOverlay`.
- The full source code is in this repository, so anyone can read exactly what it does.

> Note: Riot Games does not officially support third-party crosshair overlays. Use it at your own risk.

### Check that your download is the real file

Each release lists the SHA-256 of `CrosshairOverlay-Setup.exe` (GitHub shows it next to the file). To check your copy, open PowerShell in the download folder and run:

```powershell
Get-FileHash .\CrosshairOverlay-Setup.exe -Algorithm SHA256
```

The value must match the one on the release page. You can also upload the file to [VirusTotal](https://www.virustotal.com) for a second opinion.

| Version | SHA-256 of `CrosshairOverlay-Setup.exe` |
|---|---|
| 1.2.2 | `067a40603131b8ce36e7a7ae691f2e8ba5f139018a891e0e2b29188177e13481` |
| 1.2.1 | `9200e77c91196195522a1897af49bd3e9906db02a56ed8a658002eb14fe69b44` |
| 1.2.0 | `6ef3ae51567ca577fd39c3581c16dbb0c18f911d2af9e3f8e1385b462599664a` |
| 1.1.0 | `e5d9655e829a8972821c50a4199ad048a3c0b2e1f0c3d470a71f91eddf69567e` |

## Build it yourself

You only need Windows; the C# compiler from .NET Framework 4 is already part of Windows.

```powershell
git clone https://github.com/Jinglebell050/crosshair-overlay.git
cd crosshair-overlay
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This creates `CrosshairOverlay.exe` (the app) and `dist\CrosshairOverlay-Setup.exe` (the installer).

| File | What it does |
|---|---|
| `CrosshairOverlay.cs` | Crosshair settings, Valorant code reader, renderer, the click-through overlay window |
| `MainForm.cs` | The app window: Library, Saved, Editor, Settings, tray and hotkeys |
| `Controls.cs`, `Grid.cs` | The custom dark UI controls and the crosshair card grid |
| `Updater.cs` | Checks this repository's latest release for a newer version |
| `Setup.cs` | Installer and uninstaller |
| `Logo.cs`, `Icons.cs`, `IconBuilder.cs` | Draws the logo and colorful vector UI icons, and builds the `.ico` file |
| `AppInfo.cs` | App name, version, update source, start-with-Windows setting |
| `presets.tsv` | The crosshair library (name, tags, Valorant code) |
| `build.ps1`, `release.ps1` | Build the app and installer / publish a release |

## Disclaimer

Valorant is a trademark of Riot Games. This project is not affiliated with or endorsed by Riot Games.
