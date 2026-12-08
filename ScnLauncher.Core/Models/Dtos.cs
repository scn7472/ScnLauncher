using System.Collections.Generic;
using System.Runtime.Serialization;

/// <summary>
/// JSON-serializable types for settings (DataContractJsonSerializer). No UI, no icons, no commands.
/// Mapped to/from view-models in <c>WriteTo</c> / <c>FromSettings</c>.
/// </summary>

namespace ScnLauncher.Models
{
    /// <summary>
    /// Root of the settings file: position and rows of the single launcher window.
    /// Unknown properties (for example a legacy <c>Store</c> field) are ignored on load.
    /// A legacy <c>Windows</c> array is read into <see cref="LegacyWindows"/> and migrated
    /// in <c>SettingsStore</c>. Constructors do not run during deserialization, so defaults
    /// are applied in <see cref="SetDefaults"/>.
    /// </summary>
    [DataContract]
    public class AppSettings
    {
        public AppSettings() => SetDefaults();

        [OnDeserializing]
        void OnDeserializing(StreamingContext c) => SetDefaults();

        void SetDefaults()
        {
            Left = 80;
            Top = 80;
            Groups = new List<GroupDto>();
        }

        /// <summary>Screen X of the window, in DIPs.</summary>
        [DataMember(Order = 0)] public double Left { get; set; }

        /// <summary>Screen Y of the window, in DIPs.</summary>
        [DataMember(Order = 1)] public double Top { get; set; }

        /// <summary>Screen X of the window, as a fraction of the screen width when saved.</summary>
        [DataMember(Order = 2)] public double LeftRatio { get; set; }

        /// <summary>Screen Y of the window, as a fraction of the screen height when saved.</summary>
        [DataMember(Order = 3)] public double TopRatio { get; set; }

        /// <summary>Rows shown in the window, top to bottom.</summary>
        [DataMember(Order = 4)] public List<GroupDto> Groups { get; set; } = new List<GroupDto>();

        /// <summary>Screen width at save time.</summary>
        [DataMember(Order = 5)] public double ScreenWidth { get; set; }

        /// <summary>Screen height at save time.</summary>
        [DataMember(Order = 6)] public double ScreenHeight { get; set; }

        /// <summary>
        /// Attention effect when the window is raised: <c>Off</c>, <c>Pulse</c> (accent border, default)
        /// or <c>Flash</c> (accent background). Null/unknown = Pulse. (3.0)
        /// </summary>
        [DataMember(Order = 7, EmitDefaultValue = false)] public string? RaiseEffect { get; set; }

        /// <summary>Background opacity in normal mode, 0-100 %. Default 0 = fully transparent. (3.0)</summary>
        [DataMember(Order = 8, EmitDefaultValue = false)] public double BackgroundOpacity { get; set; }

        /// <summary>Icon alignment in rows: <c>Left</c> (default), <c>Center</c> or <c>Right</c>. (3.0)</summary>
        [DataMember(Order = 9, EmitDefaultValue = false)] public string? Alignment { get; set; }

        /// <summary>When true and desktop icons are hidden, ask on exit whether to show them again. (3.0)</summary>
        [DataMember(Order = 10, EmitDefaultValue = false)] public bool AskRestoreDesktopIcons { get; set; }

        /// <summary>Named visible-row sets (3.1). The built-in "All" set is not stored.</summary>
        [DataMember(Order = 11, EmitDefaultValue = false)] public List<ProfileDto>? Profiles { get; set; }

        /// <summary>Name of the active set; null/empty or unknown = built-in "All". (3.1)</summary>
        [DataMember(Order = 12, EmitDefaultValue = false)] public string? ActiveProfile { get; set; }

        /// <summary>Window background colour in normal mode, <c>#RRGGBB</c>; null = <c>#202020</c>. (3.2)</summary>
        [DataMember(Order = 13, EmitDefaultValue = false)] public string? BackgroundColor { get; set; }

        /// <summary>Row background colour, <c>#RRGGBB</c>; null = <c>#202020</c>. (3.2)</summary>
        [DataMember(Order = 14, EmitDefaultValue = false)] public string? RowBackgroundColor { get; set; }

        /// <summary>
        /// Row background opacity, 10-100 %. Values below <see cref="MinRowBackgroundOpacity"/>
        /// (including a missing value) are raised to it on load (3.3.1.3). (3.2)
        /// </summary>
        [DataMember(Order = 15, EmitDefaultValue = false)] public double RowBackgroundOpacity { get; set; }

        /// <summary>
        /// Lowest row opacity (3.3.1.3): a fully transparent row of a layered window is not
        /// hit-testable, so a right-click on it could not open Edit mode.
        /// </summary>
        public const double MinRowBackgroundOpacity = 10;

        /// <summary>
        /// Row opacity of a brand-new settings file (3.4.1): first run, or a missing <c>--config</c> file.
        /// Set only by <see cref="ScnLauncher.Services.SettingsStore.NewFile"/>, never in
        /// <see cref="SetDefaults"/>: a stored file without the field still loads as 10 (3.3.1.3).
        /// </summary>
        public const double DefaultRowBackgroundOpacity = 50;

        /// <summary>Launch with a single click in normal mode; false = double-click (default). (3.3)</summary>
        [DataMember(Order = 16, EmitDefaultValue = false)] public bool LaunchOnSingleClick { get; set; }

        /// <summary>
        /// Icon of this configuration (3.6): a file name inside the <c>Icons\</c> folder next to the exe
        /// (for example <c>Cactus_Blue.ico</c>), or a full local path to an <c>.ico</c>. Exports write the picked icon, Standard included
        /// (<c>Cactus_Standard.ico</c>, 3.6.0.1). Null, or a missing/invalid file = the embedded exe icon. Resolved by <see cref="ScnLauncher.Services.WindowIcons.Resolve"/>; never a network path.
        /// </summary>
        [DataMember(Order = 17, EmitDefaultValue = false)] public string? WindowIcon { get; set; }

        /// <summary>
        /// Size of the icons in DIPs (3.8). Missing or 0 = 40, the size used before 3.8; values are kept in 16-128 when used
        /// (<see cref="ScnLauncher.Services.DisplaySizes.NormalizeIcon"/>). Independent of <see cref="TextSize"/>.
        /// </summary>
        [DataMember(Order = 18, EmitDefaultValue = false)] public double IconSize { get; set; }

        /// <summary>
        /// Size of the text under the icons in DIPs (3.8). Missing or 0 = 10, the size used before 3.8; values are kept in 6-32 when used
        /// (<see cref="ScnLauncher.Services.DisplaySizes.NormalizeText"/>). Independent of <see cref="IconSize"/>.
        /// </summary>
        [DataMember(Order = 19, EmitDefaultValue = false)] public double TextSize { get; set; }
        /// <summary>Legacy multi-window array (read only; never written).</summary>
        [DataMember(Name = "Windows", EmitDefaultValue = false, Order = 99)]
        internal List<LegacyWindowDto>? LegacyWindows { get; set; }
    }

    /// <summary>Shape of one element of a legacy <c>Windows</c> array. Used only on load.</summary>
    [DataContract]
    internal class LegacyWindowDto
    {
        [DataMember] public double Left { get; set; }
        [DataMember] public double Top { get; set; }
        [DataMember] public double LeftRatio { get; set; }
        [DataMember] public double TopRatio { get; set; }
        [DataMember] public List<GroupDto>? Groups { get; set; }
    }

    /// <summary>
    /// One horizontal row of shortcuts.
    /// </summary>
    [DataContract]
    public class GroupDto
    {
        /// <summary>Stable row id (GUID), generated on load when missing. (3.1)</summary>
        [DataMember(Order = 0, EmitDefaultValue = false)] public string? Id { get; set; }

        /// <summary>Internal row name (not shown in the compact UI).</summary>
        [DataMember(Order = 1)] public string Name { get; set; } = "";

        /// <summary>Shortcuts in display order.</summary>
        [DataMember(Order = 2)] public List<AppDto> Apps { get; set; } = new List<AppDto>();
    }

    /// <summary>
    /// A visible-row set (3.1). Stores the HIDDEN row ids, so rows added later are visible
    /// in every set.
    /// </summary>
    [DataContract]
    public class ProfileDto
    {
        /// <summary>Set name shown in the selector.</summary>
        [DataMember(Order = 0)] public string Name { get; set; } = "";

        /// <summary>Ids of rows hidden in this set.</summary>
        [DataMember(Order = 1)] public List<string> HiddenRowIds { get; set; } = new List<string>();
    }

    /// <summary>
    /// One launchable item. <see cref="Path"/> is the file that will be opened.
    /// </summary>
    [DataContract]
    public class AppDto
    {
        /// <summary>Label under the icon.</summary>
        [DataMember(Order = 0)] public string Name { get; set; } = "";

        /// <summary>
        /// Full path to .exe, .lnk, .chm, etc.
        /// A simple .lnk may already have been flattened to its target exe.
        /// </summary>
        [DataMember(Order = 1)] public string Path { get; set; } = "";

        /// <summary>
        /// <c>File</c>, <c>Folder</c> or <c>Shell</c> (virtual item such as
        /// <c>shell:::{645FF040-5081-101B-9F08-00AA002F954E}</c>). Optional: inferred from
        /// <see cref="Path"/> when absent (files written before 3.0). (3.0)
        /// </summary>
        [DataMember(Order = 2, EmitDefaultValue = false)] public string? Kind { get; set; }
    }
}
