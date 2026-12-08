using System;
using System.Collections.Generic;
using System.IO;

namespace ScnLauncher.Services
{
    /// <summary>A shortcut found in the Startup folder, already resolved by the caller (path and arguments).</summary>
    public sealed class StartupShortcutInfo
    {
        /// <summary>Creates the description of one existing shortcut.</summary>
        public StartupShortcutInfo(string path, string? arguments) : this(path, arguments, null) { }

        /// <summary>Creates the description of one existing shortcut, with the file it starts (3.8).</summary>
        public StartupShortcutInfo(string path, string? arguments, string? target)
        {
            Path = path;
            Arguments = arguments ?? "";
            Target = target ?? "";
        }

        /// <summary>Target file of the shortcut (3.8), or empty when unknown.</summary>
        public string Target { get; }

        /// <summary>Full path of the <c>.lnk</c>.</summary>
        public string Path { get; }

        /// <summary>Arguments stored on the shortcut.</summary>
        public string Arguments { get; }
    }

    /// <summary>What to do with the Startup shortcut of an exported configuration (3.7).</summary>
    public enum StartupAction
    {
        /// <summary>Nothing to do.</summary>
        None,

        /// <summary>Create a new shortcut at <see cref="StartupPlan.Path"/>.</summary>
        Create,

        /// <summary>Rewrite the existing shortcut at <see cref="StartupPlan.Path"/> in place.</summary>
        Replace,

        /// <summary>Delete the shortcut at <see cref="StartupPlan.Path"/> (and nothing else).</summary>
        Remove
    }

    /// <summary>Result of <see cref="StartupShortcutPlan.Plan"/>.</summary>
    public sealed class StartupPlan
    {
        internal StartupPlan(StartupAction action, string? path)
        {
            Action = action;
            Path = path;
        }

        /// <summary>The action.</summary>
        public StartupAction Action { get; }

        /// <summary>Shortcut path; null only for <see cref="StartupAction.None"/>.</summary>
        public string? Path { get; }
    }

    /// <summary>
    /// "Start this configuration when I sign in to Windows" (3.7), UI-free: decides, from the already resolved
    /// content of the Startup folder, whether to create, replace or remove the shortcut of an exported
    /// configuration. Nothing here touches the real Startup folder (the caller passes it, tests use a temp folder).
    /// </summary>
    public static class StartupShortcutPlan
    {
        /// <summary>
        /// The existing shortcut that starts <paramref name="exportPath"/> (its <c>--config</c> names the same file,
        /// whatever the spelling, <see cref="ExportRules.SameFile"/>), or null. The exe path is not compared.
        /// </summary>
        public static StartupShortcutInfo? FindExisting(string exportPath, IEnumerable<StartupShortcutInfo>? existing)
        {
            if (existing == null || string.IsNullOrWhiteSpace(exportPath)) return null;
            foreach (var s in existing)
            {
                if (s == null) continue;
                var cfg = ExportRules.ConfigPathFromArguments(s.Arguments);
                if (cfg != null && ExportRules.SameFile(cfg, exportPath)) return s;
            }
            return null;
        }

        /// <summary>Initial state of the check box: true when a Startup shortcut already starts <paramref name="exportPath"/>.</summary>
        public static bool IsStartupEnabled(string exportPath, IEnumerable<StartupShortcutInfo>? existing) =>
            FindExisting(exportPath, existing) != null;

        /// <summary>
        /// Plan for one export. <paramref name="wanted"/> is the check box. Existing shortcut of the same config:
        /// checked = <see cref="StartupAction.Replace"/> at its own path (never a second file), unchecked =
        /// <see cref="StartupAction.Remove"/> of that path only. No shortcut: checked = <see cref="StartupAction.Create"/>
        /// at <c>name.lnk</c>, <c>name (2).lnk</c>... (first name not used by another entry of
        /// <paramref name="existing"/> nor on disk), unchecked = <see cref="StartupAction.None"/>.
        /// </summary>
        /// <param name="exportPath">Full path of the exported JSON file.</param>
        /// <param name="wanted">Check box value.</param>
        /// <param name="baseName">Shortcut name without extension (the JSON file name without extension).</param>
        /// <param name="startupFolder">The per-user Startup folder.</param>
        /// <param name="existing">The shortcuts of the Startup folder, already resolved.</param>
        public static StartupPlan Plan(string exportPath, bool wanted, string baseName, string startupFolder, IEnumerable<StartupShortcutInfo>? existing)
        {
            var list = existing == null ? new List<StartupShortcutInfo>() : new List<StartupShortcutInfo>(existing);
            var found = FindExisting(exportPath, list);
            if (found != null)
                return wanted ? new StartupPlan(StartupAction.Replace, found.Path) : new StartupPlan(StartupAction.Remove, found.Path);
            if (!wanted) return new StartupPlan(StartupAction.None, null);

            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in list) if (s != null && !string.IsNullOrEmpty(s.Path)) taken.Add(SafeFull(s.Path));
            var path = Path.Combine(startupFolder, baseName + ".lnk");
            for (int n = 2; (taken.Contains(SafeFull(path)) || File.Exists(path) || Directory.Exists(path)) && n < 10000; n++)
                path = Path.Combine(startupFolder, baseName + " (" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + ").lnk");
            return new StartupPlan(StartupAction.Create, path);
        }

        static string SafeFull(string p)
        {
            try { return Path.GetFullPath(p); } catch (Exception) { return p; }
        }
    }
}
