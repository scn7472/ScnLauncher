using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ScnLauncher.ViewModels;

namespace ScnLauncher.Views
{
    /// <summary>
    /// 3.13 beta (SL-EDIT-SISTER): the Edit-mode panel. Holds the former Edit bar (title, file name, buttons) and the settings column.
    /// The main window (<see cref="ShellWindow"/>) creates it when Edit mode starts, places it and keeps it locked to itself, and closes it
    /// when Edit mode ends. Its handlers forward to the main window, which keeps the logic (dialogs, Startup shortcut, export).
    /// </summary>
    public partial class EditPanelWindow : Window
    {
        readonly ShellWindow _main;
        bool _closeAllowed;

        public EditPanelWindow(ShellWindow main, ShellViewModel vm, Brush frame)
        {
            _main = main;
            DataContext = vm;
            Owner = main;
            InitializeComponent();
            PanelChrome.BorderBrush = frame;
        }

        /// <summary>True once the user has dragged the panel by its header (B-G1): the panel then keeps the new offset.</summary>
        public bool MovedByUser { get; private set; }

        /// <summary>Closes the panel for real (Edit mode ended or the main window closes).</summary>
        public void CloseNow()
        {
            _closeAllowed = true;
            Close();
        }

        /// <summary>R24: closing the panel (Alt+F4) leaves Edit mode, asking first about unsaved visibility changes.</summary>
        void Panel_Closing(object sender, CancelEventArgs e)
        {
            if (_closeAllowed) return;
            e.Cancel = true;
            Dispatcher.BeginInvoke(new Action(_main.LeaveEditMode));
        }

        /// <summary>R25: Esc leaves Edit mode (not while a text box or a drop-down handles it).</summary>
        void Panel_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || e.Handled) return;
            if (e.OriginalSource is TextBoxBase || e.OriginalSource is ComboBox) return;
            e.Handled = true;
            _main.LeaveEditMode();
        }

        /// <summary>B-G1: drag the header (not a button) to move the panel; it then keeps the new offset from the main window.</summary>
        void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            for (var d = e.OriginalSource as DependencyObject; d != null && d != sender; d = VisualTreeHelper.GetParent(d))
                if (d is ButtonBase) return;
            double left = Left, top = Top;
            DragMove();
            if (left != Left || top != Top)
            {
                MovedByUser = true;
                _main.PanelMovedByUser();
            }
        }

        void WindowColor_Click(object sender, RoutedEventArgs e) => _main.WindowColor_Click(sender, e);
        void RowColor_Click(object sender, RoutedEventArgs e) => _main.RowColor_Click(sender, e);
        void StartupCheck_Click(object sender, RoutedEventArgs e) => _main.StartupCheck_Click(sender, e);
        void ExportConfig_Click(object sender, RoutedEventArgs e) => _main.ExportConfig_Click(sender, e);
        void StartOtherConfigs_Click(object sender, RoutedEventArgs e) => _main.StartOtherConfigs_Click(sender, e);
    }
}
