using System;
using ScnLauncher.Native;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Shows or hides the Windows desktop icons, like right-click desktop &gt; View &gt;
    /// Show desktop icons. Needs Explorer; the window is found again on every call so it
    /// keeps working after an Explorer restart.
    /// </summary>
    public static class DesktopIcons
    {
        const uint WM_COMMAND = 0x0111;
        const int ToggleDesktopIcons = 0x7402;

        static IntPtr FindDefView()
        {
            var progman = Shell32.FindWindow("Progman", null);
            var dv = Shell32.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (dv != IntPtr.Zero) return dv;
            var w = IntPtr.Zero;
            while ((w = Shell32.FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero)
            {
                dv = Shell32.FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (dv != IntPtr.Zero) return dv;
            }
            return IntPtr.Zero;
        }

        /// <summary>True/false when the desktop is found, null when Explorer is not available.</summary>
        public static bool? AreVisible()
        {
            var dv = FindDefView();
            if (dv == IntPtr.Zero) return null;
            var lv = Shell32.FindWindowEx(dv, IntPtr.Zero, "SysListView32", null);
            if (lv == IntPtr.Zero) return null;
            return Shell32.IsWindowVisible(lv);
        }

        /// <summary>Shows or hides desktop icons. Does nothing if already in that state.</summary>
        public static void SetVisible(bool show)
        {
            var cur = AreVisible();
            if (cur == null || cur.Value == show) return;
            var dv = FindDefView();
            if (dv != IntPtr.Zero)
                Shell32.SendMessage(dv, WM_COMMAND, (IntPtr)ToggleDesktopIcons, IntPtr.Zero);
        }
    }
}
