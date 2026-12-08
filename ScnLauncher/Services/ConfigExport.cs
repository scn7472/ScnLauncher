using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ScnLauncher.Models;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Export config (3.3): writes settings JSON to another file and a <c>.lnk</c> next to it
    /// that starts ScnLauncher with <c>--config</c> on that file.
    /// </summary>
    public static class ConfigExport
    {
        /// <summary>Default export file name: the active set name (when not All) or <c>settings.json</c>.</summary>
        public static string DefaultFileName(string? setName)
        {
            if (string.IsNullOrWhiteSpace(setName)) return "settings.json";
            var bad = Path.GetInvalidFileNameChars();
            var name = new string(setName!.Trim().Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
            return name.Length == 0 ? "settings.json" : name + ".json";
        }

        /// <summary>
        /// Free shortcut path in <paramref name="folder"/>: <c>name.lnk</c>, else
        /// <c>name (2).lnk</c>, <c>name (3).lnk</c>... (3.3.1).
        /// </summary>
        public static string UniqueShortcutPath(string folder, string baseName)
        {
            var path = Path.Combine(folder, baseName + ".lnk");
            for (int n = 2; File.Exists(path) || Directory.Exists(path); n++)
                path = Path.Combine(folder, baseName + " (" + n + ").lnk");
            return path;
        }

        /// <summary>
        /// Shortcut base name for an exported settings file: exactly the file name without its
        /// extension (<c>MyConfig.json</c> gives <c>MyConfig</c>, then <c>MyConfig.lnk</c>) (3.3.1.1).
        /// </summary>
        public static string ShortcutBaseName(string exportedFile) => Path.GetFileNameWithoutExtension(exportedFile);

        /// <summary>Full path of the desktop shortcut for <paramref name="exportedFile"/>, with " (2)", " (3)"... when taken.</summary>
        public static string ShortcutPathFor(string exportedFile, string shortcutFolder) =>
            UniqueShortcutPath(shortcutFolder, ShortcutBaseName(exportedFile));

        /// <summary>Folder for exported shortcuts: the user's desktop (3.3.1), or <paramref name="fallback"/> when unknown.</summary>
        public static string ShortcutFolder(string fallback)
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            return !string.IsNullOrEmpty(desktop) && Directory.Exists(desktop) ? desktop : fallback;
        }

        /// <summary>
        /// 3.3.1.2: keeps only the rows whose ids are in <paramref name="visibleRowIds"/> (the rows
        /// visible on screen, edit-mode draft included), so the exported file shows no other rows,
        /// even in edit mode. Only the active user set is kept, with nothing hidden; a built-in
        /// active set exports no user set.
        /// </summary>
        public static void KeepOnlyRows(AppSettings settings, System.Collections.Generic.ICollection<string> visibleRowIds)
        {
            var ids = new System.Collections.Generic.HashSet<string>(visibleRowIds, StringComparer.OrdinalIgnoreCase);
            settings.Groups = (settings.Groups ?? new System.Collections.Generic.List<GroupDto>())
                .Where(g => !string.IsNullOrEmpty(g.Id) && ids.Contains(g.Id!)).ToList();
            var active = settings.Profiles?.FirstOrDefault(p => string.Equals(p.Name, settings.ActiveProfile, StringComparison.OrdinalIgnoreCase));
            if (active == null)
            {
                settings.Profiles = null;
                settings.ActiveProfile = null;
            }
            else
            {
                active.HiddenRowIds = new System.Collections.Generic.List<string>();
                settings.Profiles = new System.Collections.Generic.List<ProfileDto> { active };
            }
        }

        /// <summary>Writes <paramref name="settings"/> as the same indented UTF-8 JSON as the settings file.</summary>
        public static void WriteSettings(string path, AppSettings settings)
        {
            settings.LegacyWindows = null;
            File.WriteAllText(path, SettingsStore.ToJson(settings), new UTF8Encoding(false));
        }

        /// <summary>The per-user Startup folder (<c>shell:startup</c>), or an empty string when Windows does not know it (3.7).</summary>
        public static string StartupFolder => Environment.GetFolderPath(Environment.SpecialFolder.Startup) ?? "";

        /// <summary>
        /// 3.7: the <c>.lnk</c> files of <paramref name="folder"/> with their arguments (unreadable shortcuts and a
        /// missing folder are skipped), for <see cref="StartupShortcutPlan"/>. Not recursive.
        /// </summary>
        public static System.Collections.Generic.List<StartupShortcutInfo> ReadStartupShortcuts(string folder)
        {
            var list = new System.Collections.Generic.List<StartupShortcutInfo>();
            try
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return list;
                foreach (var lnk in Directory.GetFiles(folder, "*.lnk"))
                {
                    var r = ShortcutResolver.Resolve(lnk);
                    if (r != null) list.Add(new StartupShortcutInfo(lnk, r.Arguments, r.TargetPath));
                }
            }
            catch (Exception) { }
            return list;
        }

        /// <summary>
        /// 3.7: runs <paramref name="plan"/> for <paramref name="configFile"/>: Create/Replace write the shortcut like the
        /// desktop one (same arguments, icon and AppUserModel properties), Remove deletes that one <c>.lnk</c> only.
        /// Throws on failure (the caller shows a warning and keeps the export).
        /// </summary>
        public static void ApplyStartupPlan(StartupPlan plan, string configFile, string? iconPath)
        {
            if (plan.Path == null) return;
            switch (plan.Action)
            {
                case StartupAction.Create:
                case StartupAction.Replace:
                    CreateShortcut(plan.Path, configFile, iconPath);
                    break;
                case StartupAction.Remove:
                    if (File.Exists(plan.Path)) File.Delete(plan.Path);
                    break;
            }
        }

        /// <summary>Full path of the running ScnLauncher.exe.</summary>
        public static string ExePath => Assembly.GetEntryAssembly()?.Location ?? Assembly.GetExecutingAssembly().Location;

        /// <summary>Arguments for a shortcut on <paramref name="configPath"/> (path always quoted).</summary>
        public static string ShortcutArguments(string configPath) => ExportRules.LaunchArguments(configPath);

        /// <summary>
        /// Creates (or replaces) <paramref name="lnkPath"/>: target = ScnLauncher.exe,
        /// arguments = <c>--config "configPath"</c>, working directory = exe folder, icon =
        /// <paramref name="iconPath"/> (a resolved <c>.ico</c>) or the exe icon (3.6), and the config's own
        /// AppUserModelID plus relaunch properties, so its window gets its own taskbar button and
        /// pinning relaunches the same config (3.6). Throws when the shortcut cannot be written.
        /// </summary>
        public static void CreateShortcut(string lnkPath, string configPath, string? iconPath = null)
        {
            var exe = ExePath;
            var fullConfig = Path.GetFullPath(configPath);
            var appId = AppUserModelIds.For(fullConfig, SettingsStore.DefaultPath);
            var iconFile = string.IsNullOrEmpty(iconPath) ? exe : iconPath!;
            var isDefault = appId == AppUserModelIds.Default;
            Native.ShellProperties.CreateShortcut(lnkPath, exe, ShortcutArguments(fullConfig), Path.GetDirectoryName(exe) ?? "",
                iconFile, 0, appId,
                isDefault ? null : AppUserModelIds.RelaunchCommand(exe, fullConfig),
                isDefault ? null : AppUserModelIds.RelaunchDisplayName(fullConfig),
                isDefault ? null : WindowIcons.ShortcutIconLocation(exe, iconPath));
            if (!File.Exists(lnkPath)) throw new IOException("The shortcut file was not created.");
        }
    }
}
