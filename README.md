# Tabby

A personal Windows taskbar/dock: glassy panels, pinned apps, a launcher, widgets and a
theme system, all in one slim bar along the screen edge.

This is a private build. Do not redistribute it.

## Requirements

- Windows 10 2004 (build 19041) or newer, x64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) for the
  framework-dependent build (already installed on this machine)
- .NET 10 SDK to build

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

## Install as Windows software

```powershell
.\install.ps1                 # builds, compiles dist\TabbySetup.exe, installs, and launches
.\install.ps1 -SelfContained  # bundle the .NET runtime in the installer
```

Installs to `%LOCALAPPDATA%\Programs\Tabby`, creates a Start Menu shortcut, and registers **Tabby** in Windows **Installed apps** / **Programs and Features** with a proper uninstaller (`unins000.exe`).

## Publish (standalone / portable)

```powershell
.\publish.ps1                 # framework-dependent single file (~27 MB)
.\publish.ps1 -SelfContained  # standalone single file (~200 MB)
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
