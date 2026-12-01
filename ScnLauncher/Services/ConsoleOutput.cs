using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Writes a message to the console that started this GUI process, if any (3.3).
    /// Uses an inherited standard error first (redirection), then the parent console.
    /// </summary>
    internal static class ConsoleOutput
    {
        const int StdErrorHandle = -12;
        const int AttachParentProcess = -1;
        const uint FileTypeUnknown = 0;

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(int processId);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr GetStdHandle(int handle);
        [DllImport("kernel32.dll")] static extern uint GetFileType(IntPtr handle);

        static bool HasUsableStdError()
        {
            var h = GetStdHandle(StdErrorHandle);
            return h != IntPtr.Zero && h != new IntPtr(-1) && GetFileType(h) != FileTypeUnknown;
        }

        /// <summary>True when the text was written to a console or a redirected standard error.</summary>
        public static bool TryWriteError(string text)
        {
            try
            {
                if (!HasUsableStdError() && !(AttachConsole(AttachParentProcess) && HasUsableStdError()))
                    return false;
                var err = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
                err.WriteLine();
                err.WriteLine(text);
                return true;
            }
            catch { return false; }
        }
    }
}
