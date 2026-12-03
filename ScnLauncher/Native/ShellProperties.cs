using System;
using System.Runtime.InteropServices;
using System.Text;
using ComTypes = System.Runtime.InteropServices.ComTypes;

namespace ScnLauncher.Native
{
    /// <summary>
    /// 3.6: shell link (<c>.lnk</c>) writer and AppUserModel properties (process, window, shortcut),
    /// so each exported launcher has its own icon and its own taskbar button.
    /// </summary>
    internal static class ShellProperties
    {
        static readonly Guid AppUserModelFmtId = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

        /// <summary>System.AppUserModel.RelaunchCommand.</summary>
        public static readonly PROPERTYKEY RelaunchCommand = new PROPERTYKEY(AppUserModelFmtId, 2);
        /// <summary>System.AppUserModel.RelaunchIconResource.</summary>
        public static readonly PROPERTYKEY RelaunchIconResource = new PROPERTYKEY(AppUserModelFmtId, 3);
        /// <summary>System.AppUserModel.RelaunchDisplayNameResource.</summary>
        public static readonly PROPERTYKEY RelaunchDisplayNameResource = new PROPERTYKEY(AppUserModelFmtId, 4);
        /// <summary>System.AppUserModel.ID.</summary>
        public static readonly PROPERTYKEY AppUserModelId = new PROPERTYKEY(AppUserModelFmtId, 5);

        const ushort VT_EMPTY = 0;
        const ushort VT_LPWSTR = 31;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
            public PROPERTYKEY(Guid f, uint p) { fmtid = f; pid = p; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROPVARIANT
        {
            public ushort vt;
            public ushort reserved1;
            public ushort reserved2;
            public ushort reserved3;
            public IntPtr p;
            public IntPtr p2;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint cProps);
            [PreserveSig] int GetAt(uint iProp, out PROPERTYKEY pkey);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
            [PreserveSig] int Commit();
        }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class CShellLink { }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string appId);

        [DllImport("shell32.dll")]
        static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PROPVARIANT pvar);

        /// <summary>Sets the process AppUserModelID; call before any window or tray icon exists. Returns false on failure.</summary>
        public static bool SetProcessAppId(string appId)
        {
            try { return SetCurrentProcessExplicitAppUserModelID(appId) >= 0; }
            catch (Exception) { return false; }
        }

        static void SetString(IPropertyStore store, PROPERTYKEY key, string? value)
        {
            var pv = new PROPVARIANT();
            try
            {
                if (value != null)
                {
                    pv.vt = VT_LPWSTR;
                    pv.p = Marshal.StringToCoTaskMemUni(value);
                }
                else pv.vt = VT_EMPTY;
                var hr = store.SetValue(ref key, ref pv);
                if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            }
            finally
            {
                PropVariantClear(ref pv);
            }
        }

        static void SetAll(IPropertyStore store, string? appId, string? relaunchCommand, string? relaunchName, string? relaunchIcon)
        {
            // Relaunch properties are read only when the ID is set too; clear them first, the ID last (MS docs).
            if (appId == null)
            {
                SetString(store, RelaunchCommand, null);
                SetString(store, RelaunchDisplayNameResource, null);
                SetString(store, RelaunchIconResource, null);
                SetString(store, AppUserModelId, null);
            }
            else
            {
                SetString(store, AppUserModelId, appId);
                SetString(store, RelaunchIconResource, relaunchIcon);
                SetString(store, RelaunchDisplayNameResource, relaunchName);
                SetString(store, RelaunchCommand, relaunchCommand);
            }
            var hr = store.Commit();
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        }

        /// <summary>
        /// Sets (or, with <paramref name="appId"/> null, clears) the window's AppUserModel ID and relaunch
        /// properties. Best effort: returns false on failure.
        /// </summary>
        public static bool SetWindowProperties(IntPtr hwnd, string? appId, string? relaunchCommand, string? relaunchName, string? relaunchIcon)
        {
            if (hwnd == IntPtr.Zero) return false;
            IPropertyStore? store = null;
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out store) < 0 || store == null) return false;
                SetAll(store, appId, relaunchCommand, relaunchName, relaunchIcon);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (store != null) Marshal.ReleaseComObject(store);
            }
        }

        /// <summary>
        /// Creates (or replaces) a shell link with its target, arguments, working folder, icon and
        /// AppUserModel properties (relaunch properties only when <paramref name="relaunchCommand"/> is set).
        /// Throws when the shortcut cannot be written.
        /// </summary>
        public static void CreateShortcut(string lnkPath, string target, string arguments, string workingDirectory,
            string iconPath, int iconIndex, string appId, string? relaunchCommand, string? relaunchName, string? relaunchIcon)
        {
            object? obj = null;
            try
            {
                obj = new CShellLink();
                var link = (IShellLinkW)obj;
                link.SetPath(target);
                link.SetArguments(arguments);
                link.SetWorkingDirectory(workingDirectory);
                link.SetIconLocation(iconPath, iconIndex);
                var store = (IPropertyStore)obj;
                SetAll(store, appId, relaunchCommand, relaunchName, relaunchIcon);
                ((ComTypes.IPersistFile)obj).Save(lnkPath, true);
            }
            finally
            {
                if (obj != null) Marshal.ReleaseComObject(obj);
            }
        }
    }
}
