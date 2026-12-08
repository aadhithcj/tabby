<p align="center">
  <img src="assets/header.png" alt="Tabby — Windows Dock & Launcher" width="100%" />
</p>

# Tabby

A calm, glassy Windows dock built with .NET 10 and WPF. **Tabby** replaces the stock Windows taskbar with a slim bar along your screen edge—bringing pinned apps, live window previews, Windows-key search, quick system toggles, a mirrored system tray, and built-in widgets together in one place.

<p align="center">
  <img src="assets/showcase-dock.png" alt="Tabby dock, search launcher, battery and performance panels" width="100%" />
</p>

## Features

- **Glassy Dock & Window Management**
  - Pinned apps with grouped windows, live DWM thumbnails with hover peek, jump lists, pinned files, and per-app context menus.
  - Drag and drop a file onto a pinned icon to open it with that app, or hold **Shift** while dropping to pin the file to the app's menu.
  - Multi-monitor support with independent per-screen dock layouts, plus an edge **Show Desktop** corner button.
- **Tabby Search (`Win` Key Launcher)**
  - Press the Windows key to search installed apps, local files and folders, Windows settings, open windows, quick math, and quick commands (`>`), while keeping stock Start on `Ctrl + Win`.
  - Right-click any app result to run as administrator, open its file location, pin it, or uninstall it.
- **Quick Toggles & Live Tray Mirror**
  - Direct dock rings and a **More toggles** overflow grid for **Wi-Fi**, **Ethernet**, **Bluetooth**, **VPN**, **Volume** (with a collapsible per-app mixer), **Brightness**, **Energy saver**, **Dark mode**, **Night light**, **Do not disturb**, **Game mode**, **Mobile hotspot**, **Airplane mode**, **Screenshot**, **Lock screen**, and quick actions.
  - **System tray mirror:** Captures background notification area icons—including icons Windows keeps in overflow and apps started before Tabby—directly on the dock.
- **Built-in Widgets ("Islands")**
  - **Battery & Power:** Live charge ring with yellow Energy Saver indicator, `Silent` / `Balanced` / `Turbo` power mode switching, and Energy Saver toggle.
  - **Performance Stats:** Real-time CPU, GPU, VRAM, memory, disk, network throughput, and battery telemetry.
  - **More built-in panels:** Calendar & Notifications, Media controls, Clipboard history with **Screen OCR** text capture, Weather, Focus timer, To-do list (`Ctrl+Alt+T`), and Water reminders.

<p align="center">
  <img src="assets/panels.png" alt="Tabby Battery, Volume, More Toggles and Calendar panels" width="100%" />
</p>

- **Themes, Presets & Automation**
  - Built-in glass themes (`Yours`, `Vesper`, `Fjord`, `Canopy`, `Mirage`, `Slate`, `Camellia`, `Canyon`, `Trench`) with custom accent swatches, **Glass** / **Minimal** island styles, and searchable settings inside **Customize**.
  - **Power rules:** Automatically switch power modes per running app, on low battery, or on a schedule (with G-Helper integration when present).
  - Save presets with undo and export/restore your entire setup from a single backup file.

<p align="center">
  <img src="assets/customize.png" alt="Tabby Customize Appearance and themes" width="100%" />
</p>

- **Fullscreen-Aware & Local-Only**
  - Automatically steps behind fullscreen apps and reveals only when Tabby Search opens, closing cleanly once dismissed.
  - Runs 100% locally with all settings stored in `%LOCALAPPDATA%\Tabby\Dock\settings.json`—no telemetry, accounts, or background cloud sync.

## Requirements

- Windows 10 2004 (build 19041) or newer, x64 (Windows 11 recommended)
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (only needed for the framework-dependent build)
- .NET 10 SDK & [Inno Setup 6](https://jrsoftware.org/isinfo.php) (only to build from source)

## Install

Download either release asset from the [Releases](../../releases) page:

- **Setup installer (`*-Setup-x64.exe`):** Self-contained, per-user installer (no administrator rights required). Installs to `%LOCALAPPDATA%\Programs\Tabby`, adds a Start Menu shortcut, registers in Windows **Installed apps**, and includes an uninstaller.
- **Portable executable (`*-Portable-x64.exe`):** Standalone single-file executable—run directly with no installation.

> The native Windows taskbar is hidden while Tabby runs and automatically restored by a watchdog process when Tabby exits.

## Build from Source

```powershell
# Debug build
.\build.ps1
```

### Build the self-contained installer

```powershell
.\install.ps1 -SelfContained -BuildInstallerOnly   # portable release installer (dist\TabbySetup.exe)
.\install.ps1 -BuildInstallerOnly                  # framework-dependent installer
.\install.ps1 -SelfContained                       # build, install and launch
```

### Publish a standalone executable

```powershell
.\publish.ps1                 # framework-dependent single file (dist\Tabby.Dock.exe)
.\publish.ps1 -SelfContained  # self-contained single file
```

## CLI Arguments

| Argument | Effect |
|---|---|
| `--quit` | Quit the running dock |
| `--reload` | Restart the dock |
| `--welcome` | Show the welcome flow |
| `--tour` | Show the 4-step feature tour |
| `--whats-new` | Show release notes |
| `--look <name>` | Apply a look without starting |
| `--pin <path...>` | Pin one or more apps to the dock |

## Where Things Live

| What | Path |
|---|---|
| Settings | `%LOCALAPPDATA%\Tabby\Dock\settings.json` |
| Settings backup | `%LOCALAPPDATA%\Tabby\Dock\settings.json.bak` |
| Error log | `%LOCALAPPDATA%\Tabby\Dock\errors.log` |
| Registry (exe location) | `HKCU\Software\Tabby\Dock` |
| Notification identity | `HKCU\Software\Classes\AppUserModelId\Tabby.Dock` |
| Single instance | Mutex `Tabby.Dock.SingleInstance` |
| Startup entry | `Tabby Dock` (Run key or scheduled task) |

## Source Layout

```text
tabby/
  Tabby.slnx
  build.ps1
  publish.ps1
  install.ps1
  assets/                  # README banner & screenshots
  installer/
    Tabby.iss              # Inno Setup script
  src/
    Tabby.Dock.csproj
    app.manifest
    app.ico
    theme.xaml
    Tabby/Dock/*.cs        # application code
    Properties/AssemblyInfo.cs
```
