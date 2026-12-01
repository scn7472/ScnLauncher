using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScnLauncher.Models;
using ScnLauncher.Native;

namespace ScnLauncher.Services
{
    /// <summary>Large shell icons for files, folders and virtual shell items.</summary>
    public static class IconLoader
    {
        /// <summary>Icon for a stored shortcut of the given kind, or null.</summary>
        public static ImageSource? For(string path, AppKind kind)
        {
            if (kind == AppKind.Shell) return FromShellItem(path);
            if (kind == AppKind.Folder)
                return Directory.Exists(path) ? FromInfo(path) : null;
            return FromPath(path);
        }

        /// <summary>Icon of a file; for a .lnk, the target's icon (no overlay arrow).</summary>
        public static ImageSource? FromPath(string path)
        {
            var extract = path;
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var s = ShortcutResolver.Resolve(path);
                if (s != null)
                {
                    if (File.Exists(s.TargetPath)) extract = s.TargetPath;
                    else
                    {
                        var loc = (s.IconLocation ?? "").Split(',')[0].Trim('"');
                        if (File.Exists(loc)) extract = loc;
                    }
                }
            }
            if (!File.Exists(extract)) return null;
            return FromInfo(extract);
        }

        static ImageSource? FromInfo(string path)
        {
            try
            {
                var info = new Shell32.SHFILEINFO();
                Shell32.SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info),
                    Shell32.SHGFI_ICON | Shell32.SHGFI_LARGEICON);
                return ToImage(info.hIcon);
            }
            catch { return null; }
        }

        static ImageSource? FromShellItem(string stored)
        {
            var pidl = ShellItems.ParseToPidl(stored);
            if (pidl == IntPtr.Zero) return null;
            try
            {
                var info = new Shell32.SHFILEINFO();
                Shell32.SHGetFileInfoPidl(pidl, 0, ref info, (uint)Marshal.SizeOf(info),
                    Shell32.SHGFI_PIDL | Shell32.SHGFI_ICON | Shell32.SHGFI_LARGEICON);
                return ToImage(info.hIcon);
            }
            catch { return null; }
            finally { Shell32.ILFree(pidl); }
        }

        static ImageSource? ToImage(IntPtr hIcon)
        {
            if (hIcon == IntPtr.Zero) return null;
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { Shell32.DestroyIcon(hIcon); }
        }
    }
}
