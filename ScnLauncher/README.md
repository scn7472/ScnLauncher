# ScnLauncher

Small borderless desktop launcher for Windows (.NET Framework 4.8 WPF; nothing to download on Windows 10 1903+ and Windows 11). Shortcuts are arranged in rows inside a single floating window.

## Build

Open `ScnLauncher.sln` in Visual Studio (Windows, with the .NET SDK and the .NET Framework 4.8 targeting pack) and build. Target framework: `net48`.

The UI uses Segoe MDL2 Assets (Windows 10/11).

## Use

- Drag files or `.lnk` shortcuts onto a row to add them.
- Double-click an icon to launch it.
- Right-click a row (not an icon) to enter Edit mode: add or delete rows, reorder rows, resize the window, open Help, or exit the application. The top bar shows the name of the configuration file in use (3.7.1) and a button to start other configurations (3.8). The settings are a column on the left of the rows (3.9, always on the left since 3.9.1); entering Edit mode moves the window left by the column width so the rows stay in place, and the saved position is always the Normal-mode one; sections Appearance, Size, Behaviour, Sets & export. The Size section has number boxes for **Icon size** (16-128, default 40) and **Text size** (6-32, default 10), applied live (the `IconSize` and `TextSize` options of the settings file still work). The **Start with Windows** box mirrors a shortcut in your Startup folder (3.8). The notification-area menu opens the configurations folder. The app is per-monitor DPI aware. 3.10: the window background colour and transparency apply live in Edit mode, the settings column is opaque and its three bottom buttons are stacked, one under the other, each as wide as the column (3.10.1), and the Edit-mode bar reads "ScnLauncher v<version> - editor mode". Command line (3.10): `add-app` without `--row` (first row), `--if-missing` (skip an app already present) and `--help`, `--help all` and `--help json` (short help, full English reference and JSON description for scripts and AI agents; 3.11, replaces `--agent-help`).
- Drag icons to rearrange them. In Edit mode, drag the row grip to reorder rows.
- **Ctrl+Alt+Space** brings the window to the front. **F1** opens the help file for the current UI language (English fallback). You can also close the app with **Alt+F4** or the Exit button in Edit mode.

## Settings

Saved automatically to:

`%AppData%\ScnLauncher\settings.json`

Only the current Windows user store is used. The file stores the position and rows of the single window. Older files that still contain a `Windows` array (from CactusLauncher / an earlier ScnLauncher) are migrated on load: the position is taken from the first window, and the groups of every window are appended in order, then saved in the new format.

## Export config (3.6)

Edit mode settings row → **Export config**: pick the file, the icon of the new launcher (stored as `WindowIcon` in the exported JSON) and, optionally, remove the exported rows from the current configuration (disabled when every row is visible). A desktop shortcut starts ScnLauncher with `--config` on the new file; each settings file gets its own taskbar button. 3.7: **Start this configuration when I sign in to Windows** (unchecked by default; pre-checked when a Startup shortcut for that file exists) writes the same shortcut in the per-user Startup folder; unchecking removes only that configuration's Startup shortcut. In Edit mode a folder button in the top bar opens the folder of the active settings file.

## Layout

- `App.xaml` — resources and startup
- `Views/ShellWindow.xaml` — the floating window
- `ViewModels/` — state and commands
- `Services/` — persist, icons, launch, shortcuts, help
- `Models/Dtos.cs` — JSON only
- `Native/Shell32.cs` — P/Invoke; `Native/ShellProperties.cs` — shell links and AppUserModel properties (3.6)
- `Views/ExportDialog.cs` — Export config window (file, icon, remove the visible rows, start at sign-in) (3.6, 3.7)
- `Icons/` — bundled cactus icons, copied to `Icons\` next to the exe (3.6)
- `Help/` — localized HTML help (11 languages, also published in `docs/` for GitHub Pages), copied to the output folder

`copy-debug-to-run-folder.bat` and `copy-release-to-run-folder.bat` (solution root) copy a build to the folder given as their first argument or in `SCNLAUNCHER_RUN_DIR`.
