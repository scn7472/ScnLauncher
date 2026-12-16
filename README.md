# ScnLauncher

Small borderless desktop launcher for Windows (.NET Framework 4.8 WPF; nothing to download on Windows 10 1903+ and Windows 11). Shortcuts are arranged in rows inside a single floating window.

- **Help (11 languages):** https://scn7472.github.io/ScnLauncher/ (English; links to FR, DE, ES, IT, PT, NL, PL, JA, ZH, RU)
- **User interface:** English, French, German, Spanish, Italian, Portuguese, Dutch, Polish, Japanese, Chinese, Russian (follows the Windows display language; `--lang <code>` forces one)
- **Install:** run `ScnLauncher_setup_<version>.exe` from the Releases page (per-user install, no admin rights). Settings stay in `%AppData%\ScnLauncher`.

## Build

Open `ScnLauncher.sln` in Visual Studio (Windows, with the .NET SDK and the .NET Framework 4.8 targeting pack) and build. Target framework: `net48`.

The UI uses Segoe MDL2 Assets (Windows 10/11).

## Use

- Drag files or `.lnk` shortcuts onto a row to add them.
- Double-click an icon to launch it (or a single click when **Launch with a single click** is checked; icons and rows are then rearranged only in Edit mode). Clicks never launch in Edit mode.
- Right-click a row (not an icon) to enter Edit mode: add or delete rows, reorder rows, resize the window, open Help, or exit the application. The top bar shows the name of the configuration file in use (3.7.1) and a button to start other configurations (3.8). The settings are a column on the left of the rows (3.9, always on the left since 3.9.1); entering Edit mode moves the window left by the column width so the rows stay in place, and the saved position is always the Normal-mode one; sections Appearance, Size, Behaviour, Sets & export. The Size section has number boxes for **Icon size** (16-128, default 40) and **Text size** (6-32, default 10), applied live (the `IconSize` and `TextSize` options of the settings file still work). The **Start with Windows** box mirrors a shortcut in your Startup folder (3.8). The notification-area menu opens the configurations folder. The app is per-monitor DPI aware. 3.10: the window background colour and transparency apply live in Edit mode, the settings column is opaque and its three bottom buttons are stacked, one under the other, each as wide as the column (3.10.1), and the Edit-mode bar reads "ScnLauncher v<version> - editor mode". Command line (3.10): `add-app` without `--row` (first row), `--if-missing` (skip an app already present) and `--help`, `--help all` and `--help json` (short help, full English reference and JSON description for scripts and AI agents; 3.11, replaces `--agent-help`).
- Drag icons to rearrange them. In Edit mode, drag the row grip to reorder rows.
- **Ctrl+Alt+Space** brings the window to the front. **F1** opens the help file for the current UI language (English fallback). You can also close the app with **Alt+F4** or the Exit button in Edit mode.

## Settings

Saved automatically to:

`%AppData%\ScnLauncher\settings.json`

To use another file, start the app with `--config <file>` (or `--config=<file>`; a relative path is resolved against the current folder). A missing file starts from defaults (rows at 50 % opacity since 3.4.1; existing files keep their value, minimum 10 %) and is created on the first save; an unreadable file is reported and left unchanged. Language (3.4.2; Russian since 3.5.0.0): the UI follows the Windows display language (English when not translated); `--lang <code>` forces one (en, fr, de, it, es, pt, zh-Hans, ja, ru, nl, pl, zh; case-insensitive; unknown code = English + warning). Any other argument prints `Usage: ScnLauncher.exe [--config <file>] [--lang <code>]` and exits with code 2. **Export config** (Edit mode settings row) writes the current settings, with only the rows visible on screen (3.3.1.2), to a JSON file plus a `.lnk` on the desktop with the same base name (" (2)", " (3)"… when taken) that starts ScnLauncher with `--config` on it. Since 3.6.0.0 it opens a window to pick the file, an icon for the new launcher (10 bundled cactus colours, stored as `WindowIcon` and used by the shortcut, window, taskbar and tray) and, optionally, remove the exported rows from the current configuration (only when some rows are hidden). Each settings file gets its own taskbar button (AppUserModelID derived from its path). Since 3.7.0.0 the window also has **Start this configuration when I sign in to Windows** (unchecked by default, pre-checked when a Startup shortcut for that file already exists): it writes a `.lnk` with the same arguments and icon in the per-user Startup folder (`shell:startup`; no administrator rights, not the registry Run key), and unchecking it removes only that configuration's Startup shortcut. A failure is a warning; the export is kept. In Edit mode, a folder button in the top bar opens the folder of the active settings file in Explorer (created if missing).

Without `--config`, only the current Windows user store is used. The file stores the position and rows of the single window. Older files that still contain a `Windows` array (from CactusLauncher / an earlier ScnLauncher) are migrated on load: the position is taken from the first window, and the groups of every window are appended in order, then saved in the new format.

## Command line (3.4)

`ScnLauncher.Cli.exe` (console, net48, System.CommandLine 3.0.0, MIT) edits the same settings file from scripts:

```
ScnLauncher.Cli list [--rows|--apps|--sets] [--json]
ScnLauncher.Cli add-app --row ROW --path PATH [--name N] [--kind file|folder|shell] [--index N] [--dry-run]
ScnLauncher.Cli remove-app APP [--row ROW] [--dry-run]
ScnLauncher.Cli add-row [--name N] [--index N] [--dry-run]
ScnLauncher.Cli remove-row ROW [--confirm] [--dry-run]
ScnLauncher.Cli use-set NAME [--dry-run]
ScnLauncher.Cli launch APP [--row ROW] [--dry-run]
```

Global options: `--config FILE` (same rules and same code as `ScnLauncher.exe --config`, in `ScnLauncher.Core`), `--json` (UTF-8, invariant culture, `schemaVersion` 1), `--quiet`, `--version`, `-h|--help`. ROW = id, name or `#n` (1-based); APP = name or path. Ambiguous names change nothing (exit 7, candidates listed). Writes keep a `<file>.bak` copy, replace the file atomically, never write a file without icons (exit 4) and never overwrite an unreadable file (exit 6). Exit codes (shared by the Scn CLIs): 0 OK, 1 error/start failure, 2 usage, 3 not found, 4 refused, 5 partial, 6 config invalid/not writable, 7 ambiguous, 130 cancelled.

**A running GUI does not see CLI changes and its next save overwrites them.** Close it, or use `--config` on a file it does not use.

Tests: `dotnet test tests/ScnLauncher.Tests` (net48, xUnit; temp files only).

## Layout

- `App.xaml` — resources and startup
- `Views/ShellWindow.xaml` — the floating window
- `ViewModels/` — state and commands
- `Services/` — persist, icons, launch, shortcuts, help
- `Models/Dtos.cs` — JSON only
- `Native/Shell32.cs` — P/Invoke; `Native/ShellProperties.cs` — shell links and AppUserModel properties
- `Icons/` — the 10 bundled cactus icons (`Cactus_<Colour>.ico`), copied to `Icons\` next to the exe
- `Help/` — localized HTML help (11 languages), images in `Help/images/`, copied to the output folder
- `docs/` — the same help pages published with GitHub Pages (`index.html` redirects to `help.en.html`); keep it an exact copy of `ScnLauncher/Help` (a test checks it)
- `Setup/` — Inno Setup 6 script `ScnLauncher_setup.iss` and `history.txt` (shown by the installer)
- `ScnLauncher.Core/` — UI-free code shared by both exes: settings DTOs and store, `--config` rules (`StartupOptions`), start logic (`AppLauncher`), CLI edits (`SettingsEditor`), icons and taskbar IDs (`WindowIcons`, `AppUserModelIds`), export rules, the Startup-shortcut plan and the Edit-mode title (`ExportRules`, `StartupShortcutPlan`, `EditModeConfigTitle`)
- `ScnLauncher.Cli/` — `ScnLauncher.Cli.exe`
- `tests/ScnLauncher.Tests/` — xUnit tests (net48)
- `Directory.Build.props` — version and owner for every project

`copy-debug-to-run-folder.bat` and `copy-release-to-run-folder.bat` copy a build to a portable run folder given as the first argument, or in the `SCNLAUNCHER_RUN_DIR` environment variable (for example `copy-release-to-run-folder.bat "%USERPROFILE%\Apps\ScnLauncher"`).

## Installer

Build `ScnLauncher.sln` in Release, then compile `Setup\ScnLauncher_setup.iss` with Inno Setup 6 (`ISCC.exe Setup\ScnLauncher_setup.iss`). The setup is written to `Setup\output\ScnLauncher_setup_<version>.exe` (ignored by git); use `ISCC /O"<folder>"` to write it elsewhere. Compilation stops if the Release exe version differs from `MyAppExpectedVersion`; the version is set in `Directory.Build.props`.

## License

MIT — see `LICENSE`. Copyright (c) 2026 Stéphane CROCHON. Developed by S. CROCHON with Grok.
