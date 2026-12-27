using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Media;
using ScnLauncher.Native;
using ScnLauncher.Services;
using ScnLauncher.ViewModels;
using Lang = ScnLauncher.Properties.Resources;
using DragEventArgs = System.Windows.DragEventArgs;
using DataFormats = System.Windows.DataFormats;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace ScnLauncher.Views
{

    public partial class ShellWindow : Window
    {
        /// <summary>
        /// The icon is a character from the font Segoe MDL2 Assets (shipped with Windows 10/11).
        /// Style Tiny sets that font, so Content="&#xE710;" draws the glyph at Unicode U+E710.
        /// Show the entire set of characters using charmap or the URL bellow.
        /// The hex code is "&amp;#xE...;". Replace the three dots with the numbers.
        /// https://learn.microsoft.com/en-us/windows/apps/design/iconography/segoe-ui-symbol-font
        /// </summary>


        const int HkRaise = 0xC001;
        const uint ModCtrlAlt = 0x0003;
        const uint VkSpace = 0x20;
        // 3.6.1: drag formats carry UTF-8 bytes only (never a .NET object), so another ScnLauncher
        // process can read them and nothing has to be serialized by the source during a drop.
        const string DragApp = AppDragPayload.Format;
        const string DragRow = AppDragPayload.RowFormat;

        readonly ShellViewModel _vm;
        Point _start;
        AppItemViewModel? _dragApp;
        GroupViewModel? _dragRow;
        bool _appDragActive;      // this window started the icon drag now in progress (3.6.1)
        bool _rowDragActive;      // this window started the row drag now in progress (3.6.1)
        bool _localDropDone;      // the icon was dropped in this window (moved here, nothing to remove)
        readonly DropMarkerTracker _marker = new DropMarkerTracker();
        // 3.12 (SL-SCREEN-SAFE, spec R6): the position from the settings file is kept while the window was moved by a correction.
        readonly SavedPosition _saved = new SavedPosition();
        System.Windows.Threading.DispatcherTimer? _screenCheckTimer;

        /// <summary>3.12 (spec R16): true when there was no settings file at start; the window is placed near the top centre.</summary>
        public bool FirstRun { get; set; }
        HwndSource? _src;

        public ShellWindow(ShellViewModel vm)
        {
            _vm = vm;
            DataContext = vm;
            InitializeComponent();
            Left = vm.Left;
            Top = vm.Top;
            vm.RequestName = (title, initial) => InputDialog.Ask(this, title, Lang.LabelSetName, initial);
            vm.RequestDiscard = () => DiscardDialog.Ask(this);
            vm.RequestConfirm = msg => MessageBox.Show(this, msg, Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
            // 3.6.1: a drop-position marker never survives a deactivation or a plain mouse move.
            Deactivated += (_, __) => { if (_marker.Deactivated()) ClearMarkers(); ScheduleCloseBadgeUpdate(); };
            PreviewMouseMove += (_, __) => { if (_marker.MouseMove(_appDragActive || _rowDragActive)) ClearMarkers(); };
            vm.PropertyChanged += (_, ev) =>
            {
                if (ev.PropertyName == nameof(ShellViewModel.IsEditMode)
                    || ev.PropertyName == nameof(ShellViewModel.BackgroundOpacity)
                    || ev.PropertyName == nameof(ShellViewModel.BackgroundColor))
                    ApplyChrome();
                // 3.8 (BL-020): the Start with Windows box mirrors the Startup folder each time the settings are shown.
                if (ev.PropertyName == nameof(ShellViewModel.IsEditMode) && vm.IsEditMode)
                    RefreshStartupCheck();
                // 3.13 beta (SL-EDIT-SISTER): the Edit-mode panel opens next to the window and closes with Edit mode; the window does not move.
                if (ev.PropertyName == nameof(ShellViewModel.IsEditMode))
                    OnEditModeChanged(vm.IsEditMode);
            };
            // The shortcut can be removed outside the program while Edit mode is open: show the real state when coming back.
            Activated += (_, __) => { if (_vm.IsEditMode) RefreshStartupCheck(); UpdateCloseBadge(); };
            // 3.12 (SL-SCREEN-SAFE): check the position before the window is shown and again when its final size is known;
            // later on every display or DPI change (WndProc and DisplaySettingsChanged, debounced).
            SourceInitialized += (_, __) => EnsureOnScreen(initial: true);
            ContentRendered += (_, __) =>
            {
                EnsureOnScreen(initial: true);
                FirstRun = false;
                PlayEmptyPulse();
            };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Closed += (_, __) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            // 3.13 beta (R22): the panel follows size changes of the window (rows added, icons dropped, sizes changed).
            SizeChanged += (_, __) => FollowMain(resized: true);
        }

        void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
            Dispatcher.BeginInvoke(new Action(ScheduleScreenCheck));

        /// <summary>3.12: one check about 400 ms after the last display change (several messages come in a burst).</summary>
        void ScheduleScreenCheck()
        {
            if (_screenCheckTimer == null)
            {
                _screenCheckTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                _screenCheckTimer.Tick += (_, __) => { _screenCheckTimer!.Stop(); EnsureOnScreen(initial: false); };
            }
            _screenCheckTimer.Stop();
            _screenCheckTimer.Start();
        }

        /// <summary>
        /// 3.12 (SL-SCREEN-SAFE): keeps the window reachable. Geometry in physical pixels (<see cref="ScreenPlacement"/>).
        /// On the first start (no settings file) the window is placed at the top centre of the primary monitor instead.
        /// A correction is not saved: <see cref="LeftForSave"/>/<see cref="TopForSave"/> keep the old position until the user moves the window.
        /// </summary>
        void EnsureOnScreen(bool initial)
        {
            try
            {
                var h = new WindowInteropHelper(this).Handle;
                var rect = Monitors.WindowRect(h);
                if (rect == null) return;
                var monitors = Monitors.All();
                if (monitors.Count == 0) return;
                bool firstRun = initial && FirstRun;
                var target = firstRun ? ScreenPlacement.FirstRun(rect.Value, monitors) : ScreenPlacement.Correct(rect.Value, monitors);
                if (target == null) return;
                var t = target.Value;
                if (t.Left == rect.Value.Left && t.Top == rect.Value.Top) return;
                if (!firstRun) _saved.Correcting(Left, Top);
                Monitors.MoveTo(h, t.Left, t.Top);
            }
            catch (Exception)
            {
                // Never fail the start or a display change because of the check.
            }
        }

        /// <summary>3.12 (SL-EMPTY-HINT, spec R15): an empty configuration pulses the border for about 3 s at start (no permanent flashing).</summary>
        void PlayEmptyPulse()
        {
            if (_vm.HasIcons) return;
            PulseBorder.BorderBrush = AccentBrush();
            PulseBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500))
            {
                AutoReverse = true,
                RepeatBehavior = new RepeatBehavior(3)
            });
        }

        /// <summary>3.13 beta2: show the close badge whenever this window (or the Edit panel in Edit mode) has focus.</summary>
        void UpdateCloseBadge()
        {
            if (CloseBadge == null) return;
            bool show = CloseBadgeVisibility.ShouldShow(IsActive, _vm.IsEditMode, _panel?.IsActive == true);
            CloseBadge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Defers the focus check so switching focus between the main window and the Edit panel does not flicker.</summary>
        void ScheduleCloseBadgeUpdate() =>
            Dispatcher.BeginInvoke(new Action(UpdateCloseBadge), System.Windows.Threading.DispatcherPriority.Input);

        void HideCloseBadge()
        {
            if (CloseBadge != null) CloseBadge.Visibility = Visibility.Collapsed;
        }

        /// <summary>3.12 (SL-CLOSE-X): same path as Exit (the "show desktop icons again" question still applies).</summary>
        void CloseBadge_Click(object sender, RoutedEventArgs e)
        {
            HideCloseBadge();
            if (_vm.ExitCommand.CanExecute(null)) _vm.ExitCommand.Execute(null);
            e.Handled = true;
        }

        void Window_Loaded(object sender, RoutedEventArgs e)
        {
            var h = new WindowInteropHelper(this).Handle;
            _src = HwndSource.FromHwnd(h);
            _src.AddHook(WndProc);
            Shell32.RegisterHotKey(h, HkRaise, ModCtrlAlt, VkSpace);
            ApplyChrome();
            UpdateCloseBadge();
        }

        /// <summary>
        /// 3.2.1: ask the exit question FIRST (Yes / No / Cancel). Cancel aborts the shutdown
        /// before any teardown, so the raise hotkey and the state stay intact. Only when the
        /// answer is not Cancel: persist, unregister the hotkey, restore icons on Yes, close.
        /// </summary>
        void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            bool restoreIcons = false;
            if (_vm.AskRestoreDesktopIcons && DesktopIcons.AreVisible() == false)
            {
                var answer = MessageBox.Show(this, Lang.MsgRestoreDesktopIcons, Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Cancel || answer == MessageBoxResult.None)
                {
                    e.Cancel = true;
                    return;
                }
                restoreIcons = answer == MessageBoxResult.Yes;
            }
            Persist();
            ClosePanel();
            Shell32.UnregisterHotKey(new WindowInteropHelper(this).Handle, HkRaise);
            if (restoreIcons) DesktopIcons.SetVisible(true);
        }

        void Window_Moved(object sender, EventArgs e)
        {
            // 3.13 beta: the window no longer moves in Edit mode; LeftForSave/TopForSave only keep a held screen-safe correction (3.12).
            _vm.Left = LeftForSave;
            _vm.Top = TopForSave;
            Persist();
            // 3.13: when the main window moves because the panel was dragged, the panel is already where the user put it.
            if (_movingMainForPanel) return;
            FollowMain(resized: false);
        }

        /// <summary>
        /// The window left that belongs in the settings file: the window position, or the position read at start while a screen-safe
        /// correction is held (3.12). Every save goes through <c>App.Snapshot</c>, which uses this value. 3.13 beta: Edit mode no longer
        /// shifts the window (the 3.9.1 shift logic is removed).
        /// </summary>
        public double LeftForSave => _saved.Left(Left);

        /// <summary>3.12: the window top that belongs in the settings file (the position read at start while a correction is held).</summary>
        public double TopForSave => _saved.Top(Top);

        // ---------- 3.13 beta (SL-EDIT-SISTER): Edit-mode panel ----------

        EditPanelWindow? _panel;
        int _panelOffsetX, _panelOffsetY;   // panel minus window, physical pixels, while locked
        bool _panelPlaced;
        bool _panelDrag;             // 3.13: the user is dragging the panel by its header
        bool _movingMainForPanel;    // 3.13: the main window is being moved to follow the dragged panel

        /// <summary>The Edit-mode panel while it is open (null in Normal mode).</summary>
        internal EditPanelWindow? Panel => _panel;

        void OnEditModeChanged(bool editing)
        {
            if (editing) OpenPanel();
            else ClosePanel();
        }

        void OpenPanel()
        {
            if (_panel != null) return;
            _panelPlaced = false;
            _panel = new EditPanelWindow(this, _vm, InstanceBrush());
            // R21: never taller than the working area; the settings scroll instead (as the 3.9 column did).
            _panel.SettingsRow.MaxHeight = Math.Max(200, SystemParameters.WorkArea.Height - 160);
            _panel.SizeChanged += (_, __) => FollowMain(resized: true);
            _panel.ContentRendered += (_, __) => PlacePanel();
            _panel.Activated += (_, __) => UpdateCloseBadge();
            _panel.Deactivated += (_, __) => ScheduleCloseBadgeUpdate();
            _panel.Show();
            RefreshStartupCheck();
            UpdateCloseBadge();
        }

        void ClosePanel()
        {
            var p = _panel;
            _panel = null;
            p?.CloseNow();
            UpdateCloseBadge();
        }

        /// <summary>Called by the panel (close button, Alt+F4, Esc): leaves Edit mode, asking about unsaved visibility changes.</summary>
        internal void LeaveEditMode()
        {
            if (_vm.ExitEditCommand.CanExecute(null)) _vm.ExitEditCommand.Execute(null);
        }

        /// <summary>3.13: start of a panel drag: take the current offset (panel minus window), which the drag keeps.</summary>
        internal void BeginPanelDrag()
        {
            RememberPanelOffset();
            _panelDrag = _panelPlaced;
        }

        /// <summary>3.13: end of a panel drag.</summary>
        internal void EndPanelDrag() => _panelDrag = false;

        /// <summary>
        /// 3.13: the user moved the panel: move the main window so the offset stays. Windows also moves an owned window when its
        /// owner moves, so if the panel shifted with the main window it is put back where the user dragged it.
        /// </summary>
        internal void PanelDragged()
        {
            if (_panel == null || !_panelDrag || _movingMainForPanel) return;
            try
            {
                var mh = new WindowInteropHelper(this).Handle;
                var ph = new WindowInteropHelper(_panel).Handle;
                var main = Monitors.WindowRect(mh);
                var panel = Monitors.WindowRect(ph);
                if (main == null || panel == null) return;
                var (wantLeft, wantTop) = SisterPlacement.MainForPanel(panel.Value.Left, panel.Value.Top, _panelOffsetX, _panelOffsetY);
                if (wantLeft == main.Value.Left && wantTop == main.Value.Top) return;
                _movingMainForPanel = true;
                try
                {
                    Monitors.MoveTo(mh, wantLeft, wantTop);
                    var after = Monitors.WindowRect(ph);
                    if (after != null && (after.Value.Left != panel.Value.Left || after.Value.Top != panel.Value.Top))
                        Monitors.MoveTo(ph, panel.Value.Left, panel.Value.Top);
                }
                finally { _movingMainForPanel = false; }
            }
            catch (Exception)
            {
                // Best effort.
            }
        }

        /// <summary>
        /// B-G1: the user dragged the panel. 3.13: the main window followed it, so the offset is kept; like a move of the main
        /// window, it ends a held screen-safe correction (3.12) and the new position is saved.
        /// </summary>
        internal void PanelMovedByUser()
        {
            _saved.UserMoved();
            RememberPanelOffset();
            _vm.Left = LeftForSave;
            _vm.Top = TopForSave;
            Persist();
        }

        /// <summary>R21: first placement, on the first side that fits (left, right, below, above), then shown.</summary>
        void PlacePanel()
        {
            if (_panel == null) return;
            try
            {
                var p = _panel;
                var ph = new WindowInteropHelper(p).Handle;
                var main = Monitors.WindowRect(new WindowInteropHelper(this).Handle);
                var size = Monitors.WindowRect(ph);
                var monitors = Monitors.All();
                if (main != null && size != null && monitors.Count > 0)
                {
                    var m = ScreenPlacement.Nearest(main.Value, monitors)!;
                    int gap = (int)Math.Round(SisterPlacement.GapDip * m.Scale);
                    var r = SisterPlacement.Place(main.Value, size.Value.Width, size.Value.Height, m.WorkArea, gap, out _);
                    Monitors.MoveTo(ph, r.Left, r.Top);
                    _panelOffsetX = r.Left - main.Value.Left;
                    _panelOffsetY = r.Top - main.Value.Top;
                }
            }
            catch (Exception)
            {
                // Best effort: the panel stays where WPF put it.
            }
            _panelPlaced = true;
            _panel.Opacity = 1;
        }

        /// <summary>
        /// R22: keeps the panel locked to the window. A move keeps the offset (clamped into the working area); a size change places
        /// the panel again, unless the user dragged it (then the offset is kept).
        /// </summary>
        void FollowMain(bool resized)
        {
            if (_panel == null || !_panelPlaced) return;
            if (resized && !_panel.MovedByUser)
            {
                PlacePanel();
                return;
            }
            try
            {
                var ph = new WindowInteropHelper(_panel).Handle;
                var main = Monitors.WindowRect(new WindowInteropHelper(this).Handle);
                var size = Monitors.WindowRect(ph);
                var monitors = Monitors.All();
                if (main == null || size == null || monitors.Count == 0) return;
                var m = ScreenPlacement.Nearest(main.Value, monitors)!;
                var r = SisterPlacement.Follow(main.Value, _panelOffsetX, _panelOffsetY, size.Value.Width, size.Value.Height, m.WorkArea);
                if (r.Left != size.Value.Left || r.Top != size.Value.Top) Monitors.MoveTo(ph, r.Left, r.Top);
            }
            catch (Exception)
            {
                // Best effort.
            }
        }

        void RememberPanelOffset()
        {
            if (_panel == null) return;
            var main = Monitors.WindowRect(new WindowInteropHelper(this).Handle);
            var panel = Monitors.WindowRect(new WindowInteropHelper(_panel).Handle);
            if (main == null || panel == null) return;
            _panelOffsetX = panel.Value.Left - main.Value.Left;
            _panelOffsetY = panel.Value.Top - main.Value.Top;
        }

        /// <summary>
        /// R26/R27: Edit-mode frame colour of this instance, from a stable hash of the configuration file path (<see cref="InstanceColor"/>);
        /// the system highlight colour in high contrast.
        /// </summary>
        internal static Brush InstanceBrush()
        {
            if (SystemParameters.HighContrast) return SystemColors.HighlightBrush;
            var path = (System.Windows.Application.Current as App)?.ActiveConfigPath;
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(InstanceColor.For(path)));
            b.Freeze();
            return b;
        }

        /// <summary>R25: Esc leaves Edit mode (a row-name box handles its own Esc first).</summary>
        void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || e.Handled || !_vm.IsEditMode) return;
            if (e.OriginalSource is TextBox) return;
            e.Handled = true;
            LeaveEditMode();
        }

        const int WmActivate = 0x0006;
        const int WmHotKey = 0x0312;
        const int WmDisplayChange = 0x007E;
        const int WmDpiChanged = 0x02E0;
        DateTime _lastEffect = DateTime.MinValue;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == WmHotKey && w.ToInt32() == HkRaise)
            {
                RaiseWindow();
                handled = true;
            }
            else if (msg == WmActivate && (w.ToInt64() & 0xFFFF) != 0 && !IsOwnProcessWindow(l))
            {
                // 3.3.1: the window came to the front from another application (taskbar click,
                // Alt+Tab, tray, start-up...). Not when focus only returns from one of our own
                // dialogs (message box, colour dialog, name dialog).
                Dispatcher.BeginInvoke(new Action(PlayRaiseEffect));
            }
            else if (msg == WmDisplayChange || msg == WmDpiChanged)
            {
                // 3.12 (SL-SCREEN-SAFE, spec R5): resolution, scaling or monitor layout changed while running.
                ScheduleScreenCheck();
            }
            return IntPtr.Zero;
        }

        /// <summary>True when <paramref name="h"/> (the window losing activation) belongs to this process.</summary>
        static bool IsOwnProcessWindow(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            GetWindowThreadProcessId(h, out var pid);
            return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        }

        /// <summary>Brings the window to the front and plays the "I am here" effect.</summary>
        public void RaiseWindow()
        {
            var h = new WindowInteropHelper(this).Handle;
            bool wasForeground = Shell32.GetForegroundWindow() == h;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Show();
            Topmost = true; Activate(); Topmost = false;
            if (_vm.RaiseEffect == "Off") return;
            if (!wasForeground && Shell32.GetForegroundWindow() != h)
            {
                var fi = new Shell32.FLASHWINFO
                {
                    cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Shell32.FLASHWINFO)),
                    hwnd = h,
                    dwFlags = Shell32.FLASHW_ALL | Shell32.FLASHW_TIMERNOFG,
                    uCount = 3
                };
                Shell32.FlashWindowEx(ref fi);
            }
            PlayRaiseEffect();
        }

        /// <summary>
        /// Plays the "I am here" effect (3.3.1: on every activation, not only the hotkey).
        /// Calls within 600 ms of the previous one are ignored, so the hotkey path, which also
        /// activates the window, plays it only once.
        /// </summary>
        void PlayRaiseEffect()
        {
            var fx = _vm.RaiseEffect;
            if (fx == "Off") return;
            var now = DateTime.UtcNow;
            if ((now - _lastEffect).TotalMilliseconds < 600) return;
            _lastEffect = now;
            var accent = AccentBrush();
            if (fx == "Flash")
            {
                FlashFill.Background = accent;
                FlashFill.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.6, TimeSpan.FromMilliseconds(300)) { AutoReverse = true });
            }
            else
            {
                PulseBorder.BorderBrush = accent;
                PulseBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150))
                {
                    AutoReverse = true,
                    RepeatBehavior = new RepeatBehavior(2)
                });
            }
        }

        /// <summary>Windows accent colour, opaque.</summary>
        static Brush AccentBrush()
        {
            var c = SystemParameters.WindowGlassColor;
            var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        void Persist() => (System.Windows.Application.Current as App)?.Persist();

        void ApplyChrome()
        {
            if (_vm.IsEditMode)
            {
                // 3.10 (BL-045): the background colour and opacity apply live in Edit mode too.
                Chrome.Background = ColorText.ToBrush(_vm.BackgroundColor, _vm.BackgroundOpacity);
                // 3.13 beta (R26): 3 px frame in the colour of this instance (same as the panel's frame).
                Chrome.BorderBrush = InstanceBrush();
                Chrome.BorderThickness = new Thickness(3);
                GroupsHost.Margin = new Thickness(0);
            }
            else
            {
                // 3.2: window colour and opacity (3.10: in Edit mode as well, see above).
                Chrome.Background = ColorText.ToBrush(_vm.BackgroundColor, _vm.BackgroundOpacity);
                Chrome.BorderBrush = Brushes.Transparent;
                Chrome.BorderThickness = new Thickness(0);
            }
        }

        internal void WindowColor_Click(object sender, RoutedEventArgs e)
        {
            var c = PickColor(_vm.BackgroundColor);
            if (c != null) _vm.BackgroundColor = c;
        }

        internal void RowColor_Click(object sender, RoutedEventArgs e)
        {
            var c = PickColor(_vm.RowBackgroundColor);
            if (c != null) _vm.RowBackgroundColor = c;
        }

        /// <summary>Standard Windows colour dialog (RGB only). Returns <c>#RRGGBB</c> or null when cancelled.</summary>
        string? PickColor(string current)
        {
            var c = ColorText.ToColor(current);
            using (var dlg = new System.Windows.Forms.ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B)
            })
            {
                var owner = new Win32Owner(new WindowInteropHelper(this).Handle);
                if (dlg.ShowDialog(owner) != System.Windows.Forms.DialogResult.OK) return null;
                var r = dlg.Color;
                return ColorText.Format(Color.FromRgb(r.R, r.G, r.B));
            }
        }

        sealed class Win32Owner : System.Windows.Forms.IWin32Window
        {
            public Win32Owner(IntPtr handle) => Handle = handle;
            public IntPtr Handle { get; }
        }

        /// <summary>
        /// 3.3 Export config: JSON of the current in-memory settings, only the rows visible on screen
        /// (visibility draft included, 3.3.1.2)
        /// plus a .lnk on the desktop (3.3.1) with the same base name that starts ScnLauncher on that file.
        /// 3.6: the Export config window picks the file, the icon of the exported launcher (stored as
        /// <c>WindowIcon</c>, used by the shortcut) and, optionally, removes the exported rows from the
        /// running configuration once the file and the shortcut are both written.
        /// </summary>
        internal void ExportConfig_Click(object sender, RoutedEventArgs e)
        {
            if (!(System.Windows.Application.Current is App app)) return;
            var exeDir = Path.GetDirectoryName(ConfigExport.ExePath) ?? AppDomain.CurrentDomain.BaseDirectory;
            var firstVisible = _vm.Groups.FirstOrDefault(g => g.IsShown);
            var choice = ExportDialog.Show(this, app.ActiveConfigPath, _vm.IsProfileEditable ? _vm.SelectedProfile.Name : null,
                firstVisible?.Name, exeDir, app.ActiveIconPath, _vm.CanRemoveVisibleRows,
                ConfigExport.ReadStartupShortcuts(ConfigExport.StartupFolder));
            if (choice == null) return;

            var file = choice.Path;
            var iconPath = WindowIcons.Resolve(choice.IconFile, exeDir);
            try
            {
                var settings = app.SnapshotForExport();
                settings.WindowIcon = choice.IconFile;
                ConfigExport.WriteSettings(file, settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, string.Format(Lang.MsgExportFailedFormat, file, ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // 3.3.1: shortcut on the user's desktop, same base name, " (2)", " (3)"... when taken.
            var lnk = ConfigExport.ShortcutPathFor(file, ConfigExport.ShortcutFolder(Path.GetDirectoryName(file) ?? ""));
            try
            {
                ConfigExport.CreateShortcut(lnk, file, iconPath);
            }
            catch (Exception ex)
            {
                var msg = (ex as System.Reflection.TargetInvocationException)?.InnerException?.Message ?? ex.Message;
                MessageBox.Show(this, string.Format(Lang.MsgShortcutFailedFormat, file, lnk, msg), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 3.7: Start when I sign in: a .lnk in the per-user Startup folder. A failure is a warning, never a rollback.
            string? startupPath = null;
            bool startupRemoved = false;
            string? startupFailure = null;
            string? startupFailurePath = null;
            var startupFolder = ConfigExport.StartupFolder;
            try
            {
                if (string.IsNullOrWhiteSpace(startupFolder))
                {
                    if (choice.StartAtLogon) throw new IOException("The Startup folder of this Windows account is unknown.");
                }
                else
                {
                    var plan = StartupShortcutPlan.Plan(file, choice.StartAtLogon, ConfigExport.ShortcutBaseName(file), startupFolder,
                        ConfigExport.ReadStartupShortcuts(startupFolder));
                    startupFailurePath = plan.Path;
                    ConfigExport.ApplyStartupPlan(plan, file, iconPath);
                    if (plan.Action == StartupAction.Create || plan.Action == StartupAction.Replace) startupPath = plan.Path;
                    else if (plan.Action == StartupAction.Remove) startupRemoved = true;
                }
            }
            catch (Exception ex)
            {
                startupFailure = (ex as System.Reflection.TargetInvocationException)?.InnerException?.Message ?? ex.Message;
            }

            // 3.6: only after both writes succeeded, and never when it would empty the configuration.
            if (choice.RemoveRows && _vm.RemoveShownRows() > 0)
            {
                try
                {
                    app.PersistAtomic();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, string.Format(Lang.MsgExportFailedFormat, app.ActiveConfigPath, ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
            if (startupFailure != null)
            {
                var where = startupFailurePath ?? (string.IsNullOrWhiteSpace(startupFolder) ? "shell:startup" : startupFolder);
                MessageBox.Show(this, string.Format(Lang.MsgStartupShortcutFailedFormat, file, lnk, where, startupFailure), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            if (choice.Start)
            {
                // 3.6.1: "Start the new configuration": same exe, --config on the new file, not waited for.
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ConfigExport.ExePath, ExportRules.LaunchArguments(file))
                    {
                        UseShellExecute = false,
                        WorkingDirectory = exeDir
                    })?.Dispose();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, string.Format(Lang.MsgStartNewConfigFailedFormat, file, ex.Message), Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return;
            }
            if (startupFailure != null) return; // the warning above already says where the files are
            var done = startupPath != null ? string.Format(Lang.MsgExportDoneWithStartupFormat, file, lnk, startupPath)
                : startupRemoved ? string.Format(Lang.MsgExportDoneStartupRemovedFormat, file, lnk)
                : string.Format(Lang.MsgExportDoneFormat, file, lnk);
            MessageBox.Show(this, done, Title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>3.8 (BL-020): sets the Start with Windows box from the real content of the user Startup folder.</summary>
        void RefreshStartupCheck()
        {
            try
            {
                if (!(System.Windows.Application.Current is App app)) return;
                if (_panel == null) return;
                _panel.StartupCheck.IsChecked = StartupToggle.IsEnabled(app.ActiveConfigPath, SettingsStore.DefaultPath,
                    ConfigExport.ReadStartupShortcuts(ConfigExport.StartupFolder));
            }
            catch (Exception)
            {
                if (_panel != null) _panel.StartupCheck.IsChecked = false;
            }
        }

        /// <summary>
        /// 3.8 (BL-020): ticking creates the Startup shortcut (<c>--config</c> of this configuration, its own icon); unticking
        /// removes that one shortcut and keeps the configuration. The box is then set again from the disk, so it never shows a state that is not real.
        /// </summary>
        internal void StartupCheck_Click(object sender, RoutedEventArgs e)
        {
            if (!(System.Windows.Application.Current is App app)) return;
            var wanted = (sender as CheckBox)?.IsChecked == true;
            try
            {
                StartupToggle.Apply(app.ActiveConfigPath, SettingsStore.DefaultPath, wanted, ConfigExport.StartupFolder,
                    ConfigExport.ReadStartupShortcuts,
                    lnk => ConfigExport.CreateShortcut(lnk, app.ActiveConfigPath, app.ActiveIconPath));
            }
            catch (Exception ex)
            {
                var msg = (ex as System.Reflection.TargetInvocationException)?.InnerException?.Message ?? ex.Message;
                var where = string.IsNullOrWhiteSpace(ConfigExport.StartupFolder) ? "shell:startup" : ConfigExport.StartupFolder;
                MessageBox.Show(this, string.Format(Lang.MsgStartupToggleFailedFormat, where, msg), Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshStartupCheck();
        }

        internal void StartOtherConfigs_Click(object sender, RoutedEventArgs e) => StartOtherConfigs();

        /// <summary>
        /// 3.8 (BL-021): lists the other configurations (same folder as this one, and the default folder) with check boxes and
        /// starts the checked ones, each as its own ScnLauncher.exe --config process (not waited for). Also called from the tray menu.
        /// </summary>
        public void StartOtherConfigs()
        {
            if (!(System.Windows.Application.Current is App app)) return;
            var folders = ConfigCatalog.SearchFolders(app.ActiveConfigPath, SettingsStore.DefaultPath);
            var entries = ConfigCatalog.Find(folders, app.ActiveConfigPath);
            if (entries.Count == 0)
            {
                MessageBox.Show(this, string.Format(Lang.MsgNoOtherConfigsFormat, string.Join(Environment.NewLine, folders)), Title, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var chosen = StartConfigsDialog.Show(this, entries);
            if (chosen == null) return;
            var exeDir = Path.GetDirectoryName(ConfigExport.ExePath) ?? AppDomain.CurrentDomain.BaseDirectory;
            var failed = new System.Collections.Generic.List<string>();
            foreach (var file in ConfigCatalog.FilesToStart(chosen))
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ConfigExport.ExePath, ExportRules.LaunchArguments(file))
                    {
                        UseShellExecute = false,
                        WorkingDirectory = exeDir
                    })?.Dispose();
                }
                catch (Exception ex)
                {
                    failed.Add(file + ": " + ex.Message);
                }
            }
            if (failed.Count > 0)
                MessageBox.Show(this, string.Format(Lang.MsgStartConfigsFailedFormat, string.Join(Environment.NewLine, failed)), Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        /// <summary>3.7: opens the folder of the active settings file in Explorer (created when missing). 3.8: moved from the edit bar to the tray menu.</summary>
        public void OpenConfigsFolder()
        {
            try
            {
                if (!(System.Windows.Application.Current is App app)) return;
                var dir = ExportRules.ConfigFolder(app.ActiveConfigPath);
                if (dir == null) throw new IOException("The folder of the settings file is unknown.");
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, string.Format(Lang.MsgOpenConfigsFolderFailedFormat, ex.Message), Lang.MsgErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_dragRow != null) return;
            if (FindTag<AppItemViewModel>(e.OriginalSource as DependencyObject) != null) return;
            if (IsGrip(e.OriginalSource as DependencyObject)) return;
            double left = Left, top = Top;
            DragMove();
            // 3.12 (spec R6): a move by the user ends a held correction; the new position is saved.
            if (left != Left || top != Top)
            {
                _saved.UserMoved();
                Window_Moved(this, EventArgs.Empty);
            }
        }

        static bool IsGrip(DependencyObject? d)
        {
            while (d != null)
            {
                if (d is FrameworkElement fe && (fe.ToolTip as string) == Lang.TooltipDragReorderRow)
                    return true;
                d = VisualTreeHelper.GetParent(d);
            }
            return false;
        }

        static T? FindTag<T>(DependencyObject? d) where T : class
        {
            while (d != null)
            {
                if (d is FrameworkElement fe && fe.Tag is T t) return t;
                d = VisualTreeHelper.GetParent(d);
            }
            return null;
        }

        void Group_RightClick(object sender, MouseButtonEventArgs e)
        {
            if (FindTag<AppItemViewModel>(e.OriginalSource as DependencyObject) != null) return;
            _vm.IsEditMode = true;
            ApplyChrome();
            e.Handled = true;
        }

        /// <summary>
        /// 3.3: Edit mode never launches (icons can still be dragged). Normal mode launches on a
        /// double-click (default; icons can be dragged) or, with <see cref="ShellViewModel.LaunchOnSingleClick"/>,
        /// on the first click only (no drag; the second click of a double-click does nothing).
        /// </summary>
        void App_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            var app = ((FrameworkElement)sender).Tag as AppItemViewModel;
            if (app == null || app.IsGap) return;
            if (_vm.IsEditMode)
            {
                if (e.ClickCount == 1)
                {
                    _start = e.GetPosition(this);
                    _dragApp = app;
                }
                return;
            }
            if (_vm.LaunchOnSingleClick)
            {
                _dragApp = null;
                if (e.ClickCount == 1) Launch(app);
                e.Handled = true;
                return;
            }
            if (e.ClickCount == 2)
            {
                Launch(app);
                e.Handled = true;
                return;
            }
            _start = e.GetPosition(this);
            _dragApp = app;
        }

        static void Launch(AppItemViewModel app)
        {
            if (app.IsMissing) return;
            try { AppLauncher.Launch(app.Path, app.Kind); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.MsgErrorTitle); }
        }

        void App_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragApp == null || _dragApp.IsGap) return;
            if (!_vm.IsEditMode && _vm.LaunchOnSingleClick) { _dragApp = null; return; }
            var p = e.GetPosition(this);
            if (Math.Abs(p.X - _start.X) < 8 && Math.Abs(p.Y - _start.Y) < 8) return;
            var app = _dragApp;
            var data = new DataObject();
            data.SetData(DragApp, new MemoryStream(AppDragPayload.ToUtf8(app.ToDto(), AppDragPayload.ProcessInstance)), false);
            var result = DragDropEffects.None;
            _appDragActive = true;
            _localDropDone = false;
            try
            {
                // Move inside this window; Move (default) or Copy (Ctrl) into another ScnLauncher window.
                result = DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Move | DragDropEffects.Copy);
            }
            catch (Exception)
            {
                result = DragDropEffects.None; // a failed drag never removes anything
            }
            finally
            {
                _appDragActive = false;
                _dragApp = null;
                if (_marker.DragSourceEnded()) ClearMarkers();
            }
            // 3.6.1: another ScnLauncher window confirmed a Move: remove the icon here (once, if still present).
            if (result == DragDropEffects.Move && !_localDropDone)
                _vm.RemoveApp(app);
            _localDropDone = false;
        }

        void RowGrip_Down(object sender, MouseButtonEventArgs e)
        {
            if (!_vm.IsEditMode) return;
            _start = e.GetPosition(this);
            _dragRow = ((FrameworkElement)sender).Tag as GroupViewModel;
            e.Handled = true;
        }

        void RowGrip_Move(object sender, MouseEventArgs e)
        {
            if (!_vm.IsEditMode || e.LeftButton != MouseButtonState.Pressed || _dragRow == null) return;
            var p = e.GetPosition(this);
            if (Math.Abs(p.X - _start.X) < 6 && Math.Abs(p.Y - _start.Y) < 6) return;
            var data = new DataObject();
            data.SetData(DragRow, new MemoryStream(AppDragPayload.RowMarker(AppDragPayload.ProcessInstance)), false);
            _rowDragActive = true;
            try
            {
                DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Move);
            }
            catch (Exception)
            {
                // nothing to undo: a row only moves when it is dropped in its own window
            }
            finally
            {
                _rowDragActive = false;
                _dragRow = null;
                if (_marker.DragSourceEnded()) ClearMarkers();
            }
        }

        /// <summary>3.6.1: hides the icon gap and the row insertion line.</summary>
        void ClearMarkers()
        {
            _vm.ClearGaps();
            _vm.ClearRowInsert();
        }

        /// <summary>True when an icon drag from this window is over it (in-window move).</summary>
        bool IsLocalAppDrag(DragEventArgs e) => _appDragActive && _dragApp != null && e.Data.GetDataPresent(DragApp);

        /// <summary>Effect of an icon dragged from another ScnLauncher window: Copy with Ctrl, else Move.</summary>
        static DragDropEffects ForeignAppEffect(DragEventArgs e)
        {
            bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
            if (ctrl && (e.AllowedEffects & DragDropEffects.Copy) != 0) return DragDropEffects.Copy;
            if ((e.AllowedEffects & DragDropEffects.Move) != 0) return DragDropEffects.Move;
            return (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;
        }

        static bool IsExternal(DragEventArgs e) =>
            e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(ShellItems.IdListFormat);

        /// <summary>
        /// Effect for drops from Explorer or the desktop: Copy (or Link) so the source is
        /// never moved; only a reference is stored.
        /// </summary>
        static DragDropEffects ExternalEffect(DragEventArgs e) =>
            (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy
            : (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link
            : DragDropEffects.None;

        void Group_DragOver(object sender, DragEventArgs e)
        {
            _marker.DragOver();
            if (e.Data.GetDataPresent(DragRow))
            {
                RowDragOver((DependencyObject)sender, e);
                return;
            }
            bool appDrag = e.Data.GetDataPresent(DragApp);
            bool local = appDrag && IsLocalAppDrag(e);
            bool external = !appDrag && IsExternal(e);
            e.Effects = local ? DragDropEffects.Move
                      : appDrag ? ForeignAppEffect(e)
                      : external ? ExternalEffect(e)
                      : DragDropEffects.None;
            if (e.Effects != DragDropEffects.None)
            {
                var fe = (FrameworkElement)sender;
                var overApp = fe.Tag as AppItemViewModel;
                var g = fe.Tag as GroupViewModel ?? _vm.HostOf(overApp);
                if (g != null)
                {
                    int idx;
                    if (overApp is { IsGap: false })
                    {
                        idx = g.Apps.IndexOf(overApp);
                        if (e.GetPosition(fe).X > fe.ActualWidth / 2) idx++;
                    }
                    else idx = _vm.GapIndex(g);
                    _vm.ShowGap(g, idx);
                    _marker.Shown();
                }
            }
            e.Handled = true;
        }

        /// <summary>3.2.1: insertion line at the drop index (upper half = before the row, lower half = after).</summary>
        void RowDragOver(DependencyObject sender, DragEventArgs e)
        {
            e.Handled = true;
            var row = FindTagElement<GroupViewModel>(sender);
            // 3.6.1: rows only move inside their own window (a row from another window is refused).
            if (!_vm.IsEditMode || !_rowDragActive || _dragRow == null || row == null || !(row.Tag is GroupViewModel g))
            {
                e.Effects = DragDropEffects.None;
                _vm.ClearRowInsert();
                return;
            }
            e.Effects = DragDropEffects.Move;
            int idx = _vm.Groups.IndexOf(g);
            if (e.GetPosition(row).Y > row.ActualHeight / 2) idx++;
            _vm.ShowRowInsert(idx);
            _marker.Shown();
        }

        System.Windows.Threading.DispatcherTimer? _dragLeaveTimer;

        /// <summary>
        /// 3.3.1: a drag that leaves a row (to another part of the window, outside the window,
        /// or cancelled with Esc) must not leave the drop-position gap or the row insertion line
        /// behind. DragLeave also fires when moving onto a child element, so the cleanup waits
        /// a moment and runs only if no DragOver arrived since.
        /// </summary>
        void Group_DragLeave(object sender, DragEventArgs e)
        {
            int seq = _marker.DragLeave();
            if (_dragLeaveTimer == null)
            {
                _dragLeaveTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                _dragLeaveTimer.Tick += (_, __) =>
                {
                    _dragLeaveTimer!.Stop();
                    if (_marker.LeaveElapsed((int)_dragLeaveTimer.Tag!)) ClearMarkers();
                };
            }
            _dragLeaveTimer.Stop();
            _dragLeaveTimer.Tag = seq;
            _dragLeaveTimer.Start();
        }

        /// <summary>3.3.1: no drag is in progress on a mouse press, so a leftover gap is removed.</summary>
        void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e) => ClearMarkers();

        static FrameworkElement? FindTagElement<T>(DependencyObject? d) where T : class
        {
            while (d != null)
            {
                if (d is FrameworkElement fe && fe.Tag is T) return fe;
                d = VisualTreeHelper.GetParent(d);
            }
            return null;
        }

        void Group_Drop(object sender, DragEventArgs e)
        {
            var g = ((FrameworkElement)sender).Tag as GroupViewModel;
            SafePlace(g, e);
        }

        void Icon_Drop(object sender, DragEventArgs e)
        {
            var over = ((FrameworkElement)sender).Tag as AppItemViewModel;
            SafePlace(_vm.HostOf(over), e);
        }

        /// <summary>
        /// 3.6.1: a drop never throws (foreign or broken data is refused) and always clears the
        /// drop-position markers, whatever happened.
        /// </summary>
        void SafePlace(GroupViewModel? target, DragEventArgs e)
        {
            e.Handled = true;
            try
            {
                if (target != null) Place(target, e);
                else e.Effects = DragDropEffects.None;
            }
            catch (Exception)
            {
                e.Effects = DragDropEffects.None;
            }
            finally
            {
                if (_marker.Drop()) ClearMarkers();
            }
        }

        void Place(GroupViewModel target, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DragRow))
            {
                var row = _dragRow;
                if (_vm.IsEditMode && _rowDragActive && row != null && AppDragPayload.IsOwnRowMarker(e.Data.GetData(DragRow)))
                {
                    int at = _vm.RowInsertIndex >= 0 ? _vm.RowInsertIndex : _vm.Groups.IndexOf(target);
                    _vm.ClearRowInsert();
                    _vm.MoveGroupTo(row, at);
                    e.Effects = DragDropEffects.Move;
                }
                else e.Effects = DragDropEffects.None;
                return;
            }

            int i = _vm.GapIndex(target);

            if (e.Data.GetDataPresent(DragApp))
            {
                if (IsLocalAppDrag(e))
                {
                    // In-window move: the dragged object itself, nothing to read from the data.
                    _localDropDone = true;
                    _vm.PlaceApp(target, _dragApp!, i);
                    e.Effects = DragDropEffects.Move;
                    return;
                }
                var effect = ForeignAppEffect(e);
                if (effect != DragDropEffects.None
                    && AppDragPayload.TryRead(e.Data.GetData(DragApp), out var payload)
                    && !payload.IsFromThisProcess)
                {
                    _vm.PlaceDto(target, payload.App!, i);
                    e.Effects = effect; // Move: the source window removes its icon; Copy: it keeps it
                }
                else e.Effects = DragDropEffects.None;
                return;
            }

            if (IsExternal(e))
            {
                e.Effects = ExternalEffect(e);
                if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                    _vm.PlaceFiles(target, files, i);
                else
                {
                    var items = ShellItems.Parse(e.Data.GetData(ShellItems.IdListFormat) as MemoryStream);
                    if (items.Count > 0) _vm.PlaceShellItems(target, items, i);
                    else _vm.ClearGaps();
                }
                return;
            }
            e.Effects = DragDropEffects.None;
        }
        void RowName_KeyDown(object sender, KeyEventArgs e)
        {
            var tb = (TextBox)sender;
            if (e.Key == Key.Enter)
            {
                CommitRowName(tb);
                Keyboard.ClearFocus();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                tb.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
                Keyboard.ClearFocus();
                e.Handled = true;
            }
        }

        void RowName_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => CommitRowName((TextBox)sender);

        void CommitRowName(TextBox tb)
        {
            if (!(tb.DataContext is GroupViewModel g)) return;
            var before = g.Name;
            tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            if (g.Name != before) _vm.NotifyChanged();
        }
    }
}

