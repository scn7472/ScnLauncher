using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using ScnLauncher.Models;

/// <summary>
/// Reads and writes the per-user <c>settings.json</c>.
/// Does not own UI. Callers decide when to save and how to show errors.
/// </summary>

namespace ScnLauncher.Services
{
    /// <summary>Result of <see cref="SettingsStore.TryLoadStrict"/>.</summary>
    public enum SettingsLoadResult
    {
        /// <summary>Loaded, or the file does not exist yet (defaults; created on the first save).</summary>
        Ok,
        /// <summary>The file exists but cannot be read or is not valid settings JSON. It is left unchanged.</summary>
        Invalid,
        /// <summary>The file does not exist and its folder cannot be created.</summary>
        FolderError
    }

    /// <summary>
    /// File-backed settings under %AppData%\ScnLauncher, or another file given with <c>--config</c> (3.3).
    /// Uses DataContractJsonSerializer (part of .NET Framework, no extra DLL).
    /// Files written by 2.0.x (System.Text.Json, PascalCase names) load unchanged.
    /// </summary>
    public class SettingsStore
    {
        /// <summary>Folder name under AppData.</summary>
        public const string AppName = "ScnLauncher";

        static DataContractJsonSerializer NewSerializer() =>
            new DataContractJsonSerializer(typeof(AppSettings));

        readonly string? _customPath;

        /// <summary>Store on the default file <see cref="DefaultPath"/>.</summary>
        public SettingsStore() : this(null) { }

        /// <summary>Store on <paramref name="path"/> (full path), or on the default file when null/empty (3.3).</summary>
        public SettingsStore(string? path)
        {
            _customPath = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
        }

        /// <summary>Default user settings file: %AppData%\ScnLauncher\settings.json.</summary>
        public static string DefaultPath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                AppName, "settings.json");

        /// <summary>True when the file was given with <c>--config</c>.</summary>
        public bool IsCustomPath => _customPath != null;

        /// <summary>Settings file used by this process: the <c>--config</c> file or <see cref="DefaultPath"/>.</summary>
        public string ActivePath => _customPath ?? DefaultPath;

        /// <summary>
        /// Loads the user settings file.
        /// Returns an empty <see cref="AppSettings"/> if it does not exist or JSON is invalid.
        /// Older files that contain a <c>Windows</c> array are migrated: position comes
        /// from the first window, and groups of every window are appended in order.
        /// </summary>
        public AppSettings Load()
        {
            var p = ActivePath;
            if (!File.Exists(p)) return NewFile();
            try { return Parse(File.ReadAllText(p, Encoding.UTF8)); }
            catch { return NewFile(); }
        }

        /// <summary>
        /// Settings for a file that does not exist yet (3.4.1): row opacity
        /// <see cref="AppSettings.DefaultRowBackgroundOpacity"/> (50 %). Existing files keep their value.
        /// </summary>
        public static AppSettings NewFile() => new AppSettings { RowBackgroundOpacity = AppSettings.DefaultRowBackgroundOpacity };

        /// <summary>
        /// Strict load for a <c>--config</c> file (3.3): an existing file must be valid settings
        /// JSON (otherwise <see cref="SettingsLoadResult.Invalid"/>, file untouched); a missing file
        /// gives defaults after its folder is created (<see cref="SettingsLoadResult.FolderError"/>
        /// when that fails).
        /// </summary>
        public SettingsLoadResult TryLoadStrict(out AppSettings settings, out string error)
        {
            settings = new AppSettings();
            error = "";
            var p = ActivePath;
            if (File.Exists(p))
            {
                try
                {
                    settings = Parse(File.ReadAllText(p, Encoding.UTF8));
                    return SettingsLoadResult.Ok;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    return SettingsLoadResult.Invalid;
                }
            }
            if (Directory.Exists(p))
            {
                error = "This path is a folder.";
                return SettingsLoadResult.Invalid;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                settings = NewFile();
                return SettingsLoadResult.Ok;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return SettingsLoadResult.FolderError;
            }
        }

        /// <summary>Parses settings JSON text (also used by tests).</summary>
        public static AppSettings Parse(string json)
        {
            AppSettings? settings;
            using (var ms = new MemoryStream(new UTF8Encoding(false).GetBytes(json.TrimStart('\uFEFF'))))
                settings = NewSerializer().ReadObject(ms) as AppSettings;
            settings ??= new AppSettings();
            settings.Groups ??= new List<GroupDto>();
            MigrateLegacyWindows(settings);
            Normalize(settings);
            NormalizeProfiles(settings);
            return settings;
        }

        /// <summary>
        /// If the file still used the multi-window <c>Windows</c> array,
        /// copies position from the first window and appends every window's groups.
        /// </summary>
        static void MigrateLegacyWindows(AppSettings settings)
        {
            var list = settings.LegacyWindows;
            settings.LegacyWindows = null;
            if (list == null || list.Count == 0) return;

            var first = list[0];
            settings.Left = first.Left;
            settings.Top = first.Top;
            settings.LeftRatio = first.LeftRatio;
            settings.TopRatio = first.TopRatio;
            settings.Groups = new List<GroupDto>();
            foreach (var w in list)
                if (w?.Groups != null) settings.Groups.AddRange(w.Groups);
        }

        /// <summary>Replaces nulls left by missing JSON members.</summary>
        static void Normalize(AppSettings s)
        {
            s.Groups.RemoveAll(g => g == null);
            foreach (var g in s.Groups)
            {
                g.Name ??= "";
                if (string.IsNullOrWhiteSpace(g.Id)) g.Id = Guid.NewGuid().ToString();
                g.Apps ??= new List<AppDto>();
                // 3.3.1: entries with no path at all are dropped on load (nothing to launch).
                // Entries whose target is missing are kept: the drive may be disconnected.
                g.Apps.RemoveAll(a => a == null || string.IsNullOrWhiteSpace(a.Path));
                foreach (var a in g.Apps)
                {
                    a.Name ??= "";
                    a.Path ??= "";
                }
            }
            // 3.3.1.3: row opacity has a hard minimum of 10 % (any file: settings, --config, import).
            if (!(s.RowBackgroundOpacity >= AppSettings.MinRowBackgroundOpacity))
                s.RowBackgroundOpacity = AppSettings.MinRowBackgroundOpacity;
        }

        static void NormalizeProfiles(AppSettings s)
        {
            if (s.Profiles == null) return;
            s.Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Name));
            foreach (var p in s.Profiles) p.HiddenRowIds ??= new List<string>();
        }

        /// <summary>Serializes settings as indented UTF-8 JSON.</summary>
        public static string ToJson(AppSettings settings)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                {
                    NewSerializer().WriteObject(w, settings);
                    w.Flush();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        /// <summary>
        /// Writes <paramref name="settings"/> to <see cref="ActivePath"/> via a .tmp file.
        /// The new format has no <c>Windows</c> array.
        /// </summary>
        /// <returns>
        /// <see langword="false"/> if there are no icons (refuses to wipe a good file)
        /// or if the disk write fails.
        /// </returns>
        public bool Save(AppSettings settings)
        {
            if (!HasIcons(settings)) return false;
            try
            {
                WriteAtomic(settings);
                return true;
            }
            catch { return false; }
        }

        /// <summary>True when at least one row has at least one icon (an empty file is never written).</summary>
        public static bool HasIcons(AppSettings settings) =>
            settings.Groups != null && settings.Groups.Exists(g => g?.Apps != null && g.Apps.Count > 0);

        /// <summary>
        /// Writes <paramref name="settings"/> to <see cref="ActivePath"/>: full text to a .tmp file in the
        /// same folder, then <see cref="File.Replace(string, string, string)"/> (or a move for a new file),
        /// so the file is never left half written (3.4). Throws on failure; does not check for icons.
        /// </summary>
        public void WriteAtomic(AppSettings settings)
        {
            settings.LegacyWindows = null;
            var path = ActivePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, ToJson(settings), new UTF8Encoding(false));
            try
            {
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (IOException)
            {
                // Some file systems (network shares, FAT) do not support Replace: fall back to copy.
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
        }

        /// <summary>
        /// Read-only load for ScnLauncher.Cli (3.4): an existing file must be valid settings JSON
        /// (<see cref="SettingsLoadResult.Invalid"/> otherwise, file untouched); a missing file gives
        /// defaults. Unlike <see cref="TryLoadStrict"/>, nothing is created on disk.
        /// </summary>
        public SettingsLoadResult TryLoadReadOnly(out AppSettings settings, out string error)
        {
            settings = new AppSettings();
            error = "";
            var p = ActivePath;
            if (Directory.Exists(p))
            {
                error = "This path is a folder.";
                return SettingsLoadResult.Invalid;
            }
            if (!File.Exists(p)) { settings = NewFile(); return SettingsLoadResult.Ok; }
            try
            {
                settings = Parse(File.ReadAllText(p, Encoding.UTF8));
                return SettingsLoadResult.Ok;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return SettingsLoadResult.Invalid;
            }
        }
    }
}
