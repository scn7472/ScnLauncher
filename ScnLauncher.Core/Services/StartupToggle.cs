using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.8 (BL-020): the "Start with Windows" check box of the Edit-mode settings, UI-free. The box mirrors the disk: it is
    /// ticked exactly when the per-user Startup folder holds a shortcut that starts the running configuration. Ticking creates
    /// that shortcut (<c>ScnLauncher.exe --config "&lt;file&gt;"</c>); unticking deletes that one shortcut and nothing else (the
    /// configuration file is never touched). Nothing here knows the real Startup folder: the caller passes it, and the
    /// shortcut reading and writing are passed as delegates (the real ones need COM; tests use plain files in a temp folder).
    /// </summary>
    public static class StartupToggle
    {
        /// <summary>File name of the program, used to recognise an old shortcut that has no <c>--config</c> (the default configuration).</summary>
        public const string ExeFileName = "ScnLauncher.exe";

        /// <summary>Shortcut name (without <c>.lnk</c>): the file name without extension, or <c>ScnLauncher</c> for the default settings file.</summary>
        public static string ShortcutBaseName(string configPath, string defaultSettingsPath) =>
            ExportRules.SameFile(configPath, defaultSettingsPath) ? "ScnLauncher" : Path.GetFileNameWithoutExtension(configPath);

        /// <summary>
        /// The Startup shortcut of <paramref name="configPath"/>: one whose <c>--config</c> names the same file (whatever the
        /// spelling), or, for the default settings file only, one that starts ScnLauncher.exe with no <c>--config</c>. Null when none.
        /// </summary>
        public static StartupShortcutInfo? Find(string configPath, string defaultSettingsPath, IEnumerable<StartupShortcutInfo>? existing)
        {
            if (existing == null || string.IsNullOrWhiteSpace(configPath)) return null;
            var list = existing.Where(s => s != null).ToList();
            var byConfig = StartupShortcutPlan.FindExisting(configPath, list);
            if (byConfig != null) return byConfig;
            if (!ExportRules.SameFile(configPath, defaultSettingsPath)) return null;
            foreach (var s in list)
            {
                if (ExportRules.ConfigPathFromArguments(s.Arguments) != null) continue;
                if (string.Equals(Path.GetFileName(s.Target ?? ""), ExeFileName, StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        /// <summary>The state of the check box: true when <see cref="Find"/> finds a shortcut.</summary>
        public static bool IsEnabled(string configPath, string defaultSettingsPath, IEnumerable<StartupShortcutInfo>? existing) =>
            Find(configPath, defaultSettingsPath, existing) != null;

        /// <summary>
        /// What ticking (<paramref name="wanted"/> true) or unticking does: <see cref="StartupAction.Create"/> at a free
        /// <c>name.lnk</c> / <c>name (2).lnk</c> of <paramref name="startupFolder"/>, <see cref="StartupAction.Remove"/> of the found
        /// shortcut, or <see cref="StartupAction.None"/> (already ticked, or nothing to remove).
        /// </summary>
        public static StartupPlan Plan(string configPath, string defaultSettingsPath, bool wanted, string startupFolder, IEnumerable<StartupShortcutInfo>? existing)
        {
            var list = existing == null ? new List<StartupShortcutInfo>() : existing.Where(s => s != null).ToList();
            var found = Find(configPath, defaultSettingsPath, list);
            if (found != null)
                return wanted ? new StartupPlan(StartupAction.None, found.Path) : new StartupPlan(StartupAction.Remove, found.Path);
            if (!wanted) return new StartupPlan(StartupAction.None, null);
            // Same free-name rule as the export: StartupShortcutPlan.Plan with an unmatched config creates name.lnk, name (2).lnk...
            var create = StartupShortcutPlan.Plan(configPath, true, ShortcutBaseName(configPath, defaultSettingsPath), startupFolder, list);
            return create;
        }

        /// <summary>
        /// Applies the check box: reads the shortcuts of <paramref name="startupFolder"/> with <paramref name="read"/>, plans, then
        /// calls <paramref name="create"/>(shortcutPath) for a Create, or deletes the planned shortcut for a Remove. A Remove only
        /// deletes a <c>.lnk</c> that sits directly in <paramref name="startupFolder"/>. Returns the plan that ran. Throws on failure
        /// (the caller shows a message and re-reads the disk, so the box shows the real state).
        /// </summary>
        public static StartupPlan Apply(string configPath, string defaultSettingsPath, bool wanted, string startupFolder,
            Func<string, IEnumerable<StartupShortcutInfo>> read, Action<string> create)
        {
            if (string.IsNullOrWhiteSpace(startupFolder)) throw new IOException("The Startup folder of this Windows account is unknown.");
            var plan = Plan(configPath, defaultSettingsPath, wanted, startupFolder, read(startupFolder));
            switch (plan.Action)
            {
                case StartupAction.Create:
                    Directory.CreateDirectory(startupFolder);
                    create(plan.Path!);
                    break;
                case StartupAction.Remove:
                    if (!IsDirectChild(startupFolder, plan.Path!) || !plan.Path!.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Refusing to delete a file outside the Startup folder: " + plan.Path);
                    if (File.Exists(plan.Path)) File.Delete(plan.Path);
                    break;
            }
            return plan;
        }

        static bool IsDirectChild(string folder, string file)
        {
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(file)) ?? "";
                return string.Equals(dir.TrimEnd('\\', '/'), Path.GetFullPath(folder).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }
    }
}