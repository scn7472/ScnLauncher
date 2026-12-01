using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using ScnLauncher.Models;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher.ViewModels
{
    /// <summary>One row of icons.</summary>
    public class GroupViewModel : ObservableObject
    {
        string _name = "";
        int _index;
        bool _shown = true;
        Visibility _rowVisibility = Visibility.Visible;
        double _rowOpacity = 1;
        Visibility _insertBefore = Visibility.Collapsed;
        Visibility _insertAfter = Visibility.Collapsed;

        /// <summary>Stable row id (GUID string) used by visible-row sets.</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>Visible check box beside the row name (3.2: a draft until Update profile or Save as new profile).</summary>
        public bool IsShown { get => _shown; set => Set(ref _shown, value); }

        /// <summary>Collapsed in normal mode when hidden by the active set.</summary>
        public Visibility RowVisibility { get => _rowVisibility; set => Set(ref _rowVisibility, value); }

        /// <summary>Dimmed in Edit mode when hidden by the active set.</summary>
        public double RowOpacity { get => _rowOpacity; set => Set(ref _rowOpacity, value); }

        /// <summary>Row-drag insertion line above this row (3.2.1).</summary>
        public Visibility InsertBeforeVisibility { get => _insertBefore; set => Set(ref _insertBefore, value); }

        /// <summary>Row-drag insertion line below this row; used only for the last row (3.2.1).</summary>
        public Visibility InsertAfterVisibility { get => _insertAfter; set => Set(ref _insertAfter, value); }

        /// <summary>Row name, edited in Edit mode. Empty shows the "Row n" placeholder.</summary>
        public string Name
        {
            get => _name;
            set
            {
                if (Set(ref _name, value ?? ""))
                {
                    Raise(nameof(DisplayName));
                    Raise(nameof(PlaceholderVisibility));
                }
            }
        }

        /// <summary>Zero-based position, kept up to date by the shell view-model.</summary>
        public int Index
        {
            get => _index;
            set
            {
                if (Set(ref _index, value))
                {
                    Raise(nameof(Placeholder));
                    Raise(nameof(DisplayName));
                }
            }
        }

        /// <summary>Localized "Row n".</summary>
        public string Placeholder => string.Format(Lang.PlaceholderRowFormat, Index + 1);

        /// <summary>Name, or the placeholder when empty.</summary>
        public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Placeholder : Name;

        /// <summary>Placeholder text visible only while the name is empty.</summary>
        public Visibility PlaceholderVisibility => string.IsNullOrEmpty(Name) ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Icons in display order (may include one gap marker while dragging).</summary>
        public ObservableCollection<AppItemViewModel> Apps { get; } = new ObservableCollection<AppItemViewModel>();

        /// <summary>Settings DTO without the gap marker.</summary>
        public GroupDto ToDto() => new GroupDto
        {
            Id = Id,
            Name = Name,
            Apps = Apps.Where(a => !a.IsGap && !string.IsNullOrEmpty(a.Path))
                       .Select(a => a.ToDto()).ToList()
        };

        /// <summary>From settings.</summary>
        public static GroupViewModel FromDto(GroupDto dto)
        {
            var g = new GroupViewModel { Name = dto.Name ?? "" };
            if (!string.IsNullOrWhiteSpace(dto.Id)) g.Id = dto.Id!;
            foreach (var a in dto.Apps ?? new System.Collections.Generic.List<AppDto>())
                if (!string.IsNullOrEmpty(a.Path))
                    g.Apps.Add(AppItemViewModel.FromDto(a));
            return g;
        }
    }
}
