using System;
using System.IO;
using System.Linq;
using System.Windows;
using ScnLauncher.Models;
using ScnLauncher.Services;
using ScnLauncher.ViewModels;
using ScnLauncher.Views;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : System.Windows.Application
    {
        /// <summary>Exit code for a bad command line (usage printed).</summary>
        const int ExitUsage = 2;
        /// <summary>Exit code when the <c>--config</c> file cannot be used.</summary>
        const int ExitConfig = 3;

        SettingsStore _store = new();
        ShellWindow? _window;
        TrayIcon? _tray;
        AppSettings _settings = new();
        string _appId = AppUserModelIds.Default;
        string? _iconPath;
        WindowIconSetter? _windowIcon;

        void App_Startup(object sender, StartupEventArgs e)
        {
            // 3.3: --config; 3.4.2: --lang. Parsing is isolated in StartupOptions.
            if (!StartupOptions.TryParse(e.Args, out var options, out var error))
            {
                var text = error + System.Environment.NewLine + StartupOptions.Usage + System.Environment.NewLine + StartupOptions.CliHint;
                if (!ConsoleOutput.TryWriteError(text))
                    MessageBox.Show(text, "ScnLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(ExitUsage);
                return;
            }

            // 3.4.2: UI language = Windows display language (English when not translated), or --lang.
            var culture = UiLanguage.Resolve(options.Language, System.Globalization.CultureInfo.CurrentUICulture, out var langWarning);
            System.Threading.Thread.CurrentThread.CurrentUICulture = culture;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culture;
            if (langWarning != null && !ConsoleOutput.TryWriteError(langWarning))
                MessageBox.Show(langWarning, "ScnLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);

            _store = new SettingsStore(options.ConfigPath);
            // 3.12 (SL-EMPTY-HINT, spec R16): no settings file yet = first start; the window goes to the top centre.
            bool firstRun;
            try { firstRun = !File.Exists(_store.ActivePath); } catch (Exception) { firstRun = false; }
            if (_store.IsCustomPath)
            {
                var result = _store.TryLoadStrict(out _settings, out var loadError);
                if (result != SettingsLoadResult.Ok)
                {
                    var format = result == SettingsLoadResult.FolderError ? Lang.MsgConfigFolderErrorFormat : Lang.MsgConfigLoadErrorFormat;
                    MessageBox.Show(string.Format(format, _store.ActivePath, loadError), "ScnLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
                    Shutdown(ExitConfig);
                    return;
                }
            }
            else
                _settings = _store.Load();

            // 3.6: own AppUserModelID per config file (own taskbar button), set before any window or tray icon.
            var exe = ConfigExport.ExePath;
            var exeDir = Path.GetDirectoryName(exe) ?? AppDomain.CurrentDomain.BaseDirectory;
            _appId = AppUserModelIds.For(_store.IsCustomPath ? _store.ActivePath : null, SettingsStore.DefaultPath);
            Native.ShellProperties.SetProcessAppId(_appId);
            // 3.6: icon of this config (window, taskbar, tray); null = exe icon.
            _iconPath = WindowIcons.Resolve(_settings.WindowIcon, exeDir);

            var vm = ShellViewModel.FromSettings(_settings);
            vm.SetActiveConfigPath(_store.ActivePath);
            vm.Changed += Persist;
            vm.RequestExit += () => _window?.Close();
            _window = new ShellWindow(vm) { FirstRun = firstRun };
            _windowIcon = new WindowIconSetter(_window, _iconPath);
            var isDefault = _appId == AppUserModelIds.Default;
            var config = _store.ActivePath;
            _window.SourceInitialized += (_, __) => Native.ShellProperties.SetWindowProperties(
                new System.Windows.Interop.WindowInteropHelper(_window).Handle, _appId,
                isDefault ? null : AppUserModelIds.RelaunchCommand(exe, config),
                isDefault ? null : AppUserModelIds.RelaunchDisplayName(config),
                isDefault ? null : WindowIcons.ShortcutIconLocation(exe, _iconPath));
            _window.Closing += (_, args) =>
            {
                // Clear the window's AppUserModel properties before it is destroyed (MS docs); best effort.
                if (!args.Cancel) Native.ShellProperties.SetWindowProperties(new System.Windows.Interop.WindowInteropHelper(_window).Handle, null, null, null, null);
            };
            _window.Closed += (_, __) => { _tray?.Dispose(); _windowIcon?.Dispose(); Shutdown(); };
            _window.Show();
            _tray = new TrayIcon(_window, vm, _iconPath);
        }

        /// <summary>Resolved icon file of this config (3.6), or null for the exe icon.</summary>
        public string? ActiveIconPath => _iconPath;

        /// <summary>Settings file used by this process (default file or <c>--config</c>).</summary>
        public string ActiveConfigPath => _store.ActivePath;

        AppSettings Snapshot(bool includeDraft = false)
        {
            var s = new AppSettings
            {
                WindowIcon = _settings.WindowIcon,
                ScreenWidth = _settings.ScreenWidth,
                ScreenHeight = _settings.ScreenHeight,
                LeftRatio = _settings.LeftRatio,
                TopRatio = _settings.TopRatio
            };
            if (_window?.DataContext is ShellViewModel vm)
            {
                // 3.9.1: the Normal-mode position, never the position shifted by the Edit-mode settings column.
                vm.Left = _window.LeftForSave;
                vm.Top = _window.TopForSave;
                vm.WriteTo(s, includeDraft);
            }
            return s;
        }

        /// <summary>
        /// Current in-memory settings for Export config, including the visibility draft
        /// as shown on screen. Does not change the file used by this process.
        /// </summary>
        public AppSettings SnapshotForExport()
        {
            var s = Snapshot(includeDraft: true);
            // 3.3.1.2: only the rows visible on screen (check boxes as shown, draft included).
            if (_window?.DataContext is ShellViewModel vm)
                ConfigExport.KeepOnlyRows(s, vm.Groups.Where(g => g.IsShown).Select(g => g.Id).ToList());
            return s;
        }

        public void Persist()
        {
            _settings = Snapshot();
            _store.Save(_settings);
        }

        /// <summary>
        /// 3.6: writes the current settings with an atomic write, even when no row has an icon left
        /// (after Export config removed the visible rows). Throws on failure.
        /// </summary>
        public void PersistAtomic()
        {
            _settings = Snapshot();
            _store.WriteAtomic(_settings);
        }
    }
}
