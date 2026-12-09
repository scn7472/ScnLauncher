using System;
using System.Globalization;

namespace ScnLauncher.Services
{
    /// <summary>Which side of the rows the Edit-mode settings column is on (3.9).</summary>
    public enum SettingsSide
    {
        /// <summary>Column right of the rows (icons left-aligned or centred).</summary>
        Right,

        /// <summary>Column left of the rows (icons right-aligned).</summary>
        Left
    }

    /// <summary>
    /// 3.9 (BL-027), UI-free rules of the Edit-mode settings column: the side it is on and the behaviour of the numeric
    /// up-down boxes (Icon size, Text size). Text typed by the user is digits only; a number is parsed with the invariant
    /// culture (digits 0-9 have no regional variant), and shown with the current culture.
    /// </summary>
    public static class NumberBoxRules
    {
        /// <summary>Longest accepted typed number (more digits are refused, so nothing can overflow).</summary>
        public const int MaxDigits = 6;

        /// <summary>Column side for the icon alignment name: <c>Right</c> puts the column on the left, anything else on the right.</summary>
        public static SettingsSide SideFor(string? alignment) =>
            string.Equals(alignment, "Right", StringComparison.OrdinalIgnoreCase) ? SettingsSide.Left : SettingsSide.Right;

        /// <summary>True when every character of <paramref name="text"/> is an ASCII digit (an empty text is accepted: it is a deletion).</summary>
        public static bool IsDigits(string? text)
        {
            if (text == null) return true;
            foreach (var c in text) if (c < '0' || c > '9') return false;
            return true;
        }

        /// <summary>Value kept in <paramref name="min"/>..<paramref name="max"/>; NaN gives <paramref name="min"/>.</summary>
        public static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value)) return min;
            return Math.Max(min, Math.Min(max, value));
        }

        /// <summary>One arrow / wheel / key step: <paramref name="value"/> + <paramref name="direction"/> x <paramref name="step"/>, kept in range.</summary>
        public static double Step(double value, int direction, double step, double min, double max) =>
            Clamp(Clamp(value, min, max) + Math.Sign(direction) * step, min, max);

        /// <summary>
        /// Reads typed text: trimmed, 1 to <see cref="MaxDigits"/> ASCII digits, then kept in range. False (value untouched) for empty or
        /// invalid text, which the box answers by going back to the last valid value.
        /// </summary>
        public static bool TryCommit(string? text, double min, double max, out double value)
        {
            value = 0;
            var t = (text ?? "").Trim();
            if (t.Length == 0 || t.Length > MaxDigits || !IsDigits(t)) return false;
            if (!double.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var v)) return false;
            value = Clamp(v, min, max);
            return true;
        }

        /// <summary>Text shown in the box: the value rounded to a whole number, written with the current culture.</summary>
        public static string Format(double value) => ((long)Math.Round(value, MidpointRounding.AwayFromZero)).ToString(CultureInfo.CurrentCulture);
    }
}