<p align="center"><img src="Simge/TrayRevive_256.png" width="96" alt="TrayRevive icon"></p>

# TrayRevive

Brings lost Windows notification area (system tray) icons back, without restarting the app when possible.

[Türkçe](README.tr.md)

When Explorer restarts or crashes, Windows broadcasts the `TaskbarCreated` message so that every program can add its tray icon again. A program that misses or ignores the message loses its icon until it is restarted. TrayRevive keeps a snapshot of the tray, notices when an icon is gone and tries to bring it back in two steps: first it sends `TaskbarCreated` straight to the program's own windows, and only if that fails, and you confirm, it restarts the program with the command line it was originally started with.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/main-dark.png">
    <img src="docs/images/main-light.png" alt="TrayRevive main window with the list of tray icons">
  </picture>
</p>
<p align="center"><img src="docs/images/snapshot.png" alt="Choosing which icons stay in the snapshot"></p>
<p align="center"><img src="docs/images/tray-menu.png" alt="TrayRevive tray menu"></p>

## Features

- **Snapshot of the tray.** For each icon: process, icon ID, executable path, full command line and, for Store apps, package identity. Before a snapshot is saved, a list shows what will be kept and what will be removed, and you tick each entry yourself.
- **Watching.** The taskbar is polled every 30 seconds. Taskbar freezes, Explorer restarts with their cause (crash, hang, an installer's Restart Manager session, Winlogon) and icons appearing or disappearing are written to a log.
- **Recovery without restarting.** After Explorer restarts, TrayRevive sends `TaskbarCreated` directly to programs whose icon is missing, including message-only windows that Explorer's broadcast never reaches.
- **Restart and start.** Right-click a program to restart or start it. "Start missing apps" starts every program from the snapshot that is not running, one at a time, and waits for total CPU usage to fall below a threshold before the next one.
- **Protected and ignored lists.** Protected programs are never closed or started; only the icon message is sent to them. Ignored programs are not watched.
- **Administrator rights.** TrayRevive runs without elevation. For a program that needs administrator rights it opens an elevated copy of itself for that single job, after a UAC prompt.
- **Other taskbars.** DisplayFusion's per-monitor taskbars and Windows' own secondary taskbars are polled for freezes as well, so the log shows which taskbar stopped responding.
- **Store apps.** MSIX apps, and their startup task or full-trust components, are started with their package identity.
- **Light and dark themes.** The tray icon has five color sets; you pick one for a light taskbar and one for a dark taskbar, and the icon follows the Windows setting. The program theme can be set to light, dark or "follow Windows": windows follow the Windows app theme and the tray menu follows the taskbar theme, like Windows' own tray menus. This works on Windows 10 as well.
- **English and Turkish.** The language follows Windows or is chosen in Settings > Appearance. Translations are gettext `.po` files in `Diller/`.

## Requirements

- Windows 10 or Windows 11, x64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

On Windows 10 the tray is read from Explorer's toolbar controls. Windows 11 22H2 and later draw the tray with XAML and have no supported way to list its icons; there TrayRevive combines the `HKCU\Control Panel\NotifyIconSettings` registry key with `Shell_NotifyIconGetRect`. This Windows 11 reader is experimental and has not been verified yet.

## Installation

1. Download `TrayRevive-vX.Y.Z-win-x64.zip` from [Releases](../../releases). Each zip has a `.sha256` file next to it; compare it with the output of `Get-FileHash TrayRevive-vX.Y.Z-win-x64.zip`.
2. Extract the zip to a folder. TrayRevive elevates its own executable when a program needs administrator rights, so a folder that only administrators can write to is the safer place.
3. Run `TrayRevive.exe`. To start it with Windows, tick "Start with Windows" in its tray menu.

### Upgrading from Tepsi Koruyucu

TrayRevive was called Tepsi Koruyucu before version 0.5.0. On its first run TrayRevive copies the settings, snapshot and log from `%LOCALAPPDATA%\TepsiKoruyucu` to `%LOCALAPPDATA%\TrayRevive` and moves the startup entry to the new name. The old folder is left in place with a note in it. If Tepsi Koruyucu is still running, TrayRevive asks you to close it first.

## Data

Everything is kept in `%LOCALAPPDATA%\TrayRevive`, never next to the executable:

| File | Contents |
|---|---|
| `anlik_goruntu.json` | the last snapshot |
| `ayarlar.json` | protected, ignored and elevated programs, timings |
| `gunluk.txt` | event log; renamed to `gunluk.1.txt` after 5 MB |
| `tani_*.txt` | diagnostic files created from the tray menu |

## Building

With the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```
dotnet build -c Release
```

or double-click `DERLE.bat`. The output is `bin\Release\net10.0-windows\TrayRevive.exe`. No NuGet packages are used. Each tag starting with `v` is built by GitHub Actions and published on the Releases page.

The details of how TrayRevive reads the tray, detects Explorer restarts and starts programs are in [docs/TEKNIK.md](docs/TEKNIK.md) (Turkish).

## Translations

The texts in the code are English. Each other language is a gettext file in `Diller/`, such as `Diller/tr.po`, built into the executable. To add a language:

1. Run `python Diller/sablon_uret.py` to refresh the template `Diller/TrayRevive.pot`.
2. Create `Diller/<code>.po` from the template (for example `de.po`) with any `.po` editor, such as [Poedit](https://poedit.net/), and translate the entries.
3. Build. The language appears in Settings > Appearance under its own name.

`sablon_uret.py` also lists, for each `.po` file, the texts that have no translation yet. Untranslated texts are shown in English.

## License

[MIT](LICENSE), Copyright (c) 2026 Gürsu Bilişim
