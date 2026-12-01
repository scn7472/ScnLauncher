using System.Globalization;
using System.Windows.Media;

namespace ScnLauncher.Services
{
    /// <summary>
    /// RGB colours stored as <c>#RRGGBB</c> strings in the settings file (3.2).
    /// Alpha is never stored: it comes from the opacity sliders.
    /// </summary>
    public static class ColorText
    {
        /// <summary>Default background colour for the window and the rows (today's chrome colour).</summary>
        public const string Default = "#202020";

        /// <summary>Parses <c>#RRGGBB</c> (or <c>#AARRGGBB</c>, alpha ignored). False when invalid.</summary>
        public static bool TryParse(string? text, out Color color)
        {
            color = Color.FromRgb(0x20, 0x20, 0x20);
            var t = (text ?? "").Trim().TrimStart('#');
            if (t.Length == 8) t = t.Substring(2);
            if (t.Length != 6) return false;
            if (!uint.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
            color = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
            return true;
        }

        /// <summary>Upper-case <c>#RRGGBB</c> (stored value: invariant culture).</summary>
        public static string Format(Color c) =>
            "#" + c.R.ToString("X2", CultureInfo.InvariantCulture)
                + c.G.ToString("X2", CultureInfo.InvariantCulture)
                + c.B.ToString("X2", CultureInfo.InvariantCulture);

        /// <summary>Valid <c>#RRGGBB</c> text, or <see cref="Default"/>.</summary>
        public static string Normalize(string? text) => TryParse(text, out var c) ? Format(c) : Default;

        /// <summary>Opaque colour from text (default when invalid).</summary>
        public static Color ToColor(string? text)
        {
            TryParse(text, out var c);
            return c;
        }

        /// <summary>Frozen brush with <paramref name="opacityPercent"/> (0-100) as alpha; transparent at 0.</summary>
        public static Brush ToBrush(string? text, double opacityPercent)
        {
            byte a = (byte)System.Math.Round(System.Math.Max(0, System.Math.Min(100, opacityPercent)) * 2.55);
            if (a == 0) return Brushes.Transparent;
            var c = ToColor(text);
            var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        /// <summary>Frozen opaque brush (colour swatches).</summary>
        public static Brush ToSwatch(string? text)
        {
            var b = new SolidColorBrush(ToColor(text));
            b.Freeze();
            return b;
        }
    }
}
