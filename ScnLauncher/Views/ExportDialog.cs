using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScnLauncher.Services;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher.Views
{
    /// <summary>Choices made in the Export config window (3.6).</summary>
    public sealed class ExportChoice
    {
        internal ExportChoice(string path, string iconFile, bool removeRows, bool start, bool startAtLogon)
        {
            Path = path;
            IconFile = iconFile;
            RemoveRows = removeRows;
            Start = start;
            StartAtLogon = startAtLogon;
        }

        /// <summary>3.7: "Start this configuration when I sign in to Windows" is checked (create/replace the Startup shortcut); unchecked removes this config's Startup shortcut if any.</summary>
        public bool StartAtLogon { get; }

        /// <summary>3.6.1: "Start the new configuration" was clicked: start it once the export succeeded.</summary>
        public bool Start { get; }

        /// <summary>Full path of the JSON file to write.</summary>
        public string Path { get; }

        /// <summary>Bundled icon file name (for example <c>Cactus_Blue.ico</c>); Standard = <c>Cactus_Standard.ico</c> (3.6.0.1).</summary>
        public string IconFile { get; }

        /// <summary>Remove the visible rows from the current configuration after a successful export.</summary>
        public bool RemoveRows { get; }
    }

    /// <summary>
    /// Export config window (3.6): target file (typed, or "..." Save As), icon of the exported launcher
    /// (bundled icons only) and "Remove the visible rows" (unchecked; disabled when every row is visible).
    /// Code-only, like <see cref="InputDialog"/>.
    /// </summary>
    public static class ExportDialog
    {
        sealed class IconItem
        {
            public IconItem(WindowIconEntry entry, string label) { Entry = entry; Label = label; }
            public WindowIconEntry Entry { get; }
            public string Label { get; }
        }

        /// <summary>Shows the window; returns the choices, or null when cancelled.</summary>
        /// <param name="owner">Owner window (centered on it).</param>
        /// <param name="activeConfigPath">Settings file used by this process (refused as target).</param>
        /// <param name="setName">Active user set name, or null (default file name when no row name is usable).</param>
        /// <param name="firstVisibleRowName">3.6.1: name of the first visible row, proposed as the file name.</param>
        /// <param name="exeDir">Folder of ScnLauncher.exe (bundled icons).</param>
        /// <param name="currentIconPath">Resolved icon of the running config, or null (selects Standard).</param>
        /// <param name="canRemoveRows">False when every row is visible: the check box is disabled.</param>
        /// <param name="startupShortcuts">3.7: shortcuts already in the per-user Startup folder (read once); the sign-in check box starts checked when one of them starts the chosen file.</param>
        public static ExportChoice? Show(Window owner, string activeConfigPath, string? setName, string? firstVisibleRowName, string exeDir, string? currentIconPath, bool canRemoveRows,
            System.Collections.Generic.IReadOnlyList<StartupShortcutInfo> startupShortcuts)
        {
            // File
            string folder = "";
            try { folder = Path.GetDirectoryName(activeConfigPath) ?? ""; } catch (Exception) { folder = ""; }
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var initial = ExportRules.SuggestedExportPath(folder, firstVisibleRowName, ConfigExport.DefaultFileName(setName));

            var fileBox = new TextBox { Text = initial, MinWidth = 340, Margin = new Thickness(0, 0, 6, 8), VerticalContentAlignment = VerticalAlignment.Center };
            var browse = new Button { Content = "...", MinWidth = 32, Margin = new Thickness(0, 0, 0, 8), ToolTip = Lang.ButtonExportConfig };
            string? confirmedOverwrite = null;

            // Icon
            var combo = new ComboBox { Margin = new Thickness(0, 0, 0, 8), MinWidth = 200, HorizontalAlignment = HorizontalAlignment.Left };
            var fallbackStandard = Path.Combine(exeDir, "ScnLauncher.ico");
            var wanted = WindowIcons.BundledFileFor(currentIconPath, exeDir);
            foreach (var entry in WindowIcons.Available(exeDir))
            {
                var label = Lang.ResourceManager.GetString(entry.NameKey, Lang.Culture) ?? entry.File;
                var thumbPath = entry.Path ?? (entry.IsStandard && File.Exists(fallbackStandard) ? fallbackStandard : null);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var frame = thumbPath == null ? null : WindowIconSetter.LoadIconFrame(thumbPath, 32);
                row.Children.Add(new Image { Source = frame, Width = 24, Height = 24, Margin = new Thickness(0, 1, 8, 1), SnapsToDevicePixels = true });
                row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
                var item = new ComboBoxItem { Content = row, Tag = new IconItem(entry, label) };
                AutomationLabel(item, label);
                combo.Items.Add(item);
                if (string.Equals(entry.File, wanted, StringComparison.OrdinalIgnoreCase)) combo.SelectedItem = item;
            }
            if (combo.SelectedIndex < 0 && combo.Items.Count > 0) combo.SelectedIndex = 0;

            // Remove the visible rows
            var remove = new CheckBox
            {
                Content = Lang.CheckExportRemoveRows,
                IsChecked = false,
                IsEnabled = canRemoveRows,
                Margin = new Thickness(0, 4, 0, 4)
            };
            TextBlock? note = null;
            if (!canRemoveRows)
            {
                remove.ToolTip = Lang.TipExportRemoveRowsBlocked;
                ToolTipService.SetShowOnDisabled(remove, true);
                note = new TextBlock
                {
                    Text = Lang.TipExportRemoveRowsBlocked,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 440,
                    Foreground = SystemColors.GrayTextBrush,
                    Margin = new Thickness(20, 0, 0, 8)
                };
            }

            // 3.7: start when I sign in (per-user Startup folder). Unchecked unless a Startup shortcut already starts this file.
            var logon = new CheckBox
            {
                Content = Lang.CheckExportStartAtLogon,
                IsChecked = false,
                Margin = new Thickness(0, 0, 0, 4)
            };
            void RefreshLogon()
            {
                logon.IsChecked = ExportRules.TryNormalizePath(fileBox.Text, out var p) && StartupShortcutPlan.IsStartupEnabled(p, startupShortcuts);
            }
            fileBox.TextChanged += (_, __) => RefreshLogon();
            RefreshLogon();

            var start = new Button { Content = Lang.ButtonStartNewConfig, MinWidth = 80, Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(0, 0, 8, 0) };
            var ok = new Button { Content = Lang.ButtonOK, IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = Lang.ButtonCancel, IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            buttons.Children.Add(start);
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);

            var grid = new Grid { Margin = new Thickness(12) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < 6; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var fileLabel = new Label { Content = Lang.LabelExportFile, Target = fileBox, Padding = new Thickness(0), Margin = new Thickness(0, 3, 10, 8) };
            var iconLabel = new Label { Content = Lang.LabelExportIcon, Target = combo, Padding = new Thickness(0), Margin = new Thickness(0, 6, 10, 8) };
            Place(grid, fileLabel, 0, 0);
            Place(grid, fileBox, 0, 1);
            Place(grid, browse, 0, 2);
            Place(grid, iconLabel, 1, 0);
            Place(grid, combo, 1, 1, 2);
            Place(grid, remove, 2, 0, 3);
            Place(grid, logon, 3, 0, 3);
            if (note != null) Place(grid, note, 4, 0, 3);
            Place(grid, buttons, 5, 0, 3);

            var w = new Window
            {
                Title = Lang.ButtonExportConfig,
                Content = grid,
                SizeToContent = SizeToContent.WidthAndHeight,
                MinWidth = 480,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Owner = owner
            };

            browse.Click += (_, __) =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Title = Lang.ButtonExportConfig,
                    Filter = "JSON (*.json)|*.json",
                    DefaultExt = ".json",
                    AddExtension = true,
                    OverwritePrompt = true
                };
                if (ExportRules.TryNormalizePath(fileBox.Text, out var current))
                {
                    var dir = Path.GetDirectoryName(current);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                    dlg.FileName = Path.GetFileName(current);
                }
                if (dlg.ShowDialog(w) != true) return;
                fileBox.Text = dlg.FileName;
                // The Save As dialog already asked about an existing file: do not ask twice.
                confirmedOverwrite = File.Exists(dlg.FileName) ? dlg.FileName : null;
            };

            string? resultPath = null;
            bool startAfter = false;
            void Accept(bool startIt)
            {
                if (!ExportRules.TryNormalizePath(fileBox.Text, out var full) || Directory.Exists(full))
                {
                    MessageBox.Show(w, string.Format(Lang.MsgExportInvalidPathFormat, fileBox.Text.Trim()), Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                var dir = Path.GetDirectoryName(full) ?? "";
                if (dir.Length == 0 || !Directory.Exists(dir))
                {
                    MessageBox.Show(w, string.Format(Lang.MsgExportFolderMissingFormat, dir), Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                if (ExportRules.SameFile(full, activeConfigPath))
                {
                    MessageBox.Show(w, Lang.MsgExportSameFile, Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                if (File.Exists(full) && !ExportRules.SameFile(full, confirmedOverwrite)
                    && MessageBox.Show(w, string.Format(Lang.MsgExportOverwriteFormat, full), Lang.ButtonExportConfig,
                        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;
                resultPath = full;
                startAfter = startIt;
                w.DialogResult = true;
            }
            ok.Click += (_, __) => Accept(false);
            start.Click += (_, __) => Accept(true);
            w.Loaded += (_, __) => { fileBox.Focus(); fileBox.SelectAll(); };

            if (w.ShowDialog() != true || resultPath == null) return null;
            var picked = (combo.SelectedItem as ComboBoxItem)?.Tag as IconItem;
            return new ExportChoice(resultPath, WindowIcons.ToSettingsValue(picked?.Entry.File), canRemoveRows && remove.IsChecked == true, startAfter, logon.IsChecked == true);
        }

        static void Place(Grid grid, UIElement e, int row, int col, int span = 1)
        {
            Grid.SetRow(e, row);
            Grid.SetColumn(e, col);
            if (span > 1) Grid.SetColumnSpan(e, span);
            grid.Children.Add(e);
        }

        static void AutomationLabel(ComboBoxItem item, string label)
        {
            System.Windows.Automation.AutomationProperties.SetName(item, label);
            TextSearch.SetText(item, label);
        }
    }
}
