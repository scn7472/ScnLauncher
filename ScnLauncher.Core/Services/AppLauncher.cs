using System.Diagnostics;
using System.IO;
using ScnLauncher.Models;

namespace ScnLauncher.Services
{
    /// <summary>Starts a shortcut: file (shell open), folder or virtual shell item (Explorer).</summary>
    public static class AppLauncher
    {
        /// <summary>Opens <paramref name="path"/> according to <paramref name="kind"/>.</summary>
        public static void Launch(string path, AppKind kind = AppKind.File)
        {
            using (Start(path, kind)) { }
        }

        /// <summary>
        /// How a GUI click starts <paramref name="path"/> (3.4, shared with ScnLauncher.Cli):
        /// folders and shell items open in Explorer, files with the shell (UseShellExecute).
        /// </summary>
        public static ProcessStartInfo StartInfo(string path, AppKind kind)
        {
            if (kind == AppKind.Folder || kind == AppKind.Shell)
                return new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + path + "\"",
                    UseShellExecute = true
                };
            return new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? ""
            };
        }

        /// <summary>
        /// Starts <paramref name="path"/> like <see cref="Launch"/> and returns the process when the
        /// shell gives one (null for a document opened in an already running app, or an empty path). (3.4)
        /// </summary>
        public static Process? Start(string path, AppKind kind = AppKind.File)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            return Process.Start(StartInfo(path, kind));
        }
    }
}
