using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScnLauncher.Services
{
    /// <summary>One bundled icon of the <c>Icons\</c> folder (3.6).</summary>
    public sealed class WindowIconEntry
    {
        internal WindowIconEntry(string file, string nameKey, string? path)
        {
            File = file;
            NameKey = nameKey;
            Path = path;
        }

        /// <summary>File name inside <c>Icons\</c>, for example <c>Cactus_Blue.ico</c>.</summary>
        public string File { get; }

        /// <summary>Resource key of the localized colour name, for example <c>IconNameBlue</c>.</summary>
        public string NameKey { get; }

        /// <summary>Full path of the file when it exists; null for Standard when <c>Icons\</c> is missing (the exe icon is used).</summary>
        public string? Path { get; }

        /// <summary>True for <see cref="WindowIcons.StandardFile"/>.</summary>
        public bool IsStandard => string.Equals(File, WindowIcons.StandardFile, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Bundled cactus icons and the <c>WindowIcon</c> setting (3.6). UI-free so the rules are unit-testable:
    /// a bad value never throws, it simply means "no custom icon" (the exe icon).
    /// </summary>
    public static class WindowIcons
    {
        /// <summary>Folder next to ScnLauncher.exe that holds the bundled icons.</summary>
        public const string FolderName = "Icons";

        /// <summary>
        /// The Standard icon (same artwork as the exe icon). Since 3.6.0.1 it is stored like the other icons
        /// (<c>"WindowIcon": "Cactus_Standard.ico"</c>); no <c>WindowIcon</c> still means the embedded exe icon.
        /// </summary>
        public const string StandardFile = "Cactus_Standard.ico";

        /// <summary>Largest icon file accepted (2 MB).</summary>
        public const long MaxBytes = 2L * 1024 * 1024;

        /// <summary>The bundled icons in picker order: (file name, resource key of the colour name).</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> Table { get; } = new[]
        {
            new KeyValuePair<string, string>(StandardFile, "IconNameStandard"),
            new KeyValuePair<string, string>("Cactus_Blue.ico", "IconNameBlue"),
            new KeyValuePair<string, string>("Cactus_Teal.ico", "IconNameTeal"),
            new KeyValuePair<string, string>("Cactus_Purple.ico", "IconNamePurple"),
            new KeyValuePair<string, string>("Cactus_Red.ico", "IconNameRed"),
            new KeyValuePair<string, string>("Cactus_Orange.ico", "IconNameOrange"),
            new KeyValuePair<string, string>("Cactus_Gold.ico", "IconNameGold"),
            new KeyValuePair<string, string>("Cactus_Pink.ico", "IconNamePink"),
            new KeyValuePair<string, string>("Cactus_Brown.ico", "IconNameBrown"),
            new KeyValuePair<string, string>("Cactus_Slate.ico", "IconNameSlate"),
        };

        static readonly Regex DrivePath = new Regex(@"^[A-Za-z]:[\\/]", RegexOptions.CultureInvariant);

        /// <summary>
        /// Full path of the icon named by a <c>WindowIcon</c> value, or null (no custom icon):
        /// a plain file name is looked up in <c>&lt;exeDir&gt;\Icons\</c>, a relative path is relative to
        /// <paramref name="exeDir"/>, a local drive path is used as given; UNC, device (<c>\\?\</c>) and URL
        /// values are ignored. The file must end with <c>.ico</c>, exist and be at most <see cref="MaxBytes"/>.
        /// </summary>
        public static string? Resolve(string? value, string exeDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(exeDir)) return null;
                var v = value!.Trim();
                if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"') v = v.Substring(1, v.Length - 2).Trim();
                if (v.Length == 0) return null;
                if (v.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || v.IndexOfAny(new[] { '*', '?', '<', '>', '|', '"' }) >= 0) return null;
                if (v.Contains("://") || v.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return null;
                if (v.StartsWith(@"\\", StringComparison.Ordinal) || v.StartsWith("//", StringComparison.Ordinal)
                    || v.StartsWith(@"\/", StringComparison.Ordinal) || v.StartsWith(@"/\", StringComparison.Ordinal)) return null;

                string full;
                if (v.IndexOf('\\') < 0 && v.IndexOf('/') < 0)
                {
                    if (v.IndexOf(':') >= 0 || v == "." || v == "..") return null;
                    full = Path.GetFullPath(Path.Combine(exeDir, FolderName, v));
                }
                else if (DrivePath.IsMatch(v))
                    full = Path.GetFullPath(v);
                else if (Path.IsPathRooted(v) || v.IndexOf(':') >= 0)
                    return null;   // "\folder\x.ico" (current drive) or "C:x.ico" (drive-relative): ambiguous
                else
                    full = Path.GetFullPath(Path.Combine(exeDir, v));

                if (!full.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) return null;
                var fi = new FileInfo(full);
                if (!fi.Exists || fi.Length == 0 || fi.Length > MaxBytes) return null;
                return fi.FullName;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Full path of the <c>Icons\</c> folder next to the exe.</summary>
        public static string FolderPath(string exeDir) => Path.Combine(exeDir, FolderName);

        /// <summary>
        /// The bundled icons that exist, in <see cref="Table"/> order. Standard is always listed (first);
        /// its <see cref="WindowIconEntry.Path"/> is null when the file is missing (the exe icon stands in).
        /// </summary>
        public static IReadOnlyList<WindowIconEntry> Available(string exeDir)
        {
            var list = new List<WindowIconEntry>();
            foreach (var kv in Table)
            {
                string? path = null;
                try
                {
                    var p = Path.Combine(FolderPath(exeDir), kv.Key);
                    var fi = new FileInfo(p);
                    if (fi.Exists && fi.Length > 0 && fi.Length <= MaxBytes) path = fi.FullName;
                }
                catch (Exception) { path = null; }
                if (path != null || string.Equals(kv.Key, StandardFile, StringComparison.OrdinalIgnoreCase))
                    list.Add(new WindowIconEntry(kv.Key, kv.Value, path));
            }
            return list;
        }

        /// <summary>
        /// Value to store in <c>WindowIcon</c> for a picked bundled file (3.6.0.1): the bundled file name with
        /// its table spelling, Standard included (<see cref="StandardFile"/>); nothing picked = Standard.
        /// </summary>
        public static string ToSettingsValue(string? file)
        {
            if (string.IsNullOrWhiteSpace(file)) return StandardFile;
            var name = file!.Trim();
            var hit = Table.FirstOrDefault(kv => string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase));
            return hit.Key ?? name;
        }

        /// <summary>
        /// Bundled file name matching a resolved icon path (for the picker's default selection), or
        /// <see cref="StandardFile"/> when the path is null or not one of the bundled icons.
        /// </summary>
        public static string BundledFileFor(string? resolvedPath, string exeDir)
        {
            if (resolvedPath == null) return StandardFile;
            try
            {
                var dir = Path.GetFullPath(FolderPath(exeDir)).TrimEnd('\\', '/');
                var parent = Path.GetDirectoryName(Path.GetFullPath(resolvedPath));
                var name = Path.GetFileName(resolvedPath);
                if (string.Equals(parent, dir, StringComparison.OrdinalIgnoreCase))
                {
                    var hit = Table.FirstOrDefault(kv => string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase));
                    if (hit.Key != null) return hit.Key;
                }
            }
            catch (Exception) { }
            return StandardFile;
        }

        /// <summary>Shortcut <c>IconLocation</c>: <c>"&lt;icon&gt;,0"</c>, or <c>"&lt;exe&gt;,0"</c> when there is no icon file.</summary>
        public static string ShortcutIconLocation(string exePath, string? resolvedIconPath) =>
            (string.IsNullOrEmpty(resolvedIconPath) ? exePath : resolvedIconPath!) + ",0";
    }
}
