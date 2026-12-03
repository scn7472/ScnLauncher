using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ScnLauncher.Services
{
    /// <summary>
    /// AppUserModelIDs (3.6): Windows groups taskbar buttons by this ID, so every exported launcher
    /// (another <c>--config</c> file) gets its own ID derived from the config path and therefore its own
    /// taskbar button. The ID is never stored in the JSON: moving or renaming the file gives a new identity.
    /// </summary>
    public static class AppUserModelIds
    {
        /// <summary>ID of the default instance (default settings file), also set on the installer shortcuts.</summary>
        public const string Default = "StephaneCROCHON.ScnLauncher";

        /// <summary>Prefix of the ID of another config file; followed by 32 lowercase hex characters.</summary>
        public const string ConfigPrefix = Default + ".config.";

        /// <summary>
        /// ID for a process using <paramref name="configPath"/> (null/blank = no <c>--config</c>). The default
        /// settings file (<paramref name="defaultPath"/>) gives <see cref="Default"/>.
        /// </summary>
        public static string For(string? configPath, string defaultPath)
        {
            if (string.IsNullOrWhiteSpace(configPath)) return Default;
            string n;
            try { n = Normalize(configPath!); }
            catch (Exception) { return Default; }
            try
            {
                if (!string.IsNullOrWhiteSpace(defaultPath) && string.Equals(n, Normalize(defaultPath), StringComparison.Ordinal)) return Default;
            }
            catch (Exception) { }
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(n));
                var sb = new StringBuilder(ConfigPrefix, ConfigPrefix.Length + 32);
                for (int i = 0; i < 16; i++) sb.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>Full path, no trailing separator (except on a drive root), upper case (invariant).</summary>
        public static string Normalize(string path)
        {
            var f = Path.GetFullPath(path.Trim());
            var root = Path.GetPathRoot(f) ?? string.Empty;
            while (f.Length > root.Length && (f.EndsWith("\\", StringComparison.Ordinal) || f.EndsWith("/", StringComparison.Ordinal)))
                f = f.Substring(0, f.Length - 1);
            return f.ToUpperInvariant();
        }

        /// <summary><c>System.AppUserModel.RelaunchCommand</c> for a config file: <c>"&lt;exe&gt;" --config "&lt;file&gt;"</c>.</summary>
        public static string RelaunchCommand(string exePath, string configPath) => "\"" + exePath + "\" --config \"" + configPath + "\"";

        /// <summary><c>System.AppUserModel.RelaunchDisplayNameResource</c>: <c>ScnLauncher — &lt;file name without extension&gt;</c>.</summary>
        public static string RelaunchDisplayName(string configPath) => "ScnLauncher \u2014 " + Path.GetFileNameWithoutExtension(configPath);
    }
}
