<p align="center">
  <img src="logo_preview.png" alt="Crosshair Overlay logo" width="520">
</p>

# Crosshair Overlay

A free, lightweight, customizable **external desktop crosshair overlay** for Windows. Built for anyone who wants a clean on-screen crosshair outside of their apps and full freedom to design, adjust, and save custom crosshairs directly inside the app.

**[⬇ Download the latest version](https://github.com/Dobyzzz/crosshair-overlay/releases/latest)** (file: `CrosshairOverlay-Setup.exe`)

## Features

- **Freely Customizable Editor**: fine-tune every pixel directly inside the app — inner lines, outer lines, center dot (square or round), circle ring, outline, custom hex colors, rainbow RGB mode, rotation, T-style, split vertical lengths, and exact X/Y screen offset
- **Curated Preset Library (98 crosshairs)**: pick instantly from **Featured**, **Pro Roster**, **Originals** (exclusive designs crafted for this app), **Aim Styles**, and **Fun & Meme**
- **Saved Collection**: save your own custom designs and favorite presets with a heart so you can switch between them anytime
- **Live Pixel-Grid Preview**: inspect your crosshair at 1×–10× zoom against Dark, Light, or Wall backdrops with center alignment markers
- **Pixel-Exact Centering**: renders a crisp, click-through transparent overlay locked to the exact center of your chosen monitor
- **Click-to-Bind Hotkeys**: press any key directly in Settings to rebind show/hide crosshair (`F8`) and open/hide window (`F9`)
- **Studio Light & Dark Themes**: one-click Light / Dark switch in the sidebar with custom colorful vector icons
- **Lightweight & Tray-Friendly**: optional Start with Windows, runs quietly in the system tray, and supports one-click in-app updates from GitHub Releases

## Install

1. Download `CrosshairOverlay-Setup.exe` from [Releases](https://github.com/Dobyzzz/crosshair-overlay/releases/latest) and run it.
2. If Windows shows **"Windows protected your PC"**, click **More info → Run anyway**. This appears because the file is not signed with a paid code-signing certificate.
3. For fullscreen apps, use **Borderless** or **Windowed Fullscreen** display mode so the external overlay stays visible on top.

Works on Windows 10 and 11. No admin rights needed. Uninstall any time from **Settings → Apps → Installed apps**.

## Privacy & Safety

- The app **only draws a transparent click-through overlay window on top of Windows**.
- It does **not** read, scan, hook, or modify any other application's files, processes, or memory.
- The only network request is a read-only check of this repository's latest GitHub Release to show the **Update** button when a newer version is available. No personal data is collected or sent.
- All settings and saved crosshairs are stored locally on your PC in `%APPDATA%\CrosshairOverlay`.
- The complete source code is right here in this repository so anyone can inspect and build it themselves.

### Verify your download

Each release lists the SHA-256 of `CrosshairOverlay-Setup.exe` (GitHub shows it next to the file). To verify your copy, open PowerShell in the download folder and run:

```powershell
Get-FileHash .\CrosshairOverlay-Setup.exe -Algorithm SHA256
```

The value must match the one on the release page. You can also upload the file to [VirusTotal](https://www.virustotal.com) for a second opinion.

| Version | SHA-256 of `CrosshairOverlay-Setup.exe` |
|---|---|
| 1.0.0 | `70ac7cc64c03855286604cc36c23fe293ca6bfe9a753f3d17809f05ceb1d87cd` |

## Build it yourself

You only need Windows; the C# compiler from .NET Framework 4 is already part of Windows.

```powershell
git clone https://github.com/Dobyzzz/crosshair-overlay.git
cd crosshair-overlay
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This creates `CrosshairOverlay.exe` (the app), `dist\CrosshairOverlay-Setup.exe`, and `dist\v<version>\CrosshairOverlay-Setup.exe` (the installer).

| File | What it does |
|---|---|
| `CrosshairOverlay.cs` | Crosshair settings, profile parser, pixel-exact renderer, and click-through overlay window |
| `MainForm.cs` | Main window: Library, Saved, Editor, Settings, tray icon, and global hotkeys |
| `Controls.cs`, `Grid.cs` | Custom Light/Dark UI controls, click-to-bind hotkey recorder, and virtualized card grid |
| `Logo.cs`, `Icons.cs`, `IconBuilder.cs` | Vector app logo, colorful vector UI icons, and `.ico` generator |
| `Updater.cs` | Checks GitHub Releases for a newer version |
| `Setup.cs` | Per-user installer and uninstaller |
| `AppInfo.cs` | App name, version, update source, and startup registry helper |
| `presets.tsv` | Built-in preset list |
| `build.ps1`, `release.ps1` | Build and release scripts |
