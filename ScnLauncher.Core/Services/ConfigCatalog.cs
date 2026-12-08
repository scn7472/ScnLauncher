using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ScnLauncher.Services
{
    /// <summary>One configuration file offered by "Start another configuration".</summary>
    public sealed class ConfigEntry
    {
        /// <summary>Creates an entry.</summary>
        public ConfigEntry(string path, string displayName)
        {
            Path = path;
            DisplayName = displayName;
        }

        /// <summary>Full path of the settings file.</summary>
        public string Path { get; }

        /// <summary>Name shown in the list (file name without extension; the folder is added when two files share a name).</summary>
        public string DisplayName { get; }
    }

    /// <summary>
    /// 3.8 (BL-021): finds the configurations that can be started next to the running one, UI-free. A configuration is a
    /// <c>.json</c> file, directly in the searched folders (not recursive), that looks like a ScnLauncher settings file
    /// (has a <c>Groups</c> or legacy <c>Windows</c> list). The running configuration is never offered.
    /// Nothing is written and no file outside the given folders is read.
    /// </summary>
    public static class ConfigCatalog
    {
        static readonly Regex SettingsShape = new Regex("\"(Groups|Windows)\"\\s*:\\s*\\[", RegexOptions.Compiled);

        /// <summary>Largest file read when looking for the settings shape (a real settings file is far smaller).</summary>
        public const long MaxBytes = 4 * 1024 * 1024;

        /// <summary>True when <paramref name="file"/> is readable text that looks like a ScnLauncher settings file.</summary>
        public static bool LooksLikeSettings(string file)
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.Length > MaxBytes) return false;
                return SettingsShape.IsMatch(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// The configurations in <paramref name="folders"/> (the first folder first, duplicates of the same folder ignored),
        /// without <paramref name="activeConfig"/>, sorted by name (culture-neutral, case-insensitive) then folder order.
        /// A missing folder is skipped. Never throws.
        /// </summary>
        public static List<ConfigEntry> Find(IEnumerable<string?> folders, string? activeConfig)
        {
            var found = new List<string>();
            var seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in folders ?? Enumerable.Empty<string?>())
            {
                if (string.IsNullOrWhiteSpace(f)) continue;
                string full;
                try { full = Path.GetFullPath(f!); } catch (Exception) { continue; }
                if (!seenFolders.Add(full.TrimEnd('\\', '/')) || !Directory.Exists(full)) continue;
                string[] files;
                try { files = Directory.GetFiles(full, "*.json"); } catch (Exception) { continue; }
                foreach (var file in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    if (ExportRules.SameFile(file, activeConfig)) continue;
                    if (LooksLikeSettings(file)) found.Add(file);
                }
            }
            var names = found.GroupBy(p => System.IO.Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase)
                             .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            return found
                .Select((p, i) => new { p, i })
                .OrderBy(x => System.IO.Path.GetFileNameWithoutExtension(x.p), StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.i)
                .Select(x =>
                {
                    var n = System.IO.Path.GetFileNameWithoutExtension(x.p);
                    var shown = names[n] > 1 ? n + " (" + (System.IO.Path.GetDirectoryName(x.p) ?? "") + ")" : n;
                    return new ConfigEntry(x.p, shown);
                })
                .ToList();
        }

        /// <summary>The folders searched for the running configuration: its own folder, then the default settings folder.</summary>
        public static List<string> SearchFolders(string? activeConfig, string defaultSettingsPath)
        {
            var list = new List<string>();
            var own = ExportRules.ConfigFolder(activeConfig);
            if (own != null) list.Add(own);
            var def = ExportRules.ConfigFolder(defaultSettingsPath);
            if (def != null && !list.Any(x => string.Equals(x.TrimEnd('\\', '/'), def.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))) list.Add(def);
            return list;
        }

        /// <summary>
        /// The existing, distinct files among <paramref name="chosen"/> to start (a file that vanished since the list was shown is
        /// dropped), in the given order.
        /// </summary>
        public static List<string> FilesToStart(IEnumerable<string> chosen)
        {
            var result = new List<string>();
            foreach (var p in chosen ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(p) || !File.Exists(p)) continue;
                if (result.Any(r => ExportRules.SameFile(r, p))) continue;
                result.Add(p);
            }
            return result;
        }
    }
}