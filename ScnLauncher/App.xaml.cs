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

            var vm = ShellViewModel.FromSettings(_settings);
            vm.Changed += Persist;
            vm.RequestExit += () => _window?.Close();
            _window = new ShellWindow(vm);
            _window.Closed += (_, __) => { _tray?.Dispose(); Shutdown(); };
            _window.Show();
            _tray = new TrayIcon(_window, vm);
        }

        /// <summary>Settings file used by this process (default file or <c>--config</c>).</summary>
        public string ActiveConfigPath => _store.ActivePath;

        AppSettings Snapshot(bool includeDraft = false)
        {
            var s = new AppSettings
            {
                ScreenWidth = _settings.ScreenWidth,
                ScreenHeight = _settings.ScreenHeight,
                LeftRatio = _settings.LeftRatio,
                TopRatio = _settings.TopRatio
            };
            if (_window?.DataContext is ShellViewModel vm)
            {
                vm.Left = _window.Left;
                vm.Top = _window.Top;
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
    }
}
