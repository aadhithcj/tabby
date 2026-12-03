# Tabby

Tabby is an independent Windows dock: a slim, glassy bar along the screen edge that gives
you your pinned apps, a launcher, quick settings and a set of built-in widgets in one place.

## Features

- **Pinned dock** — app icons that group their windows, with jump lists, pinned files and
  per-app context menus. Explorer windows group under the pinned Explorer icon.
- **Drag and drop** — drop a file onto a pinned icon to open it with that app.
  Hold **Shift** while dropping to pin the file to that app's menu instead.
- **Volume flyout** — master volume, mute, output device, and a collapsible **App mixer**
  with a volume slider and mute per running app.
- **Toggles** — quick access to the Windows toggles you use most, with an overflow menu
  for the rest.
- **Widgets** — calendar and notifications, battery, clipboard history, weather, water,
  focus timer, to-do list, tray apps and updates, all in glass panels.
- **Launcher and customization** — app search, themes and looks, and a settings panel
  for pinning apps, widgets, rules and toggles.
- **Tray mirror** — background apps from the Windows notification area, including icons
  that Windows keeps in its overflow.

## Requirements

- Windows 10 2004 (build 19041) or newer, x64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) for the
  framework-dependent build
- .NET 10 SDK to build from source

## Install

Download the latest **`TabbySetup.exe`** from the Releases page and run it.

The installer is per-user and does not require administrator rights. It installs to
`%LOCALAPPDATA%\Programs\Tabby`, adds a Start Menu shortcut, registers Tabby in Windows
**Installed apps** / **Programs and Features**, and includes a proper uninstaller.

Two installer variants can be published:

| Variant | Runtime included | Notes |
|---|---|---|
| Framework-dependent | No | Smaller download; requires the .NET 10 Desktop Runtime |
| Self-contained | Yes | Works on a clean machine; larger download |

If you are publishing a release for other people, use the self-contained installer so
they can install with the setup exe alone.

## Build

```powershell
.\build.ps1
```

or directly:

```powershell
dotnet build .\Tabby.slnx -c Debug
```

The per-user SDK installed for this project lives at
`%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`; the scripts use it automatically.

## Build the installer

```powershell
.\install.ps1 -SelfContained -BuildInstallerOnly   # portable release installer
.\install.ps1 -BuildInstallerOnly                  # framework-dependent installer
.\install.ps1 -SelfContained                       # build, install and launch
```

The setup exe is written to `dist\TabbySetup.exe`.

## Publish (standalone / portable)

```powershell
.\publish.ps1                 # framework-dependent single file
.\publish.ps1 -SelfContained  # standalone single file
```

Output goes to `dist\Tabby.Dock.exe`.

## Run

```powershell
.\dist\Tabby.Dock.exe
```

Useful arguments:

| Argument | Effect |
|---|---|
| `--quit` | Quit the running dock |
| `--reload` | Restart the dock |
| `--welcome` | Show the welcome tour |
| `--tour` | Show the feature tour |
| `--whats-new` | Show release notes |
| `--look <name>` | Apply a look without starting |

## Where things live

| What | Path |
|---|---|
| Settings | `%LOCALAPPDATA%\Tabby\Dock\settings.json` |
| Settings backup | `%LOCALAPPDATA%\Tabby\Dock\settings.json.bak` |
| Error log | `%LOCALAPPDATA%\Tabby\Dock\errors.log` |
| Registry (exe location) | `HKCU\Software\Tabby\Dock` |
| Notification identity | `HKCU\Software\Classes\AppUserModelId\Tabby.Dock` |
| Single instance | mutex `Tabby.Dock.SingleInstance` |
| Startup entry | `Tabby Dock` (Run key or scheduled task) |

## Notes

- First run does **not** enable start-with-Windows.
- The updater is inert: there is no `tabby-update.json` source, so it never offers or
  installs anything.
- Folder links open in Windows Explorer.
- The app is x64 only.

## Source layout

```
tabby/
  Tabby.slnx
  build.ps1
  publish.ps1
  install.ps1
  installer/
    Tabby.iss
  src/
    Tabby.Dock.csproj
    app.manifest
    app.ico
    theme.xaml
    Tabby/Dock/*.cs        # application code
    Properties/AssemblyInfo.cs
```
