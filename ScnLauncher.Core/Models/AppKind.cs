using System;
using System.IO;

namespace ScnLauncher.Models
{
    /// <summary>What a shortcut points to.</summary>
    public enum AppKind
    {
        /// <summary>A file (.exe, .lnk, document...).</summary>
        File,
        /// <summary>A file-system folder, opened with Explorer.</summary>
        Folder,
        /// <summary>A virtual shell item stored as <c>shell:::{CLSID}</c>.</summary>
        Shell
    }

    /// <summary>Conversions for the optional <c>AppDto.Kind</c> string.</summary>
    public static class AppKinds
    {
        /// <summary>Parses <paramref name="kind"/>; when absent or unknown, infers from <paramref name="path"/>.</summary>
        public static AppKind Resolve(string? kind, string path)
        {
            if (!string.IsNullOrEmpty(kind) && Enum.TryParse(kind, true, out AppKind k)) return k;
            if (string.IsNullOrEmpty(path)) return AppKind.File;
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || path.StartsWith("::", StringComparison.Ordinal)) return AppKind.Shell;
            try { if (Directory.Exists(path)) return AppKind.Folder; } catch { }
            return AppKind.File;
        }
    }
}
