using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScnLauncher.Services;

namespace ScnLauncher.Views
{
    /// <summary>
    /// 3.9 (BL-027): numeric up-down box of the settings column (Icon size, Text size). The rules (digits only, clamping, step, what
    /// invalid text does) are in <see cref="NumberBoxRules"/>; this control only wires them to the keyboard, the mouse wheel and the arrows.
    /// <see cref="Value"/> binds two ways and applies at once.
    /// </summary>
    public partial class NumberBox : UserControl
    {
        /// <summary>Current value.</summary>
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(NumberBox),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((NumberBox)d).ShowValue(), CoerceValue));

        /// <summary>Smallest value.</summary>
        public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(NumberBox), new PropertyMetadata(0.0, OnRangeChanged));

        /// <summary>Largest value.</summary>
        public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(NumberBox), new PropertyMetadata(100.0, OnRangeChanged));

        /// <summary>Size of one step.</summary>
        public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(double), typeof(NumberBox), new PropertyMetadata(1.0));

        /// <summary>Creates the box.</summary>
        public NumberBox()
        {
            InitializeComponent();
            PreviewMouseWheel += (_, e) =>
            {
                if (e.Delta == 0) return;
                Change(e.Delta > 0 ? 1 : -1);
                e.Handled = true; // the column must not scroll while the wheel is over the box
            };
            DataObject.AddPastingHandler(Box, (_, e) =>
            {
                var text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if (text == null || !NumberBoxRules.IsDigits(text.Trim())) e.CancelCommand();
            });
            Loaded += (_, __) => ShowValue();
        }

        /// <summary>Current value (kept in <see cref="Minimum"/>..<see cref="Maximum"/>).</summary>
        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

        /// <summary>Smallest value.</summary>
        public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }

        /// <summary>Largest value.</summary>
        public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

        /// <summary>Size of one step.</summary>
        public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }

        static object CoerceValue(DependencyObject d, object v)
        {
            var b = (NumberBox)d;
            return NumberBoxRules.Clamp((double)v, b.Minimum, b.Maximum);
        }

        static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => d.CoerceValue(ValueProperty);

        void ShowValue()
        {
            if (Box == null) return;
            Box.Text = NumberBoxRules.Format(Value);
            Box.CaretIndex = Box.Text.Length;
        }

        void Change(int direction)
        {
            Commit(); // typed text not yet committed counts first
            Value = NumberBoxRules.Step(Value, direction, Step, Minimum, Maximum);
            ShowValue();
        }

        /// <summary>Applies the typed text, or goes back to the last valid value when it is empty or invalid.</summary>
        void Commit()
        {
            if (NumberBoxRules.TryCommit(Box.Text, Minimum, Maximum, out var v)) Value = v;
            ShowValue();
        }

        void Up_Click(object sender, RoutedEventArgs e) => Change(1);

        void Down_Click(object sender, RoutedEventArgs e) => Change(-1);

        void Box_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !NumberBoxRules.IsDigits(e.Text);

        void Box_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Space:
                    e.Handled = true;
                    break;
                case Key.Up:
                    Change(1);
                    e.Handled = true;
                    break;
                case Key.Down:
                    Change(-1);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    Commit();
                    e.Handled = true;
                    break;
                case Key.Escape:
                    ShowValue();
                    e.Handled = true;
                    break;
            }
        }

        void Box_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => Commit();
    }
}