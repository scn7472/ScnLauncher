# ScnLauncher — changelog

Developer changelog (newest first). The user-facing summary shown by the installer is `Setup/history.txt`. ScnLauncher started as a refactored copy of an older personal project, CactusLauncher.

## 3.13.0.0 — official release: two-way window link, French profile wording (branch release/3.13)

Official release of the Edit-mode panel introduced in 3.13.0.0-beta1 and 3.13.0.0-beta2, on branch release/3.13 from feature/edit-sister (4cffb4b). Requested by Stéphane on 27 Dec 2026.

- **Two-way window link:** moving the main window already moved the Edit-mode panel; moving the panel by its header did not move the main window. Now, while the panel is dragged, the main window moves by the same amount (live), so the pair stays together both ways and keeps its offset. Windows also moves an owned window when its owner moves, so if the panel shifts with the main window it is put back where the user dragged it. A panel drag is a user move: it ends a held screen-safe correction (3.12) and the new main-window position is saved. Initial placement, the clamp of the panel into the working area when the main window moves, size-change placement and the instance-colour border are unchanged. The panel position is still not saved.
- **French wording:** the settings section "Jeux et export" is now "Profils et export"; the button "Exporter la config" (and the title of the export window, which uses the same text) is now "Exporter le profil"; the error "Impossible d'exporter la configuration vers" is now "Impossible d'exporter le profil vers". French help updated to match. English and other languages unchanged.
- Version 3.13.0.0 without beta suffix; setup ScnLauncher_setup_3.13.0.0.exe (MyAppVersionSuffix empty). English and French help no longer say "3.13 beta".
- Tests: reverse-follow geometry, source checks of the two-way link, French strings, official version.

## 3.13.0.0-beta2 — Focus-driven close badge & simplified Edit panel header (beta, branch feature/edit-sister)

Approved by Stéphane (2026-12-21, after UI mockup review), on top of 3.13.0.0-beta1.

- **Focus-driven close badge:** the main window's top-right `×` (`CloseBadge`) is now shown whenever the main window has focus (and in Edit mode whenever either the main window or the Settings panel has focus), avoiding the 0 % background hit-testing issue. The 0.5 s hover timer (`_closeBadgeTimer`), corner hover zone (`CloseZoneDip`), and `Window_MouseMove` handler are removed. Pure helper `CloseBadgeVisibility.ShouldShow` (Core).
- **Simplified Settings header (`EditPanelWindow`):**
  - Line 1: `ScnLauncher v<version>` (the "edit mode" label is dropped).
  - Line 2: config file name (`settings.json`, without leading `- `).
  - Line 3: unified icon bar (`+`, other configs, `?` on the left; green-accent check `✓` replacing `×` on the right to leave Edit mode).
  - The power-off ("close instance") button is removed from the Settings panel; the main window's `×` and the tray menu's "Close this instance" remain.
- Version `<Version>3.13.0.0-beta2</Version>`; setup `ScnLauncher_setup_3.13.0.0-beta2.exe`.

## 3.13.0.0-beta1 — Edit-mode panel in a sister window (beta, branch feature/edit-sister)

Approved by Stéphane (2026-12-17, spec r2 Part B), on top of 3.12.0.0. Backlog item SL-EDIT-SISTER. Beta: to be merged into the main line after Stéphane validates it.

- **Edit-mode panel (R18-R20):** new window `EditPanelWindow` (owned by the main window: no taskbar button, stays above it, closes with it; borderless, not resizable, sized to its content, transparent until placed). It holds the former Edit bar (title, file name, Add row, Start another configuration, Help, Exit) and the settings column (unchanged, 250 DIPs, scrolls when taller than the screen). The header close button leaves Edit mode (it replaces the Exit-edit button). Its handlers forward to `ShellWindow`, which keeps the logic. The main window shows only its rows; `BodyGrid` is gone.
- **No window shift:** `EditModeShift` (3.9.1) and its tests are removed; `LeftForSave` is the window position or a held screen-safe correction (3.12).
- **Placement (R21/R22):** pure `SisterPlacement` (Core, physical pixels): left, right, below, above with an 8 DIP gap inside the working area of the main window's monitor; if no side fits, the side with the most room, clamped (may overlap). The panel keeps its offset when the main window moves (clamped) and is placed again when either window changes size, unless the user dragged it by its header (B-G1: then the new offset is kept). Not saved.
- **Leaving Edit mode (R24/R25):** closing the panel (Alt+F4) or Esc in either window runs `ExitEditCommand` (discard question for unsaved visibility changes). Esc in a row-name box keeps its own meaning.
- **Instance colour (R26/R27, G16):** 3 px frame on the main window (instead of 2 px white) and on the panel, colour from `InstanceColor`: FNV-1a (32-bit) of the upper-case full configuration path (slashes normalized) into six colours; `SystemColors.HighlightBrush` in high contrast.
- Version 3.13.0.0 (file and assembly), `<Version>3.13.0.0-beta1</Version>` (shown in the Edit-mode title); setup `ScnLauncher_setup_3.13.0.0-beta1.exe` through `MyAppVersionSuffix` in the setup script.
- Help: English and French (new section, Edit-mode sentence updated). `help-edit-mode.png` not retaken.
- Tests: `EditSisterTests` (placement on fake layouts, FNV-1a reference values, colour stability, source checks); column and Edit-bar tests read `EditPanelWindow.xaml` through `EditUiXaml`.

## 3.12.0.0 — screen-safe position, close badge, empty-window hint, no resize grips

Approved by Stéphane (2026-12-17, spec r2 `SPEC-3.12-screen-safe-and-edit-panel.md`, Part A), on top of 3.11.0.0. Backlog items SL-SCREEN-SAFE, SL-CLOSE-X, SL-EMPTY-HINT, and G12.

- **Screen-safe position (SL-SCREEN-SAFE):** new pure class `ScreenPlacement` (Core) works in physical pixels: a window is reachable when a working area contains its top edge and at least 100 x 40 DIPs of it (converted with that monitor's scale); otherwise it goes to the nearest monitor (largest overlap, then distance, primary on a tie) and is clamped inside its working area (a window larger than the area is aligned left/top). `Native.Monitors` reads monitors with `EnumDisplayMonitors`/`GetMonitorInfo`/`GetDpiForMonitor` and moves the window with `SetWindowPos`. Checked on `SourceInitialized` and `ContentRendered`, and again 400 ms after `WM_DISPLAYCHANGE`, `WM_DPICHANGED` or `SystemEvents.DisplaySettingsChanged`.
- **Corrected position not saved (R6/G4):** `SavedPosition` holds the position read at start while a correction is in effect; `LeftForSave` and the new `TopForSave` return it (move handler and `App.Snapshot`). A user drag (`DragMove` that changed the position) releases it and saves the new position.
- **First start (R16):** when the settings file does not exist yet, the window is centred horizontally 80 DIPs below the top of the primary working area.
- **Close badge (SL-CLOSE-X):** after 500 ms in the 24 x 24 DIP top-right corner (Normal mode only, not while a button is pressed) a round red 18 px X appears in the corner margin; clicking it runs `ExitCommand` (same path as Exit, so the desktop-icons question still applies). The tray item Exit is renamed "Close this instance" (`MenuCloseInstance`, 11 languages).
- **Empty-window hint (SL-EMPTY-HINT):** `ShellViewModel.ShowEmptyHint` is true while no visible row has an app; empty rows then show "Drop an app here" (`HintDropAppHere`, 11 languages). An empty configuration pulses the border (accent colour) 3 times over about 3 s at start.
- **No resize (G12):** the Edit-mode resize grips, `Resize_Down` and the mouse-up handler are removed; the window always sizes to its content. No minimize or maximize (unchanged).
- Help: English and French updated (new 3.12 section, resize sentence removed), footer 2026-12-17; other languages unchanged apart from the new UI strings. `help-edit-mode.png` not retaken.
- Version 3.12.0.0.
- Tests: `ScreenPlacementTests` (layouts with negative coordinates and mixed DPI, saved-position hold), `Release312Tests` (source checks, new strings in 11 languages). Version-pinned tests now use `TestVersion.Current`.

## 3.11.0.0 — command-line help: --help, --help all, --help json

Requested by Stéphane (2026-12-16), on top of 3.10.1.0. Backlog item SL-CLI-HELP.

- **Help format (Scn.Cli):** `ScnLauncher.Cli.exe` now answers `--help` (short help), `--help all` (full English reference: commands, options, exit codes, formats, common mistakes) and `--help json` (machine-readable description, pure ASCII JSON) through the `Scn.Cli` library of ScnToolPack 0.10.0 (tag `v0.10.0`, commit `c54c070`). A command name limits the output (`add-app --help all`, `--help json add-app`); an unknown command exits 2. Help is answered before `--config` is read and nothing is read or written.
- **`--agent-help` removed** (no alias): it exits 2 with the hint `--agent-help was removed; use --help all or --help json` on stderr.
- **Scn.Cli vendored:** ScnLauncher did not reference ScnToolPack before, so the Scn.Cli 0.10.0 sources are copied unchanged into `lib\Scn.Cli` (netstandard2.0, MIT) and built as `Scn.Cli.dll`, installed next to `ScnLauncher.Cli.exe`. The old local `CliDef` copy and `AgentHelpRenderer` are removed; `LauncherCliDef` now builds a `Scn.Cli.CliDef` with every command, option, positional argument, exit code, format and mistake.
- The other commands and options of `ScnLauncher.Cli` are unchanged (`--help` and `-h` now show the Scn.Cli short help instead of the System.CommandLine help).
- Help: the English page describes the new help options; the 10 other languages only replace the option name `--agent-help` by `--help json` (`docs/` copy too). README updated.
- Version 3.11.0.0 (a CLI option was removed: minor bump).
- Tests: `HelpFormatTests` (replaces `AgentHelpTests`): the three help outputs, valid ASCII JSON listing every command, per-command help, `--agent-help` refused, no file access, culture independence, drift between the definition and the parser.

## 3.10.1.0 — stacked profile buttons

Release asked by Stéphane (2026-12-12, t626u/t627u), on top of 3.10.0.0. Backlog item BL-053 (spec `SpecBot\ScnLauncher\spec-stacked-profile-buttons.md`).

- **Stacked buttons (BL-053):** Update profile, Save as new profile and Export config are in a vertical `StackPanel` (`Margin="0,4,0,0"`), one under the other, each stretched to the full column width, 4 px gap, order and commands unchanged. They use the regular `ColBtn` style (11 px text, MinHeight 24) with the right gap removed. The 3.10 one-row `UniformGrid` and the `ColBtnFill` style are removed, and the `MaxWidth="200"` cap of the `ColBtn` label is removed (nothing else used `ColBtn`).
- **Checked headless** (window built but not shown, buttons measured at the 226 px content width, 11 UI languages): every button is 226 x 24 DIPs, so every label fits on one line, including German, Italian, Russian and the longest French label. DIPs scale with the system scaling, so 150 % gives the same result. The column grows by two button heights; the ScrollViewer is unchanged.
- This also removes the 3.10 oddity that the last button was 6 px wider than the first two (OPEN-QUESTIONS G11).
- Help (11 languages, `docs/` copy): the "Edit mode (3.10)" item about the buttons now says they are stacked, each as wide as the column (since 3.10.1); footer 2026-12-12. Help screenshots were not retaken (no screen capture): `help-edit-mode.png` still shows the 3.9 look.
- Version 3.10.1.0.
- Tests: `Release3101Tests` (stack order and margins, removed style and grid, version and release files, help in 11 languages); the 3.10 one-row tests are replaced.

## 3.10.0.0 — live Edit-mode background, opaque column, CLI add-app and --agent-help
Release asked by Stéphane (2026-12-11), on top of 3.9.1.0. Backlog items BL-045, BL-036, BL-035, BL-031.

- **Live background in Edit mode (BL-045):** the Edit branch of `ShellWindow.ApplyChrome()` now uses `ColorText.ToBrush(BackgroundColor, BackgroundOpacity)`, the same call as Normal mode, instead of the fixed `#55202020`. The white 2 px frame and the `GroupsHost` margin are unchanged; the existing `PropertyChanged` hook is the only path.
- **Opaque settings column:** the column background is `#FF2A2A2A` (was `#CC2A2A2A`). Width stays 250 px; no Reset or Cancel button.
- **Bottom buttons:** Update profile, Save as new profile and Export config sit in a `UniformGrid Rows=1 Columns=3` (equal widths, 6 px gap, filling the 226 px content width). New style `ColBtnFill` (based on `ColBtn`, the label wraps inside the button, no `MaxWidth`, 10 px text, 2 px side padding, buttons stretch to the same height; measured headless in 5 languages: the longest word, Italian "configurazione" and Russian "конфигурации", fits at 10 px but not at 11 px).
- **Title bar (BL-031):** one text block, `ScnLauncher v<version> - <mode>`, then the existing ` - <file>` suffix. New resource `LabelEditorModeLower` (lower case: editor mode, mode éditeur, Bearbeitungsmodus, modo de edición, modalità modifica, modo de edição, bewerkingsmodus, tryb edycji, режим редактирования, 編集モード, 编辑模式) in the 11 resx and `Resources.Designer.cs`; the pure text is `EditModeConfigTitle.Prefix`. `LabelEditVersionFormat` and `LabelEditMode` stay in the resources (not used by the bar any more).
- **CLI `add-app` (BL-036):** `--row` is optional (first row; a file with no row gets one new unnamed row; with `--row` nothing changes). New `--if-missing`: when an entry with the same path exists in any row, nothing is written, the text is `add-app: already present '<name>' in row #n <row>, nothing written`, exit code 0, and with `--json` `"added": false, "alreadyPresent": true` plus the `row` and `app` objects. Path comparison (`SettingsEditor.SamePath`): spaces and quotes trimmed; both rooted = `Path.GetFullPath`; ordinal, ignore case. `--json` always has `"added"`. There is no `--icon`: the icon comes from the target file.
- **Installer include (BL-036):** `Setup/ProjectTemplates-pending/setup/includes/AddToScnLauncher.iss` (UTF-8 BOM, CRLF) for the ProjectTemplates installer layer: unchecked task `addtoscnlauncher`, shown only when ScnLauncher.Cli.exe is found (uninstall key HKCU then HKLM, then `{localappdata}\Programs\ScnLauncher`), runs `add-app --path ... --name ... --if-missing --quiet` after the install, never blocks the install (log only), logs when ScnLauncher is running, 10 translations of the task text. Not used by ScnLauncher's own setup. The ProjectTemplates repo is not on the PC: the file waits there to be copied to `setup/includes/`.
- **`--agent-help` (BL-035):** `ScnLauncher.Cli.exe --agent-help [command]` prints a compact English summary (NAME, PURPOSE, USAGE, COMMANDS, OPTIONS, EXIT CODES, FORMATS, COMMON MISTAKES; ASCII, LF, no colour) and exits 0 before `--config` is extracted or any file is read. `CliDef`, `LauncherCliDef` and `AgentHelpRenderer` are in Core (`Cli/`); a drift test compares them with `CliApp.BuildRoot()`.
- Help (11 languages, `docs/` copy): "(normal mode only)" removed for the window-background swatch, new section Edit mode (3.10), command-line item for `--agent-help`, `--if-missing` and optional `--row`, footer 2026-12-11. The help screenshots were not retaken (no screen capture): `help-edit-mode.png` still shows the old title bar and the see-through column.
- Version 3.10.0.0.
- Tests: `Release310Tests` (layout, title bar, resources, installer include), `AddAppTests` (`--if-missing`, optional `--row`), `AgentHelpTests` (format, drift, no GUI, culture independence).

## 3.9.1.0 — settings column always on the left, window shift in Edit mode
Patch asked by Stéphane (2026-12-09), on top of 3.9.0.0.

- **Column always on the left:** the Edit-mode settings column no longer changes side with the icon alignment. The side-flip code (`ShellWindow.ApplySettingsSide`, `NumberBoxRules.SideFor`, `SettingsSide`) and its tests are removed; in `ShellWindow.xaml` the column is grid column 0 and the rows column 1.
- **Window shift:** when Edit mode is entered, the window moves left by the space the column adds (its 250 DIPs plus the 8 DIP gap, plus the 2 DIP edit border when there is one; measured from the layout as the change of the rows' horizontal offset inside the window), so the rows stay where they are on the screen. The move is clamped to the left edge of the working area of the monitor the window is on (read in physical pixels and converted to DIPs with the window's DPI transform). When Edit mode is left, the window moves back to the right by the offset that was really applied, so a clamped shift is undone by the same smaller amount. The pure logic is `EditModeShift` (Core).
- **Saved position:** the settings file always stores the Normal-mode left position. `App.Snapshot`, the single place where the window position is read for saving (Persist, PersistAtomic, the export snapshot and the close handler), uses `ShellWindow.LeftForSave`, which adds the applied offset back while the window is shifted; the `LocationChanged` handler does the same. Closing or saving while in Edit mode therefore writes the unshifted position.
- Help (11 languages, `docs/` copy): the sentence about the column changing side is replaced by the new behaviour (always left, window shift, saved position). The help screenshots of Normal mode and Edit mode are retaken from the app window only (PrintWindow), on a neutral background.
- Version 3.9.1.0.
- Tests: `EditModeShiftTests` (shift and clamp, restore by the applied offset, saved position during and after Edit mode, wiring of the save paths, side-flip removed).
## 3.9.0.0 — settings column, icon and text size boxes

BL-027 (Stéphane, 2026-12-09; spec `SPEC-3.9-settings-column.md`, variant 2 of the mockup).

- **Settings column:** the horizontal settings bar of Edit mode is replaced by a vertical column, 250 DIPs wide, beside the rows (`ShellWindow.xaml`: `BodyGrid` with the rows in one column and `SettingsRow` in the other, inside a vertical `ScrollViewer`). Sections, each with a small header in capitals (`UpperText` converter, current culture; the strings stay in normal case), in this order: **Appearance** (background and rows sliders with swatches, alignment toggles, flash on focus), **Size**, **Behaviour** (show desktop icons, ask again when closing, single click, Start with Windows), **Sets & export** (visible rows set with rename and delete, Update profile, Save as new profile, Export config). Labels, check boxes and buttons wrap inside the column (no fixed widths), so no text is clipped in any of the 11 languages; the column has a `MaxHeight` (work area height minus 40) and scrolls when the window is shorter. With very few rows the column sets the height of the window (accepted in the spec).
- **Side:** right of the rows when the icons are left-aligned or centred, left when they are right-aligned, and it changes live when the alignment changes (`ShellWindow.ApplySettingsSide` swaps the grid columns). The rule is the UI-free `NumberBoxRules.SideFor` (Core), covered by tests.
- **Icon size and Text size:** new `NumberBox` user control (`Views/NumberBox.xaml`): a text box with two arrow buttons. Numeric only (typing, paste and Space are filtered), arrows (hold to repeat), mouse wheel over the box and Up/Down keys change the value by the step; the value is clamped to the range. Icon size 16–128, step 2, default 40; Text size 6–32, step 1, default 10. Enter or leaving the box commits typed text; Esc, an empty text or an out-of-grammar text reverts to the last valid value (`NumberBoxRules.TryCommit`, `Step`, `Clamp`, `Format`, all Core). Values apply live: `ShellViewModel.IconSize` / `TextSize` call `DisplaySizes.Configure` and refresh every tile (`AppItemViewModel.RefreshSizes`), so no restart. They are saved with the other settings (`WriteTo` now writes both; `App.Snapshot` no longer copies them from the loaded settings). The `IconSize` / `TextSize` JSON options keep working, with the same defaults and clamping.
- New strings (6 keys, all 11 languages): `SectionAppearance`, `SectionSize`, `SectionBehaviour`, `SectionSetsExport`, `LabelIconSize`, `LabelTextSize`.
- Help (11 languages, `docs/` copy, footer 2026-12-09): English and French have a new "Settings column (3.9)" section and the Size bullet rewritten. The nine other pages get the pending 3.8 text (folder command moved to the notification-area menu, start another configuration, Start with Windows, high DPI, sizes) and the 3.9 text in one new section; their stale "folder button in the top bar" line is replaced. No screenshot was added or changed (no screen capture is allowed on the PC); the two existing screenshots still show the older Edit mode.
- Version 3.9.0.0 (assembly, file, product, installer script and its expected-version check). The icon is unchanged.
- Tests: `SettingsColumnTests` (number box rules, side rule, XAML and code structure, view model, strings in 11 languages, help in 11 languages, version); the 3.8 tests for the version, the help footer date and the persisted sizes were updated. Layout at 100 % and 150 % DPI in EN, FR and DE and the side flip are visual checks left to Stéphane (no window was shown).
## 3.8.0.0 — per-monitor DPI, icon and text sizes, Start with Windows, start another configuration

BL-019, BL-020 and BL-021 (Stéphane, 2026-12-08).

- **BL-019, DPI:** new `ScnLauncher/app.manifest` (referenced by `ScnLauncher.csproj`) declares `PerMonitorV2` (`dpiAwareness`) with `true/pm` as the `dpiAware` fallback for older Windows. WPF then rescales the window when it moves to a monitor with another scaling. DIP coordinates in the settings file keep their meaning (the process was system-DPI aware before, so a single monitor looks the same).
- **BL-019, sizes:** two independent options of the settings file, `IconSize` (DIPs, default 40, kept in 16–128) and `TextSize` (DIPs, default 10, kept in 6–32). Missing, 0 or not-a-number means the default, so nothing changes for existing files; an out-of-range value is clamped when used and left as written in the file. Numbers use `.` in the JSON whatever the Windows culture. The tile layout is derived in the UI-free `DisplaySizes` (Core): label width `max(icon + 32, 7.2 × text)` (72 by default), tile width label + 4 (76), tile height `icon + round(1.6 × text) + 12` (68), size of the "!" over a missing icon `round(0.55 × icon)` (22). `AppItemViewModel` exposes them and `ShellWindow.xaml` binds the tile template to them (it had 40 / 10 / 72 / 68 written in). `App.Snapshot` copies both options so saving never drops them. There is no editor for them in the window: they are edited in the JSON (documented in the help). The shell icon is still the 32 px large icon, scaled by WPF.
- **BL-020, Start with Windows:** new check box in the Edit-mode settings row, wired to the disk and not to the settings file. `StartupToggle` (Core) finds the shortcut of the running configuration in the user Startup folder (its `--config` names the same file, whatever the spelling or the shortcut name; for the default settings file also an old shortcut to `ScnLauncher.exe` with no `--config`) and plans the action. Ticking creates `<file name>.lnk` (`ScnLauncher.lnk` for the default file; ` (2)`, ` (3)`… when the name is taken) with `ScnLauncher.exe --config "<file>"`, the icon and AppUserModelID of the configuration, like the Export shortcuts. Unticking deletes only that shortcut (a delete outside the Startup folder is refused) and keeps the configuration file. The box is read from the disk when Edit mode opens and when the window is activated again, and again after every click, so a failed write shows the real state. The Export config window keeps its own sign-in box (3.7). `StartupShortcutInfo` now carries the shortcut target.
- **BL-021, start another configuration:** the Edit-mode top bar button "Open configurations folder" is replaced by "Start another configuration" (glyph E8A7). It opens a window with a check box per configuration (`ConfigCatalog`, Core: `.json` files that have a `Groups` or `Windows` list, directly in the folder of the running file and in `%AppData%\ScnLauncher`, the running one excluded, sorted by name, the folder added to the name when two share it). Nothing is checked at first; **Start** runs `ScnLauncher.exe --config "<file>"` for each checked one (not waited for) and lists the ones that failed. "Open configurations folder" moved to the context menu of the notification-area icon, which also has "Start another configuration".
- New strings (8 keys, all 11 languages): `TooltipStartOtherConfig`, `LabelStartWithWindows`, `TooltipStartWithWindows`, `LabelStartConfigsPrompt`, `ButtonStartConfigs`, `MsgNoOtherConfigsFormat`, `MsgStartConfigsFailedFormat`, `MsgStartupToggleFailedFormat`.
- Help: English and French (Help and `docs/` copy, footer 2026-12-08) have a new section and the corrected folder-button line; the other nine pages are unchanged (still say the folder button is in the top bar).
- Version 3.8.0.0 (assembly, file, product, installer script and its expected-version check).
- Tests: `DisplayStartupAndConfigsTests` (default sizes equal the old constants, clamping, independence, JSON round trip under fr-FR, manifest, the Startup toggle on a temp folder with fake shortcut reader and writer, catalog, strings in 11 languages, help, changelog); the 3.7 tests for the version, the help footer date and the edit-bar button were updated. The real Startup folder and the real settings are never touched. DPI on a second monitor, the check box on the real Startup folder and starting several configurations are manual checks.
## 3.7.1.0 — configuration file name in the Edit-mode title bar

- **Edit-mode title bar:** after "Edit mode", the name of the configuration file in use is shown (` - my_config.json`). File name only (`Path.GetFileName`, with extension), never the folder; the tooltip is the full path. The separator ` - ` is not translated. When no file is backing the session, nothing is added after "Edit mode".
- A long name stays on one line and is shortened with a character ellipsis (`TextTrimming=CharacterEllipsis`) so the title-bar buttons (Add row, Open configurations folder, Help, Exit edit, Exit) stay visible and clickable.
- The text is bound on `ShellViewModel` (`ActiveConfigFileName`, `ActiveConfigFilePath`, `ActiveConfigTitleSuffix`) and updates when `SetActiveConfigPath` is called (the path is set at start from `SettingsStore.ActivePath`; call it again if the configuration is switched). The rules live in the UI-free `EditModeConfigTitle` (Core).
- Help (11 languages, `docs/` copy, footer 2026-12-05): the Edit mode section mentions the file name, the path tooltip and the shortened long names. No new screenshots.
- Tests: `EditModeTitleTests` (loaded name and full path, switch, empty / no file, Unicode, long name kept by the model, XAML ellipsis and tooltip, version 3.7.1.0). The overflow layout is a manual check (M1).

## 3.7.0.0 — row-name box fixes, start a configuration at sign-in, open-configurations-folder button

- **Row-name watermark (Edit mode):** the "Row n" overlay was bound to `GroupViewModel.PlaceholderVisibility`, i.e. to `Name`, which only changes on commit (`UpdateSourceTrigger=Explicit`), so it stayed visible while typing. It is now driven by the TextBox itself in XAML: Visible only when the box has no keyboard focus **and** its own `Text` is empty (`MultiDataTrigger` on `IsKeyboardFocused` and `Text.Length` of `RowNameBox`), so it hides on focus and as soon as text is present and returns after Esc or when an empty field loses focus. Enter / Esc / lost-focus commit logic and `UpdateSourceTrigger=Explicit` unchanged. `PlaceholderVisibility` removed.
- **Opaque row-name box:** `Background` is `#FF202020` (alpha FF) instead of `#66000000`, so text behind the window no longer shows through, whatever the window and row opacity sliders (chrome is dark in Edit mode, so not `SystemColors.WindowBrush`).
- **Export config → "Start this configuration when I sign in to Windows":** new check box (same span as "Remove the visible rows", under it). Mechanism: a `.lnk` in the per-user Startup folder (`Environment.SpecialFolder.Startup`) written by the same `ConfigExport.CreateShortcut` as the desktop one (same arguments, icon, AppUserModelID / relaunch properties); no admin rights, no registry Run key, nothing stored in the JSON. Unchecked by default, pre-checked (and re-evaluated when the path changes) when a Startup shortcut whose `--config` is the same file already exists. After the JSON and the desktop shortcut succeeded: checked = create, or replace in place the shortcut of that config; unchecked = delete that shortcut only; failures are a warning (JSON and desktop shortcut kept, row removal and "Start the new configuration" still run). Done message shows the Startup path (new `MsgExportDoneWithStartupFormat`) or says the Startup shortcut was removed (`MsgExportDoneStartupRemovedFormat`); a Startup failure shows `MsgStartupShortcutFailedFormat` as a warning.
- **Core:** `ExportRules.ConfigPathFromArguments` (`--config "p"`, `--config p`, `--config=p`, quotes stripped), `ExportRules.ConfigFolder`, and the UI-free `StartupShortcutPlan` (`StartupShortcutInfo`, `StartupAction` None / Create / Replace / Remove, `StartupPlan`). Identity is the config path (`ExportRules.SameFile`), never the exe path; a new shortcut is `name.lnk` or `name (2).lnk`… only when a different shortcut owns the name. The WPF layer reads the Startup folder (`ConfigExport.ReadStartupShortcuts`) and applies the plan (`ConfigExport.ApplyStartupPlan`); the plan itself never touches the disk.
- **Edit bar:** new `Tiny` button after Add row and before Help, Segoe MDL2 Assets `E8B7` (FolderOpen, not a gear), tooltip "Open configurations folder": opens the folder of the active settings file (`%AppData%\ScnLauncher` by default, or the `--config` file's folder) in Explorer, creating it if missing (no `settings.json` is created); an error is shown if it cannot be determined, created or opened (`MsgOpenConfigsFolderFailedFormat`).
- New strings `CheckExportStartAtLogon`, `TooltipOpenConfigsFolder`, `MsgOpenConfigsFolderFailedFormat`, `MsgExportDoneWithStartupFormat`, `MsgExportDoneStartupRemovedFormat`, `MsgStartupShortcutFailedFormat` in all 11 languages.
- Help (11 languages, `docs/` copy, footer 2026-12-05): name box, folder button, start at sign-in. No new screenshots.
- Tests: `StartupAndFolderTests` (argument parser, plan Create / Replace / Remove / None, name collisions, spelling-independent identity, temp folders only, settings folder rule, new strings in 11 languages, help footer, version in both places, XAML source guards). The watermark and the opaque fill are manual checks.

## 3.6.1.0 — drag between ScnLauncher windows fixed, file name from the first visible row, "Start the new configuration"

- **Crash fix (drag an icon from one ScnLauncher window to another):** the drag data held the `AppItemViewModel` object itself. Inside one process WPF passes the reference, but a drop in another process makes the target ask the source for the data, and WPF then tries to serialize the object with `BinaryFormatter`; `AppItemViewModel` is not serializable, so the source process threw a `SerializationException` inside `DoDragDrop` (unhandled: the source window crashed). The target received nothing, so its `Drop` placed nothing and never cleared the drop-position gap it had shown in `DragOver` (the white vertical bar); no `DragLeave` follows a drop, so the 3.3.1 leave timer did not run either. Same latent problem for row drags in Edit mode.
- **Drag data is now bytes, never objects:** icons carry UTF-8 JSON (`AppDragPayload`, format `ScnLauncher.AppItem.Json.v1`: version, source process id, name/path/kind) in a memory stream; rows carry only the source process id (`ScnLauncher.Row.v1`). In-window drags still move the dragged object itself. A drop into another ScnLauncher window adds the icon there and reports Move (default) or Copy (<kbd>Ctrl</kbd>); the source removes its icon only after `DoDragDrop` returned Move from another window. Foreign, broken, oversized or own-process payloads are refused; rows from another window are refused (no insertion line). `DoDragDrop` and every drop handler are wrapped so a failure never crashes and never removes anything.
- **Drop markers always cleared:** new `DropMarkerTracker` (Core): the gap and the row insertion line are cleared after a real `DragLeave` (250 ms, unchanged), on every `Drop` (handled or refused), when the window's own drag ends, on `Window.Deactivated`, and on the first mouse move with no drag running (a stray marker from an aborted drag disappears as soon as the mouse moves over the window).
- **Export config:** the proposed file name is the first visible row's name (`ExportRules.SuggestedFileName`: invalid characters become `_`, dots/spaces trimmed, Windows device names such as CON, NUL, COM1, LPT1 get a trailing `_`, at most 100 characters), made free with " (2)", " (3)"…; an unnamed or unusable row name falls back to the previous proposal (set name or `settings.json`). New **Start the new configuration** button: same checks and export as OK, then starts `ScnLauncher.exe --config "<new file>"` (not waited for; no "done" message in that case). New strings `ButtonStartNewConfig`, `MsgStartNewConfigFailedFormat` in all 11 languages.
- Help (11 languages, `docs/` copy): proposed name, Start button, dragging between windows.
- Tests: `DragAndExportTests` (payload round trip and refusals, row marker, marker cleanup, proposed names incl. Unicode, invalid characters, device names, collisions and fallback, launch arguments, new strings).

## 3.6.0.1 — Standard icon stored like the others

- Picking **Standard** in the Export config window now writes `"WindowIcon": "Cactus_Standard.ico"` in the exported file (`WindowIcons.ToSettingsValue` no longer maps Standard to null), so the exported shortcut's `IconLocation`, the window, the taskbar button and the tray icon use `Icons\Cactus_Standard.ico`.
- Unchanged fallback: a config with no or an empty `WindowIcon`, or whose icon file is missing or invalid, uses the icon embedded in ScnLauncher.exe; the icon list still selects Standard for such a config and for `Cactus_Standard.ico`.
- Tests: Standard round trip, resolution to the bundled file, exe-icon fallback for older configs.

## 3.6.0.0 — Export config window, launcher icons, one taskbar button per config, help light/dark switch

- **Export config window** (`Views/ExportDialog.cs`, code-only like `InputDialog`) replaces the plain Save As dialog: **File** (typed path or "..." Save As; prefilled with a free name in the folder of the running config, else Documents), **Icon** (bundled icons only, 24 px thumbnail + localized colour name; default = the running config's icon, else Standard) and **Remove the visible rows from the current configuration** (unchecked; disabled with a muted note and tooltip when every row is visible). On OK: a name without an extension gets `.json`; empty/invalid/folder names, a missing folder and the running config file are refused; an existing file is replaced only after a Yes/No confirmation (not asked twice after the "..." dialog already asked).
- **Export flow:** 1) write the JSON (with `WindowIcon`), 2) write the desktop `.lnk` (icon + AppUserModel properties), 3) only when both succeeded and the box is ticked, remove the exported rows (`ShellViewModel.RemoveShownRows`, guarded by `ExportRules.CanRemoveVisibleRows`: never when every row is visible); an active user set switches to All; the file is written with `SettingsStore.WriteAtomic` (works even when no remaining row has an icon). Edit mode is allowed.
- **Bundled icons:** `ScnLauncher/Icons/Cactus_<Colour>.ico` (Standard, Blue, Teal, Purple, Red, Orange, Gold, Pink, Brown, Slate; 16–256 px frames) are copied to `Icons\` next to the exe and installed; the installer script stops when `Icons\Cactus_Standard.ico` is missing from the Release output.
- **`WindowIcon` setting** (`AppSettings`, order 17, omitted when empty; Standard was not written in 3.6.0.0, it is written as `Cactus_Standard.ico` since 3.6.0.1): a file name in `Icons\`, a path relative to the exe folder or a local drive path to an `.ico` (≤ 2 MB). `WindowIcons.Resolve` (Core) ignores UNC, device and URL values and never throws; a bad value means the exe icon. Used for the exported shortcut's `IconLocation`, the window (`Window.Icon` + `WM_SETICON` at the system sizes), the taskbar button and the notification-area icon. Kept by every save and by `ScnLauncher.Cli.exe` edits.
- **One taskbar button per config:** `AppUserModelIds.For` (Core) gives `StephaneCROCHON.ScnLauncher` for the default settings file and `StephaneCROCHON.ScnLauncher.config.<32 hex of SHA-256 of the normalized path>` for any other file (never stored in the JSON). Set for the process at start-up (before any window), on the window (with relaunch command, name and icon, cleared on close) and on exported shortcuts (`IShellLinkW` + `IPropertyStore`, replacing `WScript.Shell`). The installer shortcuts carry the default ID.
- **Help (11 languages):** the Export config item now describes the window, the icon, the remove option and the taskbar buttons; a pill light/dark switch at the top right of every page (CSS variables, `prefers-color-scheme` by default, choice kept in `localStorage`, always light when printed); footer "Last updated: 2026-12-03". `docs/` updated as an exact copy.
- **Resources:** 18 new strings in all 11 languages (`LabelExportFile`, `LabelExportIcon`, `CheckExportRemoveRows`, `TipExportRemoveRowsBlocked`, `MsgExportFolderMissingFormat`, `MsgExportSameFile`, `MsgExportOverwriteFormat`, `MsgExportInvalidPathFormat`, `IconName<Colour>` × 10).
- Tests: `WindowIconsTests`, `AppUserModelIdsTests`, `ExportRulesTests` (remove-rows guard, path normalization, free file name), `WindowIcon` JSON round trip / omitted when Standard / older files / no ID in the JSON, CLI edit keeps `WindowIcon`, the `Icons` folder holds exactly the 10 icons with 7 frames each, icon-name keys, help toggle markup and guarded `localStorage`.

## 3.5.0.0 — first public release, Russian UI, help in 11 languages, GitHub Pages

- **Russian UI:** new `Properties/Resources.ru.resx` (all strings). `UiLanguage` now translates `ru` (Windows display language or `--lang ru`); it no longer falls back to English.
- **Translations completed:** the 16 strings added since 3.2 (Visible, Update/Save as new profile, Discard, unsaved changes, row colours, single click, export, error messages) are now translated in de, es, it, pt, nl, pl, ja and zh, so every language has every string.
- **Help in 11 languages:** new `help.ru.html`; de, es, it, pt, nl, pl, ja and zh now have the full content of EN/FR (sections 3.2 to 3.4, translated screenshot captions). The credit line links to every other language with UPPERCASE labels (`EN • FR • …`); footer "Last updated: 2026-12-01". The `--config` example uses `%USERPROFILE%\Documents\launcher.json`.
- **GitHub Pages:** `docs/` is an exact copy of `ScnLauncher/Help` (pages and images) plus `docs/index.html` (redirects to `help.en.html`) and `docs/.nojekyll`. Test `HelpFileTests.Docs_folder_is_an_exact_copy_of_Help_for_GitHub_Pages` keeps them in sync.
- **Installer:** Russian setup language; `OutputDir` is `Setup\output` (relative, ignored by git; override with `ISCC /O"<folder>"`); `Setup/history.txt` rewritten as a user-facing history.
- **Copy scripts:** `copy-debug-to-run-folder.bat` / `copy-release-to-run-folder.bat` take the destination folder as their first argument or from the `SCNLAUNCHER_RUN_DIR` environment variable (no built-in path).
- **First-start row opacity 50 %** (unchanged since 3.4.1.0, now confirmed and documented): a missing or unreadable settings file gives `SettingsStore.NewFile()` = 50 %; existing files keep their value (minimum 10 %). Help EN/FR now state it (the 9 other languages already did); test also covers the unreadable-file fallback.
- **Repo:** the raw icon sources `CactusIcon.pdn`, `CactusIcon256.pdn`, `CactusIconV2.pdn`, `CactusIconV2.bmp` and `CactusIconV2.jpg` were removed from the root.
- Tests: `LanguageTests` (ru translated), `HelpFileTests` (ru page, uppercase labels, one page per language, docs copy).


## 3.4.2.1 — `&bull;` after the help credit line

- Every help file (10 languages): the credit line now reads "Developed by S. CROCHON with Grok &bull; de &bull; es ..." (a `&bull;` between the credit and the first language link, same line). New test `HelpFileTests` checks the credit, the bullet, the links, the "Last updated" footer and that no image is embedded.

## 3.4.2.0 — UI language from Windows, `--lang`

- No in-app language picker (there was none; no setting is added). New `UiLanguage` (Core): the window follows the Windows display language (`CurrentUICulture`, parent chain) when ScnLauncher has a translation (en, fr, de, it, es, pt, zh, ja, nl, pl), otherwise English.
- `ScnLauncher.exe --lang <code>` / `--lang=<code>` (once, option and code case-insensitive, `_` accepted for `-`): en, fr, de, it, es, pt, zh-Hans, ja, ru plus the shipped extras nl, pl, zh. `ru` is accepted but has no translation (English). An unknown code starts in English with a warning (stderr when started from a console, otherwise a warning box). Usage line: `ScnLauncher.exe [--config <file>] [--lang <code>]`.
- `ScnLauncher.Cli.exe` stays English and has no `--lang` (usage error); its root help says so. Help EN/FR: "Language (3.4.2)" item.
- Tests: `LanguageTests` (new) + CLI help/usage checks.
## 3.4.1.0 — help links and images, 50 % first-run rows, "Flash on focus", brighter row-drop line

- **Help (all 10 languages):** the `dev-by` line under the title is translated and followed, on the same line, by links to the other languages' help files (ISO codes, alphabetical, `&bull;`). Footer = translated "Last updated: 2026-11-30" (ISO date, not a culture format). Images moved to `Help\images\`: `app-icon.png` (extracted from the former base64 data URI, same file for every language; no `data:image` left), `help-normal-mode.png` and `help-edit-mode.png` (`git mv`, same files, no new screenshots). The csproj `Help\**\*.png` content item and the `.iss` `recursesubdirs` already copy and install the subfolder.
- **Row opacity of a new settings file = 50 %:** `AppSettings.DefaultRowBackgroundOpacity = 50`, applied only by `SettingsStore.NewFile()` (used by `Load`, `TryLoadStrict` and `TryLoadReadOnly` when the file does not exist, so the GUI first run, a new `--config` file and a CLI-created file all start at 50). Not in `SetDefaults`/`OnDeserializing`: a stored file without the field (or 0, or under 10) is still raised to 10 by `Normalize`; stored values 10-100 are kept.
- **`LabelRaiseEffect`** = "Flash on focus" in the 10 resx (FR « Flash à l'activation », DE, ES, IT, JA, NL, PL, PT, ZH). Combo items and the Ctrl+Alt+Space hotkey unchanged.
- **Row-drag insertion line** uses the icon-gap look: shared resources `InsertMarkerBrush` (`#EEFFFFFF`) and `InsertMarkerThickness` (4 DIP) in `ShellWindow.xaml`, used by the icon gap (unchanged look) and both row insertion rectangles (were 3 px in the accent colour). `ShellViewModel.InsertLineBrush` removed. Drop logic unchanged.
- Test: `CoreTests.New_settings_file_starts_at_50_percent_row_opacity_existing_files_keep_their_value`.

## 3.4.0.0 — command line

- **Projects:** new `ScnLauncher.Core` (net48 library: `Models/Dtos.cs`, `Models/AppKind.cs`, `Services/SettingsStore.cs`, `Services/AppLauncher.cs`, `Services/StartupOptions.cs` moved with `git mv`, namespaces unchanged; new `Services/SettingsEditor.cs`), new `ScnLauncher.Cli` (net48 console exe, System.CommandLine 3.0.0, MIT), first test project `tests/ScnLauncher.Tests` (net48, xUnit). Root `Directory.Build.props` holds Version/AssemblyVersion/FileVersion 3.4.0.0 and the owner fields for all projects.
- **One `--config` implementation:** `StartupOptions.TryParse` (GUI, contract and messages unchanged) and the new `StartupOptions.TryExtract` (CLI: removes `--config` and returns the remaining arguments) share `TryAccept`. In the CLI `--config` is also declared on the root command for `--help` only. GUI usage error gets the hint line `StartupOptions.CliHint` ("For commands (list, add-app, …), use ScnLauncher.Cli.exe."); exit codes 2/3 unchanged (LC-5).
- **Commands:** `list` (`--rows`/`--apps`/`--sets`), `add-app`, `remove-app`, `add-row`, `remove-row` (`--confirm` when the row has apps; removes its id from every set's `HiddenRowIds`), `use-set` (`All` = built-in = `ActiveProfile` null), `launch` (`AppLauncher.StartInfo` = the GUI's click path; returns once started; JSON `fileName`, `pid` when known). References: row = GUID, name or "Row n" label (case-insensitive), `#n`; app = name pass then path pass, optional `--row`; ambiguity = exit 7 with candidates, never a guess.
- **Writes:** `SettingsStore.TryLoadReadOnly` (missing file = defaults, nothing created; invalid = exit 6, never overwritten); before the first write `<file>.bak` is (re)written; `SettingsStore.WriteAtomic` = temp file + `File.Replace` (or `File.Move` for a new file). A save that would leave no icons is refused (exit 4). Warning on stderr when the GUI is running and no `--config` was given.
- **GUI save** goes through the same atomic write.
- **JSON:** hand-written invariant writer (no System.Text.Json on net48), UTF-8 without BOM, `schemaVersion` 1, errors `{ "error": { "code", "message", "candidates"? } }`.
- **Installer:** `ScnLauncher.Cli.exe`, `.exe.config`, `ScnLauncher.Core.dll`, `System.CommandLine.dll` and its `System.*` dependencies installed in `{app}`.
- **Help** EN/FR "Command line (3.4)"; other help languages unchanged (EN/FR rule).

## 3.3.1.3 — row opacity minimum 10 %

- **Row opacity minimum 10 %:** `AppSettings.MinRowBackgroundOpacity = 10`. Row slider `Minimum="10"`; `ShellViewModel.RowBackgroundOpacity` setter and `FromSettings` clamp to 10-100; `SettingsStore.Normalize` raises any value below 10 (or missing/NaN) to 10 for every file loaded (default settings, `--config`, import). Upper bound unchanged. Reason: in the layered (AllowsTransparency) window a 0 % row is fully transparent, so it is not hit-testable and the right-click that opens Edit mode never reached it. Help EN/FR updated; no new screenshots.

## 3.3.1.2 — export visible rows only, new help screenshots

- **Export config, visible rows only:** `App.SnapshotForExport` now calls `ConfigExport.KeepOnlyRows(settings, ids of rows with IsShown)`. Hidden rows are dropped from `Groups`; only the active user set is kept, with an empty `HiddenRowIds`; a built-in active set (All) exports no user set. Opening the file shows the same rows in normal and edit mode.
- **Help screenshots:** `help-normal-mode.png` and `help-edit-mode.png` retaken from `test.json` (3 rows), shared by all help languages.

## 3.3.1.1 — export shortcut name, culture rule

- **Export shortcut name:** `ConfigExport.ShortcutBaseName(file)` = file name without extension and `ShortcutPathFor(file, folder)` = `UniqueShortcutPath(folder, base)`, so `MyConfig.json` → `MyConfig.lnk`, then `MyConfig (2).lnk`, `MyConfig (3).lnk`… The 3.3.1.0 code already produced this name; the helper makes it explicit and testable.
- **Culture audit (rule: UI = CurrentCulture, storage/JSON/CLI = InvariantCulture, tests set their culture):**
  - Fixed: opacity labels used binding `StringFormat` (WPF formats with the element `Language`, en-US by default, not the user's culture) → `BackgroundOpacityText` / `RowBackgroundOpacityText` formatted with `CultureInfo.CurrentCulture`.
  - Fixed: `ColorText.Format` (`#RRGGBB`, stored) → `ToString("X2", CultureInfo.InvariantCulture)`.
  - Fixed: `StartsWith("::")` in `AppKinds.Resolve` and `AppItemViewModel.FromShell` was culture-sensitive → `StringComparison.Ordinal`.
  - OK as is: settings JSON (`DataContractJsonSerializer`, invariant by design), colour parsing (`NumberStyles.HexNumber` + `InvariantCulture`), `--config` parsing (ordinal), UI `string.Format` of localized messages (CurrentCulture, string/int arguments only), `Guid`/`Version`/enum `ToString`.

## 3.3.1.0 — empty slot fix, raise effect on activation, transparent rows, desktop shortcut, owner

- **Empty slot fix (root cause):** the "empty entry" was the drop-position gap (`AppItemViewModel.Gap()`), not a saved entry: the real settings.json has no empty entry, and gaps are filtered out by `GroupViewModel.ToDto`. `ShowGap` inserts it on `DragOver`; it was removed only on drop, at the end of an internal icon drag, or when the gap moved. An Explorer drag that left a row without dropping (moved off the row, dropped on a non-drop area, or Esc) left it in place, and `RemoveAppCommand` ignored gaps. Now: row `DragLeave` clears the gap and the row insertion line after 250 ms unless a new `DragOver` arrived; any mouse press clears a leftover gap; the trash button clears a gap. `SettingsStore.Normalize` drops entries with a blank `Path` on load; missing-target entries are kept and the trash button deletes them (as before).
- **Raise effect on every activation:** `WM_ACTIVATE` (active/click-active) plays the effect unless the window losing activation belongs to this process (own dialogs). `PlayRaiseEffect` is shared with the hotkey path and ignores calls within 600 ms, so Ctrl+Alt+Space plays it once. The taskbar `FlashWindowEx` stays on the hotkey/tray path only.
- **Wording:** `LabelAskRestoreDesktopIcons` = "Ask to show desktop icons again when closing" / « Demander à réafficher les icônes du bureau à la fermeture »; same `AskRestoreDesktopIcons` key and behaviour (3.2.1 `Window_Closing` order unchanged).
- **Export config:** `.lnk` on `Environment.SpecialFolder.Desktop` (`ConfigExport.ShortcutFolder`, falls back to the JSON folder), unique name via `ConfigExport.UniqueShortcutPath` (` (2)`, ` (3)`…). JSON location unchanged.
- **Rows:** `RowChrome` background is `Transparent` (was `#99282828`, hover `#BB333333`); hover is a light `#1FFFFFFF`. Opacity 0 = fully transparent; above 0 = `RowTint`.
- **Owner:** `Copyright (c) 2026 Stéphane CROCHON` in `LICENSE`, csproj `Authors`/`Company`/`Copyright` = `Stéphane CROCHON`, installer `MyAppPublisher`. Every help page shows "Developed by S. CROCHON with Grok" in small text under the title.
- Help: 3.3.1 section (EN/FR); no help page ever mentioned Enter to launch, so nothing to remove.

## 3.3.0.0 — --config, export config, single-click launch

- **`--config <file>`:** `StartupOptions.TryParse(args, out options, out error)` (isolated, so a later version can swap in System.CommandLine) accepts `--config PATH` and `--config=PATH` (case-insensitive) and resolves relative paths against the current directory. A missing value, a repeated `--config`, a value starting with `--` or any unknown argument → usage line `Usage: ScnLauncher.exe [--config <file>]` on the console (`ConsoleOutput`: redirected stderr, else the parent console via `AttachConsole`), else a message box; exit code 2, no UI.
- **`SettingsStore(path)`:** `ActivePath` is per process (`DefaultPath` when no `--config`). `TryLoadStrict` for `--config`: valid file → loaded; invalid/unreadable file → error message, exit code 3, file untouched; missing file → defaults, parent folder created at startup (error + exit 3 if impossible), file created on the first successful save. `Save` keeps the "no icons, no write" safety. The default path keeps the silent fallback. No single-instance lock (unchanged).
- **Export config** (settings row): `SaveFileDialog` (JSON filter, folder of the active config, name = active set or `settings.json`), writes `App.SnapshotForExport()` (visibility draft included, via `WriteTo(s, includeDraft: true)`) with the same JSON format, then `ConfigExport.CreateShortcut` creates `<same base name>.lnk` in the same folder (target = `ScnLauncher.exe`, arguments `--config "<full path>"`, working directory = exe folder, icon = exe). Shortcut failure is reported and the JSON is kept. The running process does not switch files.
- **Single-click launch:** `AppSettings.LaunchOnSingleClick` (bool, default false, `EmitDefaultValue = false`) + check box "Launch with a single click" / « Lancer avec un simple clic ». Single-click mode: first click launches in normal mode, no icon drag in normal mode, the second click of a double-click does nothing. Double-click mode: unchanged. Edit mode: clicks never launch (fix). Explorer drops work in every mode.
- New UI strings in English and French only.

## 3.2.1.0 — exit question Yes/No/Cancel, row-drag insertion line

- **Exit question Yes / No / Cancel:** `MsgRestoreDesktopIcons` now uses `MessageBoxButton.YesNoCancel` (owner = the launcher window). Yes = show desktop icons then exit; No = exit, icons stay hidden; Cancel = `e.Cancel = true`, the app keeps running.
- **Fix `Window_Closing`:** the question is asked FIRST, before any teardown. Previously the raise hotkey was unregistered and `Persist` ran before the question, so a Cancel would have left the app without Ctrl+Alt+Space. Now only a non-Cancel answer persists, unregisters the hotkey, restores icons on Yes and lets the window close.
- **Row-drag insertion line:** dragging a row grip in Edit mode shows a 3-px line in the Windows accent colour before the row under the mouse (upper half) or after it (lower half; after the last row too). Cleared on drop, `DragLeave` and when the drag ends or is cancelled. `MoveGroup` is replaced by `MoveGroupTo(row, index)` which inserts at that index (`ObservableCollection.Move`).

## 3.2.0.0 — visibility draft, profile buttons, background colours

- **Visible check boxes:** a `Visible` check box beside each row name (Edit mode only) replaces the settings-row check list. The check boxes are a draft: unchecked rows are dimmed (0.45) and `HiddenRowIds` change only with **Update profile** (disabled for *All* or when nothing changed) or **Save as new profile** (name dialog, trimmed empty names rejected, duplicates get ` (2)`, ` (3)`…, case-insensitive, *All* included). **New** is replaced by these buttons; Rename and Delete stay.
- **Unsaved changes prompt:** leaving Edit mode or switching the set (combo or tray) with a dirty draft asks *Discard* / *Cancel* (`DiscardDialog`). Discard reverts to the saved set; Cancel keeps the set and the draft. `Persist` writes saved sets only, never the draft.
- **Colours:** window background colour (normal mode only; Edit mode keeps `#55202020` + white border) and row background colour + **row opacity** slider (both modes, drawn between the row chrome and the icons). Standard Windows colour dialog, RGB only. New optional fields `BackgroundColor`, `RowBackgroundColor` (`#RRGGBB`, default `#202020`) and `RowBackgroundOpacity` (default 0), all `EmitDefaultValue = false`.
- **Wording:** `LabelAskRestoreDesktopIcons` = "Restore desktop icons when closing" / « Réafficher les icônes du bureau à la fermeture » (still ask-on-exit).
- **Help:** `Help/help-normal-mode.png` and `Help/help-edit-mode.png` shown in all help pages (captions in French for `help.fr.html`, English elsewhere); new 3.2 section in `help.en.html` and `help.fr.html`.

## 3.1.0.2 — MIT license and owner fields

- Added an MIT license (`LICENSE` at the solution root, shown by the installer): Copyright (c) 2026 Stéphane CROCHON + Grok.
- Owner fields set to `Stéphane CROCHON + Grok`: assembly `Authors`, `Company` and `Copyright`; installer `AppPublisher`, `AppCopyright`, `VersionInfoCompany` and `VersionInfoCopyright`.
- No functional change (tray icon and everything else unchanged).

## 3.1.0.1 — new application icon and installer change history

- Replaced the application icon with `CactusIconV2` (sources at the solution root: `.ico`, `.png`, `.bmp`, `.jpg`, `.pdn`). `ScnLauncher.ico` — used by the exe, the window, the tray icon (taken from the exe) and the installer (`SetupIconFile`) — was updated from that `.ico`.
- The help pages (all 10 languages) now show the icon next to the title, embedded as a PNG data URI, so no extra file is needed.
- The installer shows a change-history page before the destination folder (`InfoBeforeFile`), generated from this file as `Setup\history.txt`.

## 3.1.0.0 — visible-row selector and tray icon

Visible-row selector only (full per-icon profiles are out of scope). All new fields are optional; 3.0 and 2.x files load unchanged.

- **Row ids:** `GroupDto.Id` (GUID string), generated on load when missing and saved from then on.
- **Named sets:** `AppSettings.Profiles` = list of `{Name, HiddenRowIds}` and `AppSettings.ActiveProfile` (name). Sets store the HIDDEN row ids, so rows added later are visible in every set. Built-in "All" set (localized, not stored) shows every row and cannot be renamed, deleted or edited. Hidden ids of deleted rows are dropped on save.
- **Settings row:** set combo + New / Rename / Delete buttons (name dialog, duplicate names get a " (2)" suffix, delete asks for confirmation) and a check list of row names (checked = visible; uses the row name or "Row n").
- **Normal mode** shows only the rows of the active set; **Edit mode** shows all rows, with hidden ones dimmed, so they stay editable.
- **Tray icon (new):** the app had no notification-area icon, so one was added to switch sets from the tray (WinForms `NotifyIcon`, part of .NET Framework, no extra DLL): Show ScnLauncher (also double-click, with the 3.0 raise effect), the list of sets (checked = active), Help, Exit. No hotkeys for sets (user decision).
- 12 new UI strings localized in the 10 languages; help files (10 languages) gained a "Visible rows and tray icon (3.1)" section.
## 3.0.0.0 — settings row, raise effect, desktop icons, folders and shell items, row names

All new settings fields are optional: 2.x files load unchanged (missing values = previous behaviour), and new files stay readable.

- **Raise effect:** when `Ctrl+Alt+Space` brings the window to the front, a ~600 ms effect plays in the Windows accent colour: border pulse (default, 2 pulses), background flash, or off. If the window could not take the focus, the taskbar button also flashes (`FlashWindowEx`). Setting `AppSettings.RaiseEffect` = `Pulse` / `Flash` / `Off`. No always-on outline was added.
- **Settings row:** a row under the edit bar, visible only in Edit mode; the normal compact look is unchanged.
- **Background opacity:** slider 0-100 % (step 5) for the window background in normal mode; icons and labels stay opaque. `AppSettings.BackgroundOpacity`, default 0 = previous fully transparent look.
- **Icon alignment:** left / center / right buttons, applied to every row. `AppSettings.Alignment`, default Left.
- **Desktop icons:** "Show desktop icons" check box toggles Windows desktop icons (`WM_COMMAND 0x7402` to `SHELLDLL_DefView`, state read from the `SysListView32` visibility; the window is found again on every call, so it survives an Explorer restart). Not restored on exit; optional "Ask on exit" (`AppSettings.AskRestoreDesktopIcons`) asks whether to show them again when they are hidden. The check box state is Windows state and is not saved.
- **Folders and shell items:** folders can be dropped (opened with Explorer, folder icon). Virtual items such as Recycle Bin or This PC are read from the "Shell IDList Array" drop format and stored as `shell:::{CLSID}`; launched with `explorer.exe`, icon from the PIDL. `AppDto.Kind` (`Folder` / `Shell`, omitted for files) is optional and inferred from the path when absent.
- **Drop effect:** drops from Explorer or the desktop now report Copy (or Link) instead of Move, so the source is never moved; only a reference is stored.
- **Row names:** in Edit mode a text box above each row edits `GroupDto.Name` (Enter or focus loss commits, Esc cancels; placeholder "Row n" when empty). New rows start with an empty name.
- 15 new UI strings localized in the 10 languages; help files (10 languages) gained a "Edit-mode settings (3.0)" section.
## 2.2.0.0 — .NET Framework 4.8 (no runtime download)

- Target framework `net9.0-windows` → `net48` (built into Windows 10 1903+ and every Windows 11), `LangVersion` latest, `ImplicitUsings` disabled (all files already had explicit usings).
- `SettingsStore` now uses `DataContractJsonSerializer` (built in, no extra DLL) instead of System.Text.Json. DTOs carry `[DataContract]`/`[DataMember]`; defaults are set in `[OnDeserializing]` because the serializer does not run constructors. Missing members are normalized (no null lists or strings).
- Settings compatibility verified with a 2.0.1.3 `settings.json` and with a legacy file containing a `Windows` array and a `Store` field (migrated as before: first window's position, all windows' rows appended). Unknown fields are still ignored. The legacy array is read into an internal member and never written back. Note: property names are matched case-sensitively (2.0.x always wrote PascalCase names).
- `AppLauncher` and `HelpService` already set `UseShellExecute = true` explicitly (default differs between .NET and .NET Framework): unchanged.
- Installer: source folder `bin\Release\net48`; the .NET 9 Desktop Runtime check and download prompt were removed. A light check for .NET Framework 4.8 (registry `Release` ≥ 528040) only shows a message on very old Windows 10.
- Batch copy scripts and READMEs point to `net48`.
## UI localization and 2.0.1.3

All user-visible UI strings are now in resource files, so the interface follows the Windows UI language (English fallback).

- Moved hardcoded tooltips and labels out of `ShellWindow.xaml`: Add row, Exit Edit mode, Delete row, Drag to reorder row, and the edit-bar version format (`EDIT · v{0}`).
- The grip-hit test in `ShellWindow.xaml.cs` now compares against `Resources.TooltipDragReorderRow` instead of the English literal. Launch errors use a localized message-box title (`MsgErrorTitle`).
- Existing keys (`LabelEditMode`, `MenuHelp`, `MenuExit`) are unchanged in meaning. New satellite `.resx` files: `de`, `es`, `it`, `pt`, `nl`, `pl`, `ja`, `zh` (`zh` is the parent culture, so `zh-CN` and `zh-TW` fall back to it). French remains in `Resources.fr.resx`.
- `Resources` stays `public` (`PublicResXFileCodeGenerator`). Version bumped to 2.0.1.3.


## Single window (follow-up)

The app now has exactly one launcher window.

- Removed `AddWindowCommand`, the "New window" edit-bar button, `RequestAddWindow`, `App.OpenWindow` as a multi-window API, and the `_windows` list.
- The former "Close this window" command is now `ExitCommand` (localized tooltip `MenuExit`: Exit / Quitter). It closes the window and shuts the application down. **Alt+F4** and the taskbar close still work, as before.
- Removed window ids (`Id` on the view-model and on the old window DTO) and `WindowDto` as a persisted type.
- `AppSettings` now holds `Left`, `Top`, `LeftRatio`, `TopRatio`, `Groups`, `ScreenWidth`, and `ScreenHeight` directly. Saves no longer write a `Windows` array.
- **Backward compatibility:** on load, if the JSON still has a `Windows` array, the first window supplies the position, and the groups of every window are appended in order so no shortcut is lost. The next save writes the new flat format. Unknown fields such as a legacy `Store` property are still ignored. A `LegacyWindowDto` exists only inside `SettingsStore` for this migration.
- Help files (all 10 languages) and both README copies no longer describe multiple windows.
- `Resources` stays `public` (`PublicResXFileCodeGenerator`) so XAML `{x:Static}` bindings keep working.


## Origin — refactored copy of CactusLauncher

The original CactusLauncher project was not modified.

## Renames

- Solution / project: `CactusLauncher` → `ScnLauncher` (paths `ScnLauncher.sln` and `ScnLauncher\ScnLauncher.csproj`).
- Namespaces, `x:Class`, resource manager name (`ScnLauncher.Properties.Resources`), window title, and assembly name: all `ScnLauncher`.
- Settings folder: `%AppData%\ScnLauncher\settings.json`.
- Application icon: `Cactus.ico` → `ScnLauncher.ico` (project and csproj references updated). Paint.NET sources `CactusIcon.pdn` and `CactusIcon256.pdn` were kept at the solution root with their original names.
- In-memory drag-and-drop format names: `CactusApp` / `CactusRow` → `ScnLauncherApp` / `ScnLauncherRow`.
- Batch scripts now point at `ScnLauncher\bin\{Debug|Release}\net9.0-windows` (relative to the solution folder) and copy to a portable run folder. The echo line no longer refers to the undefined `%CFG%` / `%SRC%` variables.
- Solution and project GUIDs were kept.

The dumped sources already used `namespace ScnLauncher.*` in most `.cs` files while usings, XAML, the resource manager, and the `.sln` project path still said `CactusLauncher`. Those references are now consistent.

## Removed features and code

- User / shared (machine) settings switch was removed entirely:
  - `StoreKind` enum and the `Store` property on `AppSettings`
  - `%ProgramData%` / admin write path, `SettingsStore.SwitchTo`, `LoadFrom`, `PathFor`, `Current`, and the unused `StoreSwitchResult` enum
  - `SwitchStoreCommand`, `RequestSwitchStore`, `App.SwitchStore`, and the edit-bar button ("User / machine settings")
  - Resource strings: `MsgSettingsAlreadyExistAt`, `MsgSettingsAlreadyExists`, `MsgSettingsNoWritePermission`, `MsgSwitchedTo`, `MsgSwitchSettings`, `MsgSwitchSettingsLocation`
- Unused Visual Studio application-settings files: `Properties/Settings.settings` and `Properties/Settings.Designer.cs` (and their csproj entries). Nothing referenced `Settings.Default`.
- Unused usings, including several leftover ones in `ShellViewModel` (`System.Diagnostics.Metrics`, `System.Runtime.Intrinsics.X86`, `System.Security.Policy`, `System.Threading`, `System.Windows.Media.Media3D`, and an unused `Views` import) and unused `System.Configuration` / `System.Data` usings in `App.xaml.cs`.
- Settings-related `using Lang = ...` aliases that only served the removed store-switch UI.

JSON loading still uses `System.Text.Json` with `PropertyNameCaseInsensitive = true`. Unknown properties are ignored by default, so older `settings.json` files that still contain a `Store` field load normally.

Existing CactusLauncher settings under `%AppData%\CactusLauncher` or `%ProgramData%\CactusLauncher` are **not** copied automatically. Copy `settings.json` into `%AppData%\ScnLauncher` if you want to keep a previous layout.

## Additions

- `Help\help.{lang}.html` for: `fr`, `en`, `de`, `es`, `it`, `pt`, `nl`, `pl`, `ja`, `zh`. Copied to the output directory (`CopyToOutputDirectory` = `PreserveNewest`).
- Help describes only features present in the code: adding and launching shortcuts, arranging rows and windows, where settings are stored, and keyboard/mouse tips (`Ctrl+Alt+Space`, double-click, right-click to edit, drag-and-drop, F1).
- **F1** (always) and a Help button in the edit bar open the help file matching `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName`, falling back to English. There was no existing context menu (right-click on a row enters Edit mode); Help was added as F1 plus the edit-bar button.
- Localized menu/tooltip label `MenuHelp` in `Resources.resx` (Help) and `Resources.fr.resx` (Aide), plus `Resources.Designer.cs`.
- The existing `LabelEditMode` resource is now bound in the edit bar (so the French UI shows "Mode éditeur" instead of the hardcoded English "Edit Mode").
- `Services/HelpService.cs` opens the HTML file with the default browser.

## What was left unchanged

- Version `2.0.1.2`, target `net9.0-windows`, MVVM structure, launch/icon/shortcut behavior, auto-save rules, and the screen-size TODO in `ShellViewModel`.
- DTO fields `LeftRatio`, `TopRatio`, `ScreenWidth`, and `ScreenHeight` (used by that planned placement logic, not wired yet).
