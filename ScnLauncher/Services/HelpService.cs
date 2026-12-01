using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Opens the localized HTML help file in the default browser.
    /// </summary>
    public static class HelpService
    {
        /// <summary>
        /// Opens <c>Help\help.{lang}.html</c> next to the executable, using
        /// <see cref="CultureInfo.CurrentUICulture"/>, and falls back to English.
        /// </summary>
        public static void Open()
        {
            try
            {
                var lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                var dir = Path.Combine(AppContext.BaseDirectory, "Help");
                var path = Path.Combine(dir, "help." + lang + ".html");
                if (!File.Exists(path))
                    path = Path.Combine(dir, "help.en.html");
                if (!File.Exists(path)) return;
                Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }
}
