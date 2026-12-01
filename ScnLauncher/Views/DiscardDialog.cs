using System.Windows;
using System.Windows.Controls;
using Lang = ScnLauncher.Properties.Resources;

namespace ScnLauncher.Views
{
    /// <summary>
    /// Modal "Unsaved changes" question with Discard / Cancel buttons (3.2).
    /// A custom window because MessageBox cannot label its buttons.
    /// </summary>
    public static class DiscardDialog
    {
        /// <summary>True when the user chose Discard; false for Cancel or closing the dialog.</summary>
        public static bool Ask(Window owner)
        {
            var discard = new Button { Content = Lang.ButtonDiscard, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = Lang.ButtonCancel, IsCancel = true, IsDefault = true, MinWidth = 90 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(discard);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = Lang.MsgUnsavedVisibility, Margin = new Thickness(0, 0, 0, 14), MaxWidth = 360, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(buttons);
            var w = new Window
            {
                Title = Lang.MsgUnsavedChangesTitle,
                Content = panel,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false,
                Owner = owner.IsVisible ? owner : null
            };
            discard.Click += (_, __) => w.DialogResult = true;
            w.Loaded += (_, __) => cancel.Focus();
            return w.ShowDialog() == true;
        }
    }
}
