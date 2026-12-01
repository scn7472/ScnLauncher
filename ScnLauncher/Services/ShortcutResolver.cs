using System;
using System.IO;
using System.Reflection;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Reads Windows <c>.lnk</c> files through the <c>WScript.Shell</c> COM object
    /// (no extra NuGet package). Used when dropping a shortcut and when loading an icon
    /// without the overlay arrow.
    /// </summary>
    public class ResolvedShortcut
    {
        /// <summary>File the shortcut points to (often an .exe).</summary>
        public string TargetPath { get; set; } = "";

        /// <summary>Command-line arguments stored on the shortcut.</summary>
        public string Arguments { get; set; } = "";

        /// <summary>"Start in" folder. Empty means use the target's directory.</summary>
        public string WorkingDirectory { get; set; } = "";

        /// <summary>
        /// Shell icon spec, usually <c>path,index</c>.
        /// Used as fallback when <see cref="TargetPath"/> has no icon.
        /// </summary>
        public string IconLocation { get; set; } = "";

        /// <summary>
        /// <see langword="true"/> when the shortcut is only an exe with no args
        /// and no custom working directory. Safe to store <see cref="TargetPath"/>
        /// instead of the .lnk.
        /// </summary>
        public bool IsSimpleExeLink { get; set; }
    }

    /// <summary>Stateless helper. All methods are safe to call from the UI thread.</summary>
    public static class ShortcutResolver
    {
        /// <summary>
        /// Parses <paramref name="lnk"/>. Returns <see langword="null"/> if the path
        /// is not a .lnk, COM is unavailable, or the file cannot be read.
        /// </summary>
        /// <param name="lnk">Full path to a .lnk file.</param>
        public static ResolvedShortcut? Resolve(string lnk)
        {
            if (string.IsNullOrEmpty(lnk) || !lnk.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                return null;
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return null;
                var sh = Activator.CreateInstance(t);
                var sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                string Get(string p) => sc.GetType().InvokeMember(p, BindingFlags.GetProperty, null, sc, null) as string ?? "";

                var r = new ResolvedShortcut
                {
                    TargetPath = Get("TargetPath"),
                    Arguments = Get("Arguments"),
                    WorkingDirectory = Get("WorkingDirectory"),
                    IconLocation = Get("IconLocation")
                };
                r.IsSimpleExeLink =
                    File.Exists(r.TargetPath) &&
                    string.IsNullOrWhiteSpace(r.Arguments) &&
                    (string.IsNullOrWhiteSpace(r.WorkingDirectory) ||
                     PathsEqual(r.WorkingDirectory, Path.GetDirectoryName(r.TargetPath)));
                return r;
            }
            catch { return null; }
        }

        /// <summary>Ordinal-ignore-case compare of two filesystem paths.</summary>
        static bool PathsEqual(string? a, string? b) =>
            string.Equals(Path.GetFullPath(a ?? ""), Path.GetFullPath(b ?? ""), StringComparison.OrdinalIgnoreCase);
    }
}
