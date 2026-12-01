using System;
using System.Collections.Generic;

namespace ScnLauncher.ViewModels
{
    /// <summary>A visible-row set. The built-in "All" set shows every row and cannot be edited.</summary>
    public class ProfileViewModel : ObservableObject
    {
        string _name = "";

        /// <summary>Name shown in the selector and the tray menu.</summary>
        public string Name { get => _name; set => Set(ref _name, value ?? ""); }

        /// <summary>True for the built-in "All" set.</summary>
        public bool IsBuiltIn { get; set; }

        /// <summary>Ids of rows hidden in this set.</summary>
        public HashSet<string> HiddenRowIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <inheritdoc/>
        public override string ToString() => Name;
    }
}
