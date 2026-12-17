using System;
using System.IO;
using System.Text;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.13 beta (SL-EDIT-SISTER): the Edit bar and the settings column moved from ShellWindow.xaml to EditPanelWindow.xaml.
    /// Text checks written for the old single file read both files (main window first, then the panel).
    /// </summary>
    internal static class EditUiXaml
    {
        static string Views()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Views"))) dir = dir.Parent;
            if (dir == null) throw new DirectoryNotFoundException("ScnLauncher\\Views");
            return Path.Combine(dir.FullName, "ScnLauncher", "Views");
        }

        public static string Main() => File.ReadAllText(Path.Combine(Views(), "ShellWindow.xaml"), Encoding.UTF8);
        public static string Panel() => File.ReadAllText(Path.Combine(Views(), "EditPanelWindow.xaml"), Encoding.UTF8);
        public static string Text() => Main() + "\n" + Panel();
    }
}
