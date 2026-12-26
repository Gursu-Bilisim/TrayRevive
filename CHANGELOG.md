# Changelog

## 0.6.0 - 2026-12-26

- English and Turkish interface and log. The language follows Windows or is chosen in Settings > Appearance; TrayRevive offers to restart after a change. The texts in the code are now English, and translations are gettext `.po` files in `Diller/`, built into the executable.
- The column widths of the main list are remembered between starts and follow the scaling of the display the window is on.
- Fixed: in a narrow window, long texts pushed the vertical scroll bar and the Save and Cancel buttons out of view.
- Fixed: group headings in the snapshot selection screen were unreadable in dark mode.
- Fixed: the right-click menu of the list opened with very small text the first time it was used on a display whose scaling differs from the primary display.

## 0.5.0 - 2026-12-26

- Renamed from Tepsi Koruyucu to TrayRevive: executable, data folder (`%LOCALAPPDATA%\TrayRevive`), startup entry and single-instance lock. On first run the settings, snapshot and log are copied from the old folder, which is left in place, and the startup entry is moved to the new name. TrayRevive refuses to start while Tepsi Koruyucu is running.
- New icon: a shield with a circular arrow. Five color sets for the tray icon, chosen separately for a light and a dark taskbar, switched automatically when the Windows theme changes.
- Light and dark theme for windows, the list, menus and the title bar, chosen in the appearance settings: light, dark, or follow Windows (windows follow the app theme, the tray menu follows the taskbar theme). Works on Windows 10 as well. Windows take the new theme after a restart, which TrayRevive offers to do.
- About window with the version, copyright, links to the repository, releases and issues, and the .NET and Windows versions, which can be copied for bug reports.
- Windows remember their size, position and maximized state, and open where they were closed. Default sizes follow the display scale, and stored sizes stay the same when a window moves between displays with different scaling.
- The menu bar keeps the same text size as the rest of the window on every display.
- Links in the About window are underlined and use a color that reads on both themes.
- MIT license; GitHub Actions build, with a zip and SHA-256 file published for each version tag.

## 0.4.0 - 2026-12-26

Not released on its own; included in 0.5.0.

- "Çalışmayanları başlat" starts every program from the snapshot that is not running, one at a time, waiting for total CPU usage to fall below a threshold (default 50 %, 5-60 seconds between programs).
- A selection screen before a snapshot is saved, with sortable columns, replaces the keep-or-drop question.
- Application icon drawn separately for each size from 16 to 256 pixels; the tray icon matches the display scale.
- "Görev çubuğu" and "Ekran" columns, and an information line listing the detected taskbars.
- DisplayFusion's per-monitor taskbars and Windows' secondary taskbars are polled for freezes.

## 0.3.0 - 2026-12-11

- Programs that need administrator rights are started, restarted or sent the icon message through an elevated copy of TrayRevive, after a UAC prompt. Error 740 on a normal start offers this automatically.

## 0.2.0 - 2026-11-22

- Right-click menu for restart and start, menu bar, settings window with the ignored and protected lists and the timings.

## 0.1.0 - 2026-11-18

- First version: tray snapshot, taskbar watching, Explorer restart detection with its cause, `TaskbarCreated` sent directly to programs, restart and start with the recorded command line, Store app support, Windows 10 and experimental Windows 11 tray readers.
