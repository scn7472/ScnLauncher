using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ScnLauncher.Models;

namespace ScnLauncher.Services
{
    /// <summary>Outcome of resolving a row or app reference given on the command line (3.4).</summary>
    public enum RefStatus
    {
        /// <summary>Exactly one match.</summary>
        Found,
        /// <summary>No match.</summary>
        NotFound,
        /// <summary>More than one match: never guessed.</summary>
        Ambiguous
    }

    /// <summary>A resolved app: its row, the row position and the index in the row.</summary>
    public sealed class AppRef
    {
        /// <summary>Creates a reference.</summary>
        public AppRef(GroupDto row, int rowPosition, int index)
        {
            Row = row;
            RowPosition = rowPosition;
            Index = index;
        }

        /// <summary>Row that holds the app.</summary>
        public GroupDto Row { get; }
        /// <summary>1-based row position.</summary>
        public int RowPosition { get; }
        /// <summary>0-based index in the row.</summary>
        public int Index { get; }
        /// <summary>The app entry.</summary>
        public AppDto App => Row.Apps[Index];
    }

    /// <summary>
    /// UI-free edits of <see cref="AppSettings"/> used by ScnLauncher.Cli (3.4), with the same rules as
    /// the GUI: new rows get a GUID and are visible in every set, removing a row also drops its id from
    /// every set, <c>Kind</c> is written only for folders and shell items, the built-in "All" set is not stored.
    /// </summary>
    public static class SettingsEditor
    {
        /// <summary>Name of the built-in set that shows every row.</summary>
        public const string AllSetName = "All";

        /// <summary>Label of a row: its name, or "Row n" when it has none (as in the GUI).</summary>
        public static string RowLabel(GroupDto row, int position) =>
            string.IsNullOrWhiteSpace(row.Name) ? "Row " + position.ToString(CultureInfo.InvariantCulture) : row.Name;

        /// <summary>
        /// Resolves <paramref name="reference"/>: a row id (GUID), <c>#n</c> (1-based position) or a name
        /// (case-insensitive; an unnamed row also answers to "Row n").
        /// </summary>
        public static RefStatus FindRow(AppSettings s, string reference, out int index, out List<int> candidates)
        {
            index = -1;
            candidates = new List<int>();
            var r = (reference ?? "").Trim();
            if (r.Length == 0) return RefStatus.NotFound;
            var groups = s.Groups;
            if (r.StartsWith("#", StringComparison.Ordinal)
                && int.TryParse(r.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out var pos))
            {
                if (pos < 1 || pos > groups.Count) return RefStatus.NotFound;
                index = pos - 1;
                candidates.Add(index);
                return RefStatus.Found;
            }
            for (int i = 0; i < groups.Count; i++)
                if (string.Equals(groups[i].Id, r, StringComparison.OrdinalIgnoreCase)) candidates.Add(i);
            if (candidates.Count == 0)
                for (int i = 0; i < groups.Count; i++)
                    if (string.Equals(RowLabel(groups[i], i + 1), r, StringComparison.OrdinalIgnoreCase)) candidates.Add(i);
            if (candidates.Count == 1) { index = candidates[0]; return RefStatus.Found; }
            return candidates.Count == 0 ? RefStatus.NotFound : RefStatus.Ambiguous;
        }

        /// <summary>
        /// Resolves an app by name or by path (case-insensitive), in every row or only in
        /// <paramref name="rowIndex"/>. Name matches are preferred; the path is tried when no name matches.
        /// </summary>
        public static RefStatus FindApp(AppSettings s, string reference, int? rowIndex, out AppRef? found, out List<AppRef> candidates)
        {
            found = null;
            candidates = new List<AppRef>();
            var r = (reference ?? "").Trim().Trim('"');
            if (r.Length == 0) return RefStatus.NotFound;
            for (int pass = 0; pass < 2 && candidates.Count == 0; pass++)
            {
                for (int gi = 0; gi < s.Groups.Count; gi++)
                {
                    if (rowIndex.HasValue && gi != rowIndex.Value) continue;
                    var g = s.Groups[gi];
                    for (int ai = 0; ai < g.Apps.Count; ai++)
                    {
                        var a = g.Apps[ai];
                        var text = pass == 0 ? DisplayName(a) : a.Path;
                        if (string.Equals(text, r, StringComparison.OrdinalIgnoreCase)) candidates.Add(new AppRef(g, gi + 1, ai));
                    }
                }
            }
            if (candidates.Count == 1) { found = candidates[0]; return RefStatus.Found; }
            return candidates.Count == 0 ? RefStatus.NotFound : RefStatus.Ambiguous;
        }

        /// <summary>Name shown under the icon: the stored name, or one derived from the path (as in the GUI).</summary>
        public static string DisplayName(AppDto a)
        {
            if (!string.IsNullOrEmpty(a.Name)) return a.Name;
            return DefaultName(a.Path, AppKinds.Resolve(a.Kind, a.Path));
        }

        /// <summary>Default name for a new entry: folder name, shell path, or file name without extension.</summary>
        public static string DefaultName(string path, AppKind kind)
        {
            if (kind == AppKind.Shell) return path;
            if (kind == AppKind.Folder)
            {
                var n = Path.GetFileName(path.TrimEnd('\\', '/'));
                return string.IsNullOrEmpty(n) ? path : n;
            }
            try { return Path.GetFileNameWithoutExtension(path); }
            catch (ArgumentException) { return path; }
        }

        /// <summary>True when the target of a File/Folder entry is missing (shell items are not checked).</summary>
        public static bool IsMissing(string path, AppKind kind)
        {
            try
            {
                return kind == AppKind.Folder ? !Directory.Exists(path)
                    : kind == AppKind.File && !File.Exists(path);
            }
            catch { return true; }
        }

        /// <summary>Adds an app to a row at <paramref name="index"/> (0-based; null = end). Returns the new entry.</summary>
        public static AppDto AddApp(GroupDto row, string path, string? name, AppKind? kind, int? index)
        {
            var k = kind ?? AppKinds.Resolve(null, path);
            var dto = new AppDto
            {
                Name = string.IsNullOrWhiteSpace(name) ? DefaultName(path, k) : name!.Trim(),
                Path = path,
                Kind = k == AppKind.File ? null : k.ToString()
            };
            var at = index ?? row.Apps.Count;
            if (at < 0 || at > row.Apps.Count) throw new ArgumentOutOfRangeException(nameof(index));
            row.Apps.Insert(at, dto);
            return dto;
        }

        /// <summary>
        /// 3.10 (BL-036): true when two stored app paths name the same target: spaces and quotes around them are ignored; when both are rooted
        /// (drive or UNC) the full paths are compared; otherwise the text. Always ordinal and case-insensitive. Never touches the disk.
        /// </summary>
        public static bool SamePath(string? a, string? b)
        {
            var x = CleanPath(a);
            var y = CleanPath(b);
            if (x.Length == 0 || y.Length == 0) return false;
            if (IsRooted(x) && IsRooted(y))
            {
                try { x = Path.GetFullPath(x); y = Path.GetFullPath(y); }
                catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { }
                x = TrimEndSeparator(x);
                y = TrimEndSeparator(y);
            }
            return string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
        }

        static string CleanPath(string? p) => (p ?? "").Trim().Trim('"').Trim();

        static bool IsRooted(string p)
        {
            try { return Path.IsPathRooted(p) && !p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && (p.StartsWith("\\\\", StringComparison.Ordinal) || (p.Length >= 3 && p[1] == ':')); }
            catch (ArgumentException) { return false; }
        }

        static string TrimEndSeparator(string p) => p.Length > 3 ? p.TrimEnd('\\', '/') : p;

        /// <summary>3.10 (BL-036): the first app, in row order, whose path is <see cref="SamePath"/> as <paramref name="path"/>; null when none.</summary>
        public static AppRef? FindAppByPath(AppSettings s, string path)
        {
            for (int r = 0; r < s.Groups.Count; r++)
                for (int a = 0; a < s.Groups[r].Apps.Count; a++)
                    if (SamePath(s.Groups[r].Apps[a].Path, path)) return new AppRef(s.Groups[r], r + 1, a);
            return null;
        }

        /// <summary>Adds a row (new GUID id, visible in every set) at <paramref name="index"/> (0-based; null = end).</summary>
        public static GroupDto AddRow(AppSettings s, string? name, int? index)
        {
            var row = new GroupDto { Id = Guid.NewGuid().ToString(), Name = (name ?? "").Trim(), Apps = new List<AppDto>() };
            var at = index ?? s.Groups.Count;
            if (at < 0 || at > s.Groups.Count) throw new ArgumentOutOfRangeException(nameof(index));
            s.Groups.Insert(at, row);
            return row;
        }

        /// <summary>Removes a row and drops its id from every set's hidden list.</summary>
        public static void RemoveRow(AppSettings s, int index)
        {
            var row = s.Groups[index];
            s.Groups.RemoveAt(index);
            if (s.Profiles == null || string.IsNullOrEmpty(row.Id)) return;
            foreach (var p in s.Profiles)
                p.HiddenRowIds?.RemoveAll(id => string.Equals(id, row.Id, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Name of the active set ("All" when none or unknown).</summary>
        public static string ActiveSetName(AppSettings s)
        {
            var p = s.Profiles?.FirstOrDefault(x => string.Equals(x.Name, s.ActiveProfile, StringComparison.OrdinalIgnoreCase));
            return p?.Name ?? AllSetName;
        }

        /// <summary>Row ids hidden by the active set (empty for "All").</summary>
        public static HashSet<string> HiddenInActiveSet(AppSettings s)
        {
            var p = s.Profiles?.FirstOrDefault(x => string.Equals(x.Name, s.ActiveProfile, StringComparison.OrdinalIgnoreCase));
            return new HashSet<string>(p?.HiddenRowIds ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Makes <paramref name="name"/> the active set ("All", case-insensitive, = built-in). Returns false
        /// when no set has that name. The stored name keeps the set's own spelling.
        /// </summary>
        public static bool UseSet(AppSettings s, string name)
        {
            var n = (name ?? "").Trim();
            if (string.Equals(n, AllSetName, StringComparison.OrdinalIgnoreCase)
                && !(s.Profiles?.Exists(p => string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)) ?? false))
            {
                s.ActiveProfile = null;
                return true;
            }
            var set = s.Profiles?.FirstOrDefault(p => string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase));
            if (set == null) return false;
            s.ActiveProfile = set.Name;
            return true;
        }
    }
}
