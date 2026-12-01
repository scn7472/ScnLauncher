using System.Windows;
using System.Windows.Controls;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher.Views
{
    /// <summary>Small modal dialog asking for one line of text (set names).</summary>
    public static class InputDialog
    {
        /// <summary>Returns the text, or null when cancelled.</summary>
        public static string? Ask(Window owner, string title, string label, string initial)
        {
            var box = new TextBox { Text = initial, Margin = new Thickness(0, 4, 0, 10), MinWidth = 240 };
            var ok = new Button { Content = Lang.ButtonOK, IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = Lang.ButtonCancel, IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(12) };
            panel.Children.Add(new TextBlock { Text = label });
            panel.Children.Add(box);
            panel.Children.Add(buttons);
            var w = new Window
            {
                Title = title,
                Content = panel,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Owner = owner
            };
            ok.Click += (_, __) => w.DialogResult = true;
            w.Loaded += (_, __) => { box.Focus(); box.SelectAll(); };
            return w.ShowDialog() == true ? box.Text : null;
        }
    }
}
