using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ScnLauncher.Services;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher.Views
{
    /// <summary>
    /// 3.8 (BL-021): modal list of the other configurations, each with a check box. Nothing is checked at first.
    /// The caller starts the checked ones.
    /// </summary>
    public static class StartConfigsDialog
    {
        /// <summary>Returns the paths of the checked configurations (in list order), or null when cancelled or nothing is checked.</summary>
        public static List<string>? Show(Window owner, IReadOnlyList<ConfigEntry> entries)
        {
            var list = new StackPanel();
            var boxes = new List<(CheckBox Box, ConfigEntry Entry)>();
            foreach (var e in entries)
            {
                var cb = new CheckBox { Content = e.DisplayName, ToolTip = e.Path, Margin = new Thickness(0, 2, 0, 2) };
                boxes.Add((cb, e));
                list.Children.Add(cb);
            }
            var scroll = new ScrollViewer
            {
                Content = list,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 320,
                MinWidth = 320,
                Margin = new Thickness(0, 6, 0, 10)
            };
            var ok = new Button { Content = Lang.ButtonStartConfigs, IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = Lang.ButtonCancel, IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(12) };
            panel.Children.Add(new TextBlock { Text = Lang.LabelStartConfigsPrompt });
            panel.Children.Add(scroll);
            panel.Children.Add(buttons);
            var w = new Window
            {
                Title = Lang.TooltipStartOtherConfig,
                Content = panel,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Owner = owner
            };
            ok.Click += (_, __) => w.DialogResult = true;
            if (w.ShowDialog() != true) return null;
            var chosen = boxes.Where(b => b.Box.IsChecked == true).Select(b => b.Entry.Path).ToList();
            return chosen.Count == 0 ? null : chosen;
        }
    }
}