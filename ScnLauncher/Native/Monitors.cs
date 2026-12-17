using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ScnLauncher.Services;

namespace ScnLauncher.Native
{
    /// <summary>
    /// 3.12 (SL-SCREEN-SAFE): monitors and window rectangles in physical pixels (the process is per-monitor DPI aware V2,
    /// so Win32 returns real pixels). Each monitor carries its own DPI scale for DIP-sized thresholds.
    /// </summary>
    internal static class Monitors
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        const uint MONITORINFOF_PRIMARY = 1;
        const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_NOOWNERZORDER = 0x0200;

        delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr hMonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>Working areas of all monitors, with their scale; empty if Windows gives none.</summary>
        public static List<MonitorArea> All()
        {
            var list = new List<MonitorArea>();
            MonitorEnumProc proc = (IntPtr h, IntPtr hdc, ref RECT r, IntPtr d) =>
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(h, ref mi))
                {
                    double scale = 1.0;
                    try
                    {
                        if (GetDpiForMonitor(h, 0, out var dx, out _) == 0 && dx > 0) scale = dx / 96.0;
                    }
                    catch (Exception) { /* Windows older than 8.1: 96 DPI */ }
                    var w = mi.rcWork;
                    list.Add(new MonitorArea(new PxRect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top), scale,
                        (mi.dwFlags & MONITORINFOF_PRIMARY) != 0));
                }
                return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
            GC.KeepAlive(proc);
            return list;
        }

        /// <summary>The window rectangle in physical pixels, or null.</summary>
        public static PxRect? WindowRect(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var r)) return null;
            return new PxRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        /// <summary>Moves the window (size, Z order and activation unchanged).</summary>
        public static void MoveTo(IntPtr hwnd, int left, int top) =>
            SetWindowPos(hwnd, IntPtr.Zero, left, top, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }
}
