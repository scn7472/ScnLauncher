using System;
using System.Globalization;
using System.Windows.Data;

namespace ScnLauncher.Views
{
    /// <summary>3.9: shows a text in capitals with the current culture (section headers of the settings column).</summary>
    public class UpperText : IValueConverter
    {
        /// <summary>Upper-cases the text; scripts without case (Japanese, Chinese) are unchanged.</summary>
        public object Convert(object value, Type t, object p, CultureInfo c) =>
            (value as string ?? "").ToUpper(CultureInfo.CurrentCulture);

        /// <summary>Not supported (one way).</summary>
        public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}