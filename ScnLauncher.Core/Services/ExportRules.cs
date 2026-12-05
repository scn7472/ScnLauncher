using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScnLauncher.Services
{
    /// <summary>Pure rules of the Export config window (3.6), kept UI-free for unit tests.</summary>
    public static class ExportRules
    {
        /// <summary>
        /// "Remove the visible rows" is allowed only when at least one row is hidden, so the current
        /// configuration can never be emptied by an export. <paramref name="rowShown"/>
        /// holds one value per row: true when the row is visible (exported).
        /// </summary>
        public static bool CanRemoveVisibleRows(IEnumerable<bool> rowShown) => rowShown != null && rowShown.Any(shown => !shown);

        /// <summary>
        /// Path proposed in the Export config window: <paramref name="fileName"/> in <paramref name="folder"/>,
        /// or <c>name (2).json</c>, <c>name (3).json</c>... when that file exists (so the proposal is never the
        /// running config nor an existing file).
        /// </summary>
        public static string FreeFilePath(string folder, string fileName)
        {
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            var ext = Path.GetExtension(fileName);
            var path = Path.Combine(folder, fileName);
            for (int n = 2; (File.Exists(path) || Directory.Exists(path)) && n < 10000; n++)
                path = Path.Combine(folder, baseName + " (" + n + ")" + ext);
            return path;
        }

        static readonly string[] ReservedNames =
        {
            "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>Longest base name proposed (characters).</summary>
        public const int MaxSuggestedNameLength = 100;

        /// <summary>
        /// 3.6.1: export file name proposed from a row name (the first visible row): invalid file-name and
        /// control characters become <c>_</c>, leading/trailing dots and spaces are trimmed, a Windows
        /// device name (CON, PRN, AUX, NUL, COM1–9, LPT1–9, also before an extension) gets a trailing
        /// <c>_</c>, long names are cut, and <c>.json</c> is appended. Null when nothing usable is left
        /// (no name, or no letter or digit), so the caller falls back to the usual name.
        /// </summary>
        public static string? SuggestedFileName(string? rowName)
        {
            if (string.IsNullOrWhiteSpace(rowName)) return null;
            var bad = Path.GetInvalidFileNameChars();
            var sb = new System.Text.StringBuilder(rowName!.Length);
            foreach (var c in rowName!.Trim())
                sb.Append(char.IsControl(c) || Array.IndexOf(bad, c) >= 0 ? '_' : c);
            var name = sb.ToString().Trim(' ', '.');
            if (name.Length > MaxSuggestedNameLength) name = name.Substring(0, MaxSuggestedNameLength).TrimEnd(' ', '.');
            if (!name.Any(char.IsLetterOrDigit)) return null;
            var stem = name.Split('.')[0].TrimEnd(' ');
            if (ReservedNames.Any(r => string.Equals(r, stem, StringComparison.OrdinalIgnoreCase)))
                name = stem + "_" + name.Substring(name.Split('.')[0].Length);
            return name + ".json";
        }

        /// <summary>
        /// 3.6.1: full path proposed in the Export config window: the first visible row's name
        /// (<see cref="SuggestedFileName"/>), else <paramref name="fallbackFileName"/>, made free with
        /// <see cref="FreeFilePath"/> (" (2)", " (3)"... when the file exists).
        /// </summary>
        public static string SuggestedExportPath(string folder, string? firstVisibleRowName, string fallbackFileName) =>
            FreeFilePath(folder, SuggestedFileName(firstVisibleRowName) ?? fallbackFileName);

        /// <summary>Command-line arguments that start ScnLauncher on <paramref name="configPath"/> (path always quoted).</summary>
        public static string LaunchArguments(string configPath) => "--config \"" + configPath + "\"";

        /// <summary>
        /// 3.7: the settings-file path named by a shortcut's <paramref name="arguments"/>:
        /// <c>--config "path"</c>, <c>--config path</c> or <c>--config=path</c> (quotes stripped, spaces and
        /// Unicode kept, other options before or after are ignored, the first <c>--config</c> wins).
        /// Null when there is no <c>--config</c> or its value is empty. Never throws.
        /// </summary>
        public static string? ConfigPathFromArguments(string? arguments)
        {
            if (string.IsNullOrWhiteSpace(arguments)) return null;
            var tokens = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool quoted = false, any = false;
            foreach (var c in arguments!)
            {
                if (c == '"') { quoted = !quoted; any = true; }
                else if (char.IsWhiteSpace(c) && !quoted)
                {
                    if (any) { tokens.Add(sb.ToString()); sb.Clear(); any = false; }
                }
                else { sb.Append(c); any = true; }
            }
            if (any) tokens.Add(sb.ToString());

            const string Name = "--config";
            for (int i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                string? value = null;
                if (string.Equals(t, Name, StringComparison.OrdinalIgnoreCase))
                    value = i + 1 < tokens.Count ? tokens[i + 1] : null;
                else if (t.StartsWith(Name + "=", StringComparison.OrdinalIgnoreCase))
                    value = t.Substring(Name.Length + 1);
                else
                    continue;
                value = value?.Trim();
                return string.IsNullOrEmpty(value) ? null : value;
            }
            return null;
        }

        /// <summary>
        /// 3.7: folder holding the settings file <paramref name="settingsFilePath"/> (what the edit-bar folder button
        /// opens), or null when it cannot be determined (blank path, invalid characters, a drive root with no folder name).
        /// Does not touch the disk.
        /// </summary>
        public static string? ConfigFolder(string? settingsFilePath)
        {
            if (string.IsNullOrWhiteSpace(settingsFilePath)) return null;
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(settingsFilePath!.Trim()));
                return string.IsNullOrEmpty(dir) ? null : dir;
            }
            catch (Exception) { return null; }
        }

        /// <summary>True when both paths name the same file (full path, case-insensitive). Never throws.</summary>
        public static bool SameFile(string? a, string? b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            try { return string.Equals(AppUserModelIds.Normalize(a!), AppUserModelIds.Normalize(b!), StringComparison.Ordinal); }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Normalizes a typed export path: trims, strips one pair of quotes, rejects empty text, invalid
        /// characters and names that end with a separator, makes it absolute and appends <c>.json</c> when
        /// there is no extension. Folder existence and overwrite checks are left to the caller.
        /// </summary>
        public static bool TryNormalizePath(string? text, out string fullPath)
        {
            fullPath = string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var t = text!.Trim();
            if (t.Length >= 2 && t[0] == '"' && t[t.Length - 1] == '"') t = t.Substring(1, t.Length - 2).Trim();
            if (t.Length == 0 || t.EndsWith("\\", StringComparison.Ordinal) || t.EndsWith("/", StringComparison.Ordinal)) return false;
            if (t.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || t.IndexOfAny(new[] { '*', '?', '<', '>', '|', '"' }) >= 0) return false;
            try
            {
                var name = Path.GetFileName(t);
                if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Trim('.', ' ').Length == 0) return false;
                var full = Path.GetFullPath(t);
                if (string.IsNullOrEmpty(Path.GetExtension(full))) full += ".json";
                fullPath = full;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
