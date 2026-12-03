using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using ScnLauncher.Models;
using ScnLauncher.Services;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher.ViewModels
{
    /// <summary>
    /// 3.1: visible-row sets (not full profiles).
    /// 3.2: the Visible check boxes are a draft; they change a set only through
    /// Update profile or Save as new profile.
    /// </summary>
    public partial class ShellViewModel
    {
        ProfileViewModel _selected = null!;
        bool _applying;
        bool _selectingInternally;

        /// <summary>Built-in "All" first, then user sets.</summary>
        public ObservableCollection<ProfileViewModel> Profiles { get; } = new ObservableCollection<ProfileViewModel>();

        /// <summary>
        /// Active set. Switching while the visibility draft has unsaved changes asks to
        /// discard them; Cancel keeps the current set and the draft.
        /// </summary>
        public ProfileViewModel SelectedProfile
        {
            get => _selected;
            set
            {
                if (value == null || value == _selected) return;
                if (!_selectingInternally && !ConfirmDiscardDraft())
                {
                    // Put the combo (or the tray check mark) back on the current set.
                    Application.Current?.Dispatcher.BeginInvoke(new Action(() => Raise(nameof(SelectedProfile))));
                    return;
                }
                _selected = value;
                Raise();
                Raise(nameof(IsProfileEditable));
                ApplyProfile();
                Changed?.Invoke();
            }
        }

        /// <summary>False for the built-in "All" set (rename, delete and update disabled).</summary>
        public bool IsProfileEditable => _selected != null && !_selected.IsBuiltIn;

        /// <summary>True when the Visible check boxes differ from the active set.</summary>
        public bool HasUnsavedVisibility =>
            _selected != null && Groups.Any(g => g.IsShown != IsSavedShown(g));

        /// <summary>Update profile is enabled: user set and unsaved visibility changes.</summary>
        public bool CanUpdateProfile => IsProfileEditable && HasUnsavedVisibility;

        /// <summary>Writes the visibility draft to the active set.</summary>
        public ICommand UpdateProfileCommand { get; private set; } = null!;
        /// <summary>Creates a new set from the visibility draft and selects it.</summary>
        public ICommand SaveAsNewProfileCommand { get; private set; } = null!;
        /// <summary>Renames the active set.</summary>
        public ICommand RenameProfileCommand { get; private set; } = null!;
        /// <summary>Deletes the active set.</summary>
        public ICommand DeleteProfileCommand { get; private set; } = null!;

        /// <summary>Asks the view for a name: (title, initial value) returns the name or null.</summary>
        public Func<string, string, string?>? RequestName { get; set; }

        /// <summary>Asks the view for a yes/no confirmation.</summary>
        public Func<string, bool>? RequestConfirm { get; set; }

        /// <summary>Asks the view whether to discard unsaved visibility changes (true = Discard).</summary>
        public Func<bool>? RequestDiscard { get; set; }

        void InitProfiles()
        {
            var all = new ProfileViewModel { Name = Lang.ProfileAll, IsBuiltIn = true };
            Profiles.Add(all);
            _selected = all;
            Groups.CollectionChanged += Groups_Changed;
            UpdateProfileCommand = new RelayCommand(_ =>
            {
                if (!CanUpdateProfile) return;
                _selected.HiddenRowIds.Clear();
                foreach (var g in Groups)
                    if (!g.IsShown) _selected.HiddenRowIds.Add(g.Id);
                DraftChanged();
                Changed?.Invoke();
            });
            SaveAsNewProfileCommand = new RelayCommand(_ =>
            {
                var name = AskName(Lang.ButtonSaveAsNewProfile, string.Format(Lang.DefaultSetNameFormat, Profiles.Count));
                if (name == null) return;
                var p = new ProfileViewModel { Name = name };
                foreach (var g in Groups)
                    if (!g.IsShown) p.HiddenRowIds.Add(g.Id);
                Profiles.Add(p);
                SelectInternally(p);
            });
            RenameProfileCommand = new RelayCommand(_ =>
            {
                if (!IsProfileEditable) return;
                var name = AskName(Lang.TooltipRenameSet, _selected.Name, _selected);
                if (name == null || name == _selected.Name) return;
                _selected.Name = name;
                Changed?.Invoke();
            });
            DeleteProfileCommand = new RelayCommand(_ =>
            {
                if (!IsProfileEditable) return;
                if (RequestConfirm != null && !RequestConfirm(string.Format(Lang.MsgDeleteSetFormat, _selected.Name))) return;
                var p = _selected;
                SelectInternally(Profiles[0]);
                Profiles.Remove(p);
                Changed?.Invoke();
            });
        }

        /// <summary>Selects a set without the discard prompt (the draft is replaced on purpose).</summary>
        void SelectInternally(ProfileViewModel p)
        {
            _selectingInternally = true;
            try { SelectedProfile = p; }
            finally { _selectingInternally = false; }
            if (_selected == p) DraftChanged();
        }

        /// <summary>True when Export config may remove the visible rows: at least one row is hidden (3.6).</summary>
        public bool CanRemoveVisibleRows => ExportRules.CanRemoveVisibleRows(Groups.Select(g => g.IsShown));

        /// <summary>
        /// 3.6 Export config, "Remove the visible rows": deletes the rows shown on screen (the rows just
        /// exported, visibility draft included). Refused (returns 0) when every row is visible, so the
        /// configuration is never emptied. A user set is replaced by the built-in All set, so every
        /// remaining row is shown. The caller then writes the file (atomic write, even when no icon is left).
        /// </summary>
        public int RemoveShownRows()
        {
            if (!CanRemoveVisibleRows) return 0;
            var shown = Groups.Where(g => g.IsShown).ToList();
            foreach (var g in shown) Groups.Remove(g);
            if (_selected != null && !_selected.IsBuiltIn) SelectInternally(Profiles[0]);
            ApplyProfile();
            return shown.Count;
        }

        /// <summary>
        /// True when there is nothing to lose, or the user chose Discard.
        /// The caller then resets the draft (ApplyProfile).
        /// </summary>
        bool ConfirmDiscardDraft()
        {
            if (!HasUnsavedVisibility) return true;
            return RequestDiscard?.Invoke() ?? true;
        }

        /// <summary>Leaves Edit mode; asks first when the visibility draft has unsaved changes.</summary>
        public void TryExitEditMode()
        {
            if (!IsEditMode) return;
            if (!ConfirmDiscardDraft()) return;
            IsEditMode = false;
        }

        /// <summary>Trimmed, unique name, or null when cancelled or empty.</summary>
        string? AskName(string title, string initial, ProfileViewModel? self = null)
        {
            var name = RequestName?.Invoke(title, initial)?.Trim();
            if (string.IsNullOrEmpty(name)) return null;
            var baseName = name!;
            for (int n = 2; Profiles.Any(p => p != self && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); n++)
                name = baseName + " (" + n + ")";
            return name;
        }

        bool IsSavedShown(GroupViewModel g) => _selected.IsBuiltIn || !_selected.HiddenRowIds.Contains(g.Id);

        void Groups_Changed(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
                foreach (GroupViewModel g in e.OldItems) g.PropertyChanged -= Group_PropertyChanged;
            if (e.NewItems != null)
                foreach (GroupViewModel g in e.NewItems) { g.PropertyChanged -= Group_PropertyChanged; g.PropertyChanged += Group_PropertyChanged; }
            // Keep the draft (rows can be added, deleted or moved while editing).
            RefreshRows();
            DraftChanged();
        }

        void Group_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_applying || e.PropertyName != nameof(GroupViewModel.IsShown) || !(sender is GroupViewModel g)) return;
            RefreshRow(g);
            DraftChanged();
        }

        void DraftChanged()
        {
            Raise(nameof(HasUnsavedVisibility));
            Raise(nameof(CanUpdateProfile));
        }

        /// <summary>Resets the Visible check boxes to the active set, then updates the rows.</summary>
        public void ApplyProfile()
        {
            if (_selected == null) return;
            _applying = true;
            try
            {
                foreach (var g in Groups) g.IsShown = IsSavedShown(g);
            }
            finally { _applying = false; }
            RefreshRows();
            DraftChanged();
        }

        void RefreshRows()
        {
            foreach (var g in Groups) RefreshRow(g);
        }

        /// <summary>Normal mode hides unchecked rows; Edit mode shows every row and dims unchecked ones.</summary>
        void RefreshRow(GroupViewModel g)
        {
            g.RowVisibility = g.IsShown || IsEditMode ? Visibility.Visible : Visibility.Collapsed;
            g.RowOpacity = g.IsShown ? 1 : 0.45;
        }

        partial void OnEditModeChangedImpl() => ApplyProfile();

        partial void WriteExtraImpl(AppSettings s, bool includeDraft)
        {
            // Persist writes saved sets only. Export config (includeDraft) writes the
            // check boxes as shown on screen into the active user set.
            var ids = Groups.Select(g => g.Id).ToList();
            var list = Profiles.Where(p => !p.IsBuiltIn).Select(p => new ProfileDto
            {
                Name = p.Name,
                HiddenRowIds = includeDraft && p == _selected
                    ? Groups.Where(g => !g.IsShown).Select(g => g.Id).ToList()
                    : p.HiddenRowIds.Where(id => ids.Contains(id, StringComparer.OrdinalIgnoreCase)).ToList()
            }).ToList();
            s.Profiles = list.Count == 0 ? null : list;
            s.ActiveProfile = _selected == null || _selected.IsBuiltIn ? null : _selected.Name;
        }

        partial void ReadExtraImpl(AppSettings s)
        {
            foreach (var dto in s.Profiles ?? new System.Collections.Generic.List<ProfileDto>())
            {
                var name = (dto.Name ?? "").Trim();
                if (name.Length == 0 || Profiles.Any(p => !p.IsBuiltIn && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
                var p = new ProfileViewModel { Name = name };
                foreach (var id in dto.HiddenRowIds ?? new System.Collections.Generic.List<string>())
                    if (!string.IsNullOrWhiteSpace(id)) p.HiddenRowIds.Add(id);
                Profiles.Add(p);
            }
            _selected = Profiles.FirstOrDefault(p => !p.IsBuiltIn && string.Equals(p.Name, s.ActiveProfile, StringComparison.OrdinalIgnoreCase)) ?? Profiles[0];
            Raise(nameof(SelectedProfile));
            Raise(nameof(IsProfileEditable));
            ApplyProfile();
        }
    }
}
