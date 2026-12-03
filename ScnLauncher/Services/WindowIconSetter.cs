using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.6: applies the config's <c>WindowIcon</c> (a resolved <c>.ico</c> path) to a window: WPF
    /// <see cref="Window.Icon"/>, then <c>WM_SETICON</c> with frames at the system icon sizes so the
    /// title bar, Alt+Tab and the taskbar get sharp pictures. Any failure keeps the exe icon.
    /// </summary>
    internal sealed class WindowIconSetter : IDisposable
    {
        const uint WM_SETICON = 0x0080;
        const int ICON_SMALL = 0;
        const int ICON_BIG = 1;
        const int SM_CXICON = 11, SM_CYICON = 12, SM_CXSMICON = 49, SM_CYSMICON = 50;

        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

        readonly Window _window;
        readonly string? _path;
        System.Drawing.Icon? _big, _small;

        public WindowIconSetter(Window window, string? iconPath)
        {
            _window = window;
            _path = iconPath;
            if (string.IsNullOrEmpty(iconPath)) return;
            var frame = LoadIconFrame(iconPath!, 32);
            if (frame == null) { _path = null; return; }
            try { window.Icon = frame; }
            catch (Exception) { _path = null; return; }
            window.SourceInitialized += OnSourceInitialized;
        }

        void OnSourceInitialized(object? sender, EventArgs e)
        {
            if (_path == null) return;
            try
            {
                var hwnd = new WindowInteropHelper(_window).Handle;
                if (hwnd == IntPtr.Zero) return;
                _big = new System.Drawing.Icon(_path, Positive(GetSystemMetrics(SM_CXICON), 32), Positive(GetSystemMetrics(SM_CYICON), 32));
                _small = new System.Drawing.Icon(_path, Positive(GetSystemMetrics(SM_CXSMICON), 16), Positive(GetSystemMetrics(SM_CYSMICON), 16));
                Native.Shell32.SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_BIG, _big.Handle);
                Native.Shell32.SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_SMALL, _small.Handle);
            }
            catch (Exception)
            {
                // Keep what WPF set from Window.Icon (or the exe icon).
            }
        }

        static int Positive(int v, int fallback) => v > 0 ? v : fallback;

        /// <summary>
        /// One frame of an <c>.ico</c> file, fully loaded (file closed) and frozen: the frame whose width is
        /// <paramref name="size"/>, else the smallest larger one, else the largest. Null when unreadable.
        /// </summary>
        public static BitmapFrame? LoadIconFrame(string path, int size)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    if (dec.Frames.Count == 0) return null;
                    var frame = dec.Frames.FirstOrDefault(f => f.PixelWidth == size)
                                ?? dec.Frames.Where(f => f.PixelWidth > size).OrderBy(f => f.PixelWidth).FirstOrDefault()
                                ?? dec.Frames.OrderByDescending(f => f.PixelWidth).First();
                    if (frame.CanFreeze) frame.Freeze();
                    return frame;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Dispose()
        {
            _big?.Dispose();
            _small?.Dispose();
            _big = _small = null;
        }
    }
}
