using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using ScnLauncher.Native;

namespace ScnLauncher.Services
{
    /// <summary>One item read from a "Shell IDList Array" drop.</summary>
    public class ShellDropItem
    {
        /// <summary>Desktop-absolute parsing name, e.g. <c>::{645FF040-...}</c> or a file path.</summary>
        public string ParsingName { get; set; } = "";

        /// <summary>Name shown by Explorer, e.g. "Recycle Bin".</summary>
        public string DisplayName { get; set; } = "";
    }

    /// <summary>
    /// Virtual shell items (Recycle Bin, This PC, Control Panel...): read from drag-and-drop
    /// and resolved back to a PIDL for their icon.
    /// </summary>
    public static class ShellItems
    {
        /// <summary>Clipboard/drag format that carries PIDLs (CFSTR_SHELLIDLIST).</summary>
        public const string IdListFormat = "Shell IDList Array";

        /// <summary>Prefix used to store virtual items, e.g. <c>shell:::{20D04FE0-...}</c>.</summary>
        public const string Prefix = "shell:";

        /// <summary>Parses a CIDA block (count, offsets, parent PIDL, child PIDLs).</summary>
        public static List<ShellDropItem> Parse(MemoryStream? ms)
        {
            var list = new List<ShellDropItem>();
            if (ms == null) return list;
            var bytes = ms.ToArray();
            if (bytes.Length < 8) return list;
            var h = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var basePtr = h.AddrOfPinnedObject();
                uint count = BitConverter.ToUInt32(bytes, 0);
                uint parentOff = BitConverter.ToUInt32(bytes, 4);
                for (uint i = 1; i <= count && 4 * (i + 1) + 4 <= bytes.Length; i++)
                {
                    uint off = BitConverter.ToUInt32(bytes, (int)(4 * (i + 1)));
                    var abs = Shell32.ILCombine(basePtr + (int)parentOff, basePtr + (int)off);
                    if (abs == IntPtr.Zero) continue;
                    try
                    {
                        var parsing = GetName(abs, Shell32.SIGDN_DESKTOPABSOLUTEPARSING);
                        if (string.IsNullOrEmpty(parsing)) continue;
                        list.Add(new ShellDropItem
                        {
                            ParsingName = parsing!,
                            DisplayName = GetName(abs, Shell32.SIGDN_NORMALDISPLAY) ?? parsing!
                        });
                    }
                    finally { Shell32.ILFree(abs); }
                }
            }
            catch { }
            finally { h.Free(); }
            return list;
        }

        static string? GetName(IntPtr pidl, uint sigdn)
        {
            if (Shell32.SHGetNameFromIDList(pidl, sigdn, out var p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        /// <summary>Strips <see cref="Prefix"/> to get the shell parsing name.</summary>
        public static string ToParsingName(string stored) =>
            stored.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? stored.Substring(Prefix.Length) : stored;

        /// <summary>True if Windows can resolve the stored shell item.</summary>
        public static bool Exists(string stored)
        {
            var pidl = ParseToPidl(stored);
            if (pidl == IntPtr.Zero) return false;
            Shell32.ILFree(pidl);
            return true;
        }

        /// <summary>Returns a PIDL (free with ILFree) or IntPtr.Zero.</summary>
        public static IntPtr ParseToPidl(string stored)
        {
            try
            {
                return Shell32.SHParseDisplayName(ToParsingName(stored), IntPtr.Zero, out var pidl, 0, out _) == 0
                    ? pidl : IntPtr.Zero;
            }
            catch { return IntPtr.Zero; }
        }
    }
}
