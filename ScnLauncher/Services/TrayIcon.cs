using System;
using System.Reflection;
using ScnLauncher.ViewModels;
using ScnLauncher.Views;
using Lang = ScnLauncher.Properties.Resources;
using WinForms = System.Windows.Forms;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Notification-area icon (3.1): show the window, switch the visible-row set, help, exit.
    /// Double-click raises the window.
    /// </summary>
    public sealed class TrayIcon : IDisposable
    {
        readonly WinForms.NotifyIcon _icon;
        readonly ShellWindow _window;
        readonly ShellViewModel _vm;
        readonly System.Drawing.Icon _image;

        /// <summary>
        /// Creates and shows the icon: the config's <c>WindowIcon</c> file (3.6, <paramref name="iconPath"/>,
        /// already resolved) at the small system icon size, else the exe icon.
        /// </summary>
        public TrayIcon(ShellWindow window, ShellViewModel vm, string? iconPath = null)
        {
            _window = window;
            _vm = vm;
            var menu = new WinForms.ContextMenuStrip();
            menu.Opening += (_, __) => Build(menu);
            _image = LoadIcon(iconPath);
            _icon = new WinForms.NotifyIcon
            {
                Text = "ScnLauncher",
                Icon = _image,
                ContextMenuStrip = menu,
                Visible = true
            };
            _icon.DoubleClick += (_, __) => _window.RaiseWindow();
            Build(menu);
        }

        static System.Drawing.Icon LoadIcon(string? iconPath)
        {
            if (!string.IsNullOrEmpty(iconPath))
            {
                try { return new System.Drawing.Icon(iconPath, WinForms.SystemInformation.SmallIconSize); }
                catch (Exception) { /* keep the exe icon */ }
            }
            return System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetEntryAssembly()!.Location)!;
        }

        void Build(WinForms.ContextMenuStrip menu)
        {
            menu.Items.Clear();
            var show = new WinForms.ToolStripMenuItem(Lang.TrayShow);
            show.Font = new System.Drawing.Font(show.Font, System.Drawing.FontStyle.Bold);
            show.Click += (_, __) => _window.RaiseWindow();
            menu.Items.Add(show);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(new WinForms.ToolStripMenuItem(Lang.LabelVisibleRows) { Enabled = false });
            foreach (var p in _vm.Profiles)
            {
                var item = new WinForms.ToolStripMenuItem(p.Name) { Checked = p == _vm.SelectedProfile };
                var target = p;
                item.Click += (_, __) => _vm.SelectedProfile = target;
                menu.Items.Add(item);
            }
            menu.Items.Add(new WinForms.ToolStripSeparator());
            // 3.8: the configurations folder button left the edit bar for this menu (BL-021); starting other configurations is here too.
            var startOther = new WinForms.ToolStripMenuItem(Lang.TooltipStartOtherConfig);
            startOther.Click += (_, __) => _window.StartOtherConfigs();
            menu.Items.Add(startOther);
            var folder = new WinForms.ToolStripMenuItem(Lang.TooltipOpenConfigsFolder);
            folder.Click += (_, __) => _window.OpenConfigsFolder();
            menu.Items.Add(folder);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            var help = new WinForms.ToolStripMenuItem(Lang.MenuHelp);
            help.Click += (_, __) => HelpService.Open();
            menu.Items.Add(help);
            var exit = new WinForms.ToolStripMenuItem(Lang.MenuCloseInstance);
            exit.Click += (_, __) => _vm.ExitCommand.Execute(null);
            menu.Items.Add(exit);
        }

        /// <summary>Removes the icon from the notification area.</summary>
        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
            _image.Dispose();
        }
    }
}
