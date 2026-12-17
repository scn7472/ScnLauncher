using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using ScnLauncher.Models;
using ScnLauncher.Services;

namespace ScnLauncher.ViewModels
{
    // TODO : handle change of screen size between unload and load
    // (mobile user plugging to different display with different resolutions)
    //
    // Holds Left/Top as now.
    // Add something like ApplyPlacement(AppSettings s) / CapturePlacement()
    // that reads SystemParameters.VirtualScreen*.
    // No HWND here if you can avoid it.
    //
    // ShellWindow code-behind(best place for the clamp)
    // After InitializeComponent, before Show:
    // Left/Top from VM/settings.
    // If OnScreen(Left, Top, Width, Height) > use them.
    // Else if settings.ScreenWidth ? current virtual size > use LeftNorm * currentWidth.
    // Else > Left = SystemParameters.WorkArea.Left + 80(same for Top).
    // LocationChanged already copies Left/Top to the VM;
    // also refresh LeftNorm / ScreenWidth there or in Persist.
    //
    // App.Persist / Snapshot
    // Just write whatever the VM has.No screen logic.
    //
    // SettingsStore
    // Unchanged.It should not know about monitors.
    // Flow: move window > ShellWindow updates VM (pixels + norms)
    // > App.Persist > settings > JSON.Next boot > App loads settings
    // > ShellWindow constructor applies clamp > Show.

    public partial class ShellViewModel : ObservableObject
    {
        bool _edit;
        AppItemViewModel? _gap;
        double _opacity;
        string _alignment = "Left";
        int _raiseEffect = 1;
        bool _askRestore;
        bool _desktopIcons = true;
        string _bgColor = ColorText.Default;
        string _rowColor = ColorText.Default;
        double _rowOpacity;
        bool _singleClick;
        double _iconSize = DisplaySizes.DefaultIconSize;
        double _textSize = DisplaySizes.DefaultTextSize;

        public double Left { get; set; } = 80;
        public double Top { get; set; } = 80;
        public ObservableCollection<GroupViewModel> Groups { get; } = new ObservableCollection<GroupViewModel>();

        public bool IsEditMode
        {
            get => _edit;
            set
            {
                if (Set(ref _edit, value))
                {
                    Raise(nameof(EditVisibility));
                    if (value) RefreshDesktopIcons();
                    OnEditModeChanged();
                }
            }
        }

        /// <summary>Hook for row visibility (3.1).</summary>
        partial void OnEditModeChangedImpl();
        void OnEditModeChanged() => OnEditModeChangedImpl();

        /// <summary>Background opacity in normal mode, 0-100 %.</summary>
        public double BackgroundOpacity
        {
            get => _opacity;
            set
            {
                var v = Math.Max(0, Math.Min(100, Math.Round(value)));
                if (!Set(ref _opacity, v)) return;
                Raise(nameof(BackgroundOpacityText));
                Changed?.Invoke();
            }
        }

        /// <summary>Window background colour in normal mode, <c>#RRGGBB</c> (3.2).</summary>
        public string BackgroundColor
        {
            get => _bgColor;
            set
            {
                if (!Set(ref _bgColor, ColorText.Normalize(value))) return;
                Raise(nameof(BackgroundSwatch));
                Changed?.Invoke();
            }
        }

        /// <summary>Opaque swatch of <see cref="BackgroundColor"/>.</summary>
        public System.Windows.Media.Brush BackgroundSwatch => ColorText.ToSwatch(_bgColor);

        /// <summary>Row background colour, <c>#RRGGBB</c>, both modes (3.2).</summary>
        public string RowBackgroundColor
        {
            get => _rowColor;
            set
            {
                if (!Set(ref _rowColor, ColorText.Normalize(value))) return;
                Raise(nameof(RowBackgroundSwatch));
                Raise(nameof(RowTint));
                Changed?.Invoke();
            }
        }

        /// <summary>Opaque swatch of <see cref="RowBackgroundColor"/>.</summary>
        public System.Windows.Media.Brush RowBackgroundSwatch => ColorText.ToSwatch(_rowColor);

        /// <summary>Row background opacity, 10-100 % (3.3.1.3: hard minimum 10 %, so rows stay hit-testable).</summary>
        public double RowBackgroundOpacity
        {
            get => _rowOpacity;
            set
            {
                var v = Math.Max(AppSettings.MinRowBackgroundOpacity, Math.Min(100, Math.Round(value)));
                if (!Set(ref _rowOpacity, v)) return;
                Raise(nameof(RowTint));
                Raise(nameof(RowBackgroundOpacityText));
                Changed?.Invoke();
            }
        }

        /// <summary>Window opacity for display, formatted with the user's current culture (3.3.1.1).</summary>
        public string BackgroundOpacityText => PercentText(_opacity);

        /// <summary>Row opacity for display, formatted with the user's current culture (3.3.1.1).</summary>
        public string RowBackgroundOpacityText => PercentText(_rowOpacity);

        /// <summary>
        /// UI text uses CurrentCulture as the user set it. (WPF binding StringFormat would use
        /// the element Language, en-US by default, not the user's culture.)
        /// </summary>
        static string PercentText(double value) =>
            value.ToString("0", System.Globalization.CultureInfo.CurrentCulture) + "\u00A0%";

        /// <summary>Tint drawn behind each icon row (row colour with the row opacity as alpha).</summary>
        public System.Windows.Media.Brush RowTint => ColorText.ToBrush(_rowColor, _rowOpacity);

        /// <summary>Left, Center or Right.</summary>
        public string Alignment
        {
            get => _alignment;
            set
            {
                var v = value == "Center" || value == "Right" ? value : "Left";
                if (!Set(ref _alignment, v)) return;
                Raise(nameof(HorizontalAlign));
                Raise(nameof(AlignLeft)); Raise(nameof(AlignCenter)); Raise(nameof(AlignRight));
                Changed?.Invoke();
            }
        }

        /// <summary>Alignment of the icons inside each row.</summary>
        public HorizontalAlignment HorizontalAlign =>
            _alignment == "Center" ? HorizontalAlignment.Center
            : _alignment == "Right" ? HorizontalAlignment.Right
            : HorizontalAlignment.Left;

        public bool AlignLeft { get => _alignment == "Left"; set { if (value) Alignment = "Left"; } }
        public bool AlignCenter { get => _alignment == "Center"; set { if (value) Alignment = "Center"; } }
        public bool AlignRight { get => _alignment == "Right"; set { if (value) Alignment = "Right"; } }

        static readonly string[] RaiseEffects = { "Off", "Pulse", "Flash" };

        /// <summary>0 = off, 1 = border pulse (default), 2 = background flash.</summary>
        public int RaiseEffectIndex
        {
            get => _raiseEffect;
            set
            {
                if (value < 0 || value > 2) value = 1;
                if (Set(ref _raiseEffect, value)) Changed?.Invoke();
            }
        }

        /// <summary>Localized choices for <see cref="RaiseEffectIndex"/>.</summary>
        public IList<string> RaiseEffectNames { get; } = new[]
        {
            Properties.Resources.RaiseEffectOff,
            Properties.Resources.RaiseEffectPulse,
            Properties.Resources.RaiseEffectFlash
        };

        /// <summary>
        /// 3.3: launch with a single click in normal mode (icons and rows are then rearranged
        /// only in Edit mode). Default false = double-click, as before.
        /// </summary>
        public bool LaunchOnSingleClick
        {
            get => _singleClick;
            set { if (Set(ref _singleClick, value)) Changed?.Invoke(); }
        }

        /// <summary>
        /// 3.9: icon size in DIPs (16-128). Changing it (settings column) applies at once to every tile and is saved with the other
        /// settings. Set by <see cref="FromSettings"/> from the file (missing = 40).
        /// </summary>
        public double IconSize
        {
            get => _iconSize;
            set
            {
                var v = DisplaySizes.NormalizeIcon(value);
                if (!Set(ref _iconSize, v)) return;
                ApplySizes();
                Changed?.Invoke();
            }
        }

        /// <summary>3.9: label size in DIPs (6-32); like <see cref="IconSize"/>.</summary>
        public double TextSize
        {
            get => _textSize;
            set
            {
                var v = DisplaySizes.NormalizeText(value);
                if (!Set(ref _textSize, v)) return;
                ApplySizes();
                Changed?.Invoke();
            }
        }

        /// <summary>Gives the sizes to the layout rules and refreshes every tile.</summary>
        void ApplySizes()
        {
            DisplaySizes.Configure(_iconSize, _textSize);
            foreach (var g in Groups)
                foreach (var a in g.Apps)
                    a.RefreshSizes();
        }

        /// <summary>Ask on exit whether to show hidden desktop icons again.</summary>
        public bool AskRestoreDesktopIcons
        {
            get => _askRestore;
            set { if (Set(ref _askRestore, value)) Changed?.Invoke(); }
        }

        /// <summary>Windows desktop icons shown (not persisted: it is Windows state).</summary>
        public bool DesktopIconsVisible
        {
            get => _desktopIcons;
            set
            {
                DesktopIcons.SetVisible(value);
                RefreshDesktopIcons();
            }
        }

        /// <summary>Re-reads the desktop icons state from Explorer.</summary>
        public void RefreshDesktopIcons()
        {
            _desktopIcons = DesktopIcons.AreVisible() ?? true;
            Raise(nameof(DesktopIconsVisible));
        }

        /// <summary>Saves after a change made from the view (for example a row name).</summary>
        public void NotifyChanged() => Changed?.Invoke();

        void Renumber()
        {
            for (int i = 0; i < Groups.Count; i++) Groups[i].Index = i;
        }

        public System.Windows.Visibility EditVisibility =>
            IsEditMode ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

        public ICommand EnterEditCommand { get; }
        public ICommand ExitEditCommand { get; }
        public ICommand AddGroupCommand { get; }
        public ICommand RemoveGroupCommand { get; }
        public ICommand RemoveAppCommand { get; }
        public ICommand ExitCommand { get; }
        public ICommand OpenHelpCommand { get; }

        public event Action? RequestExit;
        public event Action? Changed;

        public ShellViewModel()
        {
            Groups.CollectionChanged += (_, e) =>
            {
                Renumber();
                // 3.12 (SL-EMPTY-HINT): follow the apps and the Visible box of every row.
                if (e.NewItems != null)
                    foreach (GroupViewModel g in e.NewItems) HookEmptyHint(g);
                Raise(nameof(ShowEmptyHint));
            };
            InitProfiles();
            EnterEditCommand = new RelayCommand(_ => IsEditMode = true);
            ExitEditCommand = new RelayCommand(_ => TryExitEditMode());
            AddGroupCommand = new RelayCommand(_ =>
            {
                Groups.Add(new GroupViewModel());
                Changed?.Invoke();
            });
            RemoveGroupCommand = new RelayCommand(p =>
            {
                if (p is GroupViewModel g) Groups.Remove(g);
                if (Groups.Count == 0) Groups.Add(new GroupViewModel());
                Changed?.Invoke();
            });
            RemoveAppCommand = new RelayCommand(p =>
            {
                if (!(p is AppItemViewModel a)) return;
                // 3.3.1: the trash icon also removes empty slots (a leftover drop-position
                // marker) and entries with no path or a missing target.
                if (a.IsGap)
                {
                    ClearGaps();
                    return;
                }
                foreach (var g in Groups)
                    if (g.Apps.Remove(a)) break;
                Changed?.Invoke();
            });
            ExitCommand = new RelayCommand(_ => RequestExit?.Invoke());
            OpenHelpCommand = new RelayCommand(_ => HelpService.Open());
        }

        public bool HasIcons => Groups.Any(g => g.Apps.Any(a => !a.IsGap && !string.IsNullOrEmpty(a.Path)));

        /// <summary>
        /// 3.12 (SL-EMPTY-HINT, spec R14): true while no visible row has an app. Empty rows then show "Drop an app here".
        /// </summary>
        public bool ShowEmptyHint => !Groups.Any(g => g.IsShown && g.Apps.Any(a => !a.IsGap && !string.IsNullOrEmpty(a.Path)));

        readonly System.Collections.Generic.HashSet<GroupViewModel> _hintHooked = new System.Collections.Generic.HashSet<GroupViewModel>();

        void HookEmptyHint(GroupViewModel g)
        {
            if (!_hintHooked.Add(g)) return;
            g.Apps.CollectionChanged += (_, __) => Raise(nameof(ShowEmptyHint));
            g.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(GroupViewModel.IsShown)) Raise(nameof(ShowEmptyHint)); };
        }

        /// <summary>
        /// Copies the state to <paramref name="s"/>. <paramref name="includeDraft"/> writes the
        /// visibility draft into the active set (Export config); Persist never does.
        /// </summary>
        public void WriteTo(AppSettings s, bool includeDraft = false)
        {
            s.Left = Left;
            s.Top = Top;
            s.Groups = Groups.Select(g => g.ToDto()).ToList();
            s.BackgroundOpacity = BackgroundOpacity;
            s.Alignment = Alignment == "Left" ? null : Alignment;
            s.RaiseEffect = RaiseEffects[RaiseEffectIndex];
            s.AskRestoreDesktopIcons = AskRestoreDesktopIcons;
            s.BackgroundColor = BackgroundColor == ColorText.Default ? null : BackgroundColor;
            s.RowBackgroundColor = RowBackgroundColor == ColorText.Default ? null : RowBackgroundColor;
            s.RowBackgroundOpacity = RowBackgroundOpacity;
            s.LaunchOnSingleClick = LaunchOnSingleClick;
            s.IconSize = IconSize;
            s.TextSize = TextSize;
            WriteExtra(s, includeDraft);
        }

        partial void WriteExtraImpl(AppSettings s, bool includeDraft);
        void WriteExtra(AppSettings s, bool includeDraft) => WriteExtraImpl(s, includeDraft);
        partial void ReadExtraImpl(AppSettings s);
        void ReadExtra(AppSettings s) => ReadExtraImpl(s);

        /// <summary>Raise effect name for the view: Off, Pulse or Flash.</summary>
        public string RaiseEffect => RaiseEffects[RaiseEffectIndex];

        public static ShellViewModel FromSettings(AppSettings s)
        {
            // 3.8 (BL-019): icon and text sizes of this configuration, set before any tile exists.
            DisplaySizes.Configure(s.IconSize, s.TextSize);
            var vm = new ShellViewModel { Left = s.Left, Top = s.Top };
            foreach (var g in s.Groups ?? new List<GroupDto>())
                vm.Groups.Add(GroupViewModel.FromDto(g));
            if (vm.Groups.Count == 0)
                vm.Groups.Add(new GroupViewModel());
            vm._opacity = Math.Max(0, Math.Min(100, s.BackgroundOpacity));
            vm._alignment = s.Alignment == "Center" || s.Alignment == "Right" ? s.Alignment! : "Left";
            int fx = Array.FindIndex(RaiseEffects, x => string.Equals(x, s.RaiseEffect, StringComparison.OrdinalIgnoreCase));
            vm._raiseEffect = fx < 0 ? 1 : fx;
            vm._askRestore = s.AskRestoreDesktopIcons;
            vm._bgColor = ColorText.Normalize(s.BackgroundColor);
            vm._rowColor = ColorText.Normalize(s.RowBackgroundColor);
            vm._rowOpacity = double.IsNaN(s.RowBackgroundOpacity) ? AppSettings.MinRowBackgroundOpacity
                : Math.Max(AppSettings.MinRowBackgroundOpacity, Math.Min(100, s.RowBackgroundOpacity));
            vm._singleClick = s.LaunchOnSingleClick;
            vm._iconSize = DisplaySizes.IconSize;
            vm._textSize = DisplaySizes.TextSize;
            vm.ReadExtra(s);
            vm.RefreshDesktopIcons();
            return vm;
        }

        public void ClearGaps()
        {
            foreach (var g in Groups)
                for (int i = g.Apps.Count - 1; i >= 0; i--)
                    if (g.Apps[i].IsGap) g.Apps.RemoveAt(i);
            _gap = null;
        }

        public void ShowGap(GroupViewModel g, int index)
        {
            if (index < 0) index = 0;
            if (_gap != null)
            {
                var host = Groups.FirstOrDefault(x => x.Apps.Contains(_gap));
                if (host == g)
                {
                    int cur = g.Apps.IndexOf(_gap);
                    if (cur >= 0 && cur < index) index--;
                    if (cur == index) return;
                }
            }
            ClearGaps();
            if (index > g.Apps.Count) index = g.Apps.Count;
            _gap = AppItemViewModel.Gap();
            g.Apps.Insert(index, _gap);
        }

        public int GapIndex(GroupViewModel g)
        {
            if (_gap == null) return g.Apps.Count;
            int i = g.Apps.IndexOf(_gap);
            return i >= 0 ? i : g.Apps.Count;
        }

        public GroupViewModel? HostOf(AppItemViewModel? a)
        {
            if (a == null) return null;
            return Groups.FirstOrDefault(g => g.Apps.Contains(a));
        }

        public void PlaceApp(GroupViewModel target, AppItemViewModel moving, int index)
        {
            foreach (var g in Groups)
            {
                int old = g.Apps.IndexOf(moving);
                if (old < 0) continue;
                g.Apps.Remove(moving);
                if (g == target && old < index) index--;
                break;
            }
            ClearGaps();
            if (index < 0) index = target.Apps.Count;
            if (index > target.Apps.Count) index = target.Apps.Count;
            target.Apps.Insert(index, moving);
            Changed?.Invoke();
        }

        /// <summary>
        /// 3.6.1: inserts an icon dropped from another ScnLauncher window (read from the drag payload)
        /// at <paramref name="index"/> (-1 = end), then clears the drop-position gap.
        /// </summary>
        public void PlaceDto(GroupViewModel target, AppDto dto, int index)
        {
            ClearGaps();
            if (index < 0 || index > target.Apps.Count) index = target.Apps.Count;
            target.Apps.Insert(index, AppItemViewModel.FromDto(dto));
            Changed?.Invoke();
        }

        /// <summary>
        /// 3.6.1: removes an icon after another ScnLauncher window accepted it with a Move.
        /// False (nothing changed) when it is no longer in any row.
        /// </summary>
        public bool RemoveApp(AppItemViewModel app)
        {
            foreach (var g in Groups)
            {
                if (!g.Apps.Remove(app)) continue;
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        public void PlaceFiles(GroupViewModel target, string[] files, int index)
        {
            ClearGaps();
            if (index < 0) index = target.Apps.Count;
            foreach (var f in files)
            {
                if (string.IsNullOrWhiteSpace(f)) continue;
                target.Apps.Insert(index++, AppItemViewModel.FromFile(f));
            }
            Changed?.Invoke();
        }

        /// <summary>Adds virtual shell items (Recycle Bin, This PC...) read from a drop.</summary>
        public void PlaceShellItems(GroupViewModel target, IEnumerable<ShellDropItem> items, int index)
        {
            ClearGaps();
            if (index < 0) index = target.Apps.Count;
            foreach (var it in items)
                target.Apps.Insert(index++, AppItemViewModel.FromShell(it));
            Changed?.Invoke();
        }

        /// <summary>Drop index shown by the row-drag insertion line, or -1 (3.2.1).</summary>
        public int RowInsertIndex { get; private set; } = -1;

        /// <summary>Shows the row-drag insertion line before row <paramref name="index"/> (Count = after the last row).</summary>
        public void ShowRowInsert(int index)
        {
            if (index < 0) index = 0;
            if (index > Groups.Count) index = Groups.Count;
            RowInsertIndex = index;
            for (int i = 0; i < Groups.Count; i++)
            {
                Groups[i].InsertBeforeVisibility = i == index ? Visibility.Visible : Visibility.Collapsed;
                Groups[i].InsertAfterVisibility = i == Groups.Count - 1 && index == Groups.Count ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        /// <summary>Hides the row-drag insertion line.</summary>
        public void ClearRowInsert()
        {
            RowInsertIndex = -1;
            foreach (var g in Groups)
            {
                g.InsertBeforeVisibility = Visibility.Collapsed;
                g.InsertAfterVisibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// Moves a row so that it lands at insertion index <paramref name="index"/>
        /// (0..Count, counted before the move, as shown by the insertion line).
        /// </summary>
        public void MoveGroupTo(GroupViewModel moving, int index)
        {
            int from = Groups.IndexOf(moving);
            if (from < 0) return;
            if (index < 0) index = 0;
            if (index > Groups.Count) index = Groups.Count;
            if (from < index) index--;
            if (index == from) return;
            Groups.Move(from, index);
            Changed?.Invoke();
        }

        public string Version => GetVersion();

        readonly EditModeConfigTitle _editTitle = new EditModeConfigTitle();

        /// <summary>3.7.1: file name (with extension) of the active settings file, or empty when none is loaded.</summary>
        public string ActiveConfigFileName => _editTitle.FileName;

        /// <summary>3.7.1: full path of the active settings file (tooltip), or empty when none is loaded.</summary>
        public string ActiveConfigFilePath => _editTitle.FilePath;

        /// <summary>3.7.1: <c> - name.json</c> after "Edit mode", or empty when no file is loaded.</summary>
        public string ActiveConfigTitleSuffix => _editTitle.Suffix;

        /// <summary>3.10 (BL-031): "ScnLauncher v3.10.0.0 - editor mode" (the file name suffix follows in the bar).</summary>
        public string EditBarTitle => EditModeConfigTitle.Prefix(Version, Properties.Resources.LabelEditorModeLower);

        /// <summary>3.7.1: hides the suffix (and its separator) when no file is loaded.</summary>
        public Visibility ActiveConfigTitleVisibility =>
            _editTitle.HasFile ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>3.7.1: sets or clears the active settings file (call again when the configuration is switched).</summary>
        public void SetActiveConfigPath(string? path)
        {
            _editTitle.SetPath(path);
            Raise(nameof(ActiveConfigFileName));
            Raise(nameof(ActiveConfigFilePath));
            Raise(nameof(ActiveConfigTitleSuffix));
            Raise(nameof(ActiveConfigTitleVisibility));
        }

        public static string GetVersion()
        {
            var asm = Assembly.GetExecutingAssembly();
            var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
                return info.Split('+')[0];
            return asm.GetName().Version?.ToString() ?? "0.0.0";
        }
    }
}
