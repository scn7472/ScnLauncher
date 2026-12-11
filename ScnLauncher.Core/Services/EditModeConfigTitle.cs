using System;
using System.IO;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.7.1: the configuration file name shown after "Edit mode" in the title bar (file name only,
    /// full path kept for the tooltip). UI-free so the tests can cover load, switch and the empty case
    /// without the WPF project. Nothing is shown when no file is backing the session.
    /// </summary>
    public sealed class EditModeConfigTitle
    {
        /// <summary>Starts with no file, or with <paramref name="path"/> if it names a file.</summary>
        public EditModeConfigTitle(string? path = null) => SetPath(path);

        /// <summary>Full path of the settings file, for the tooltip. Empty when <see cref="HasFile"/> is false.</summary>
        public string FilePath { get; private set; } = "";

        /// <summary>File name with extension (<see cref="Path.GetFileName"/>), never a folder part. Empty when none.</summary>
        public string FileName { get; private set; } = "";

        /// <summary>
        /// Text after the "Edit mode" label: <c> - name.json</c>, or empty when no file is loaded.
        /// The separator is the literal <c> - </c> (not translated).
        /// </summary>
        public string Suffix => FileName.Length == 0 ? "" : " - " + FileName;

        /// <summary>
        /// 3.10 (BL-031): the start of the Edit-mode title, <c>ScnLauncher v&lt;version&gt; - &lt;mode&gt;</c>. <paramref name="mode"/> is the localized lowercase
        /// mode text; the app name and the separators are not translated. The file name <see cref="Suffix"/> follows.
        /// </summary>
        public static string Prefix(string? version, string? mode)
        {
            var v = (version ?? "").Trim();
            var m = (mode ?? "").Trim();
            return "ScnLauncher" + (v.Length == 0 ? "" : " v" + v) + (m.Length == 0 ? "" : " - " + m);
        }

        /// <summary>True when a file name should be shown after "Edit mode".</summary>
        public bool HasFile => FileName.Length > 0;

        /// <summary>
        /// Sets (or clears) the active settings file. Call again when the configuration is switched.
        /// Blank, invalid or folder-only paths clear the title (no separator).
        /// </summary>
        public void SetPath(string? path)
        {
            FilePath = "";
            FileName = "";
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                var full = Path.GetFullPath(path!.Trim());
                var name = Path.GetFileName(full);
                if (string.IsNullOrEmpty(name)) return;
                FilePath = full;
                FileName = name;
            }
            catch (Exception) { }
        }
    }
}
