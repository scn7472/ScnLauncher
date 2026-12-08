using System;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.8: the two independent display sizes of a configuration, <c>IconSize</c> (the icon of a tile, in DIPs) and
    /// <c>TextSize</c> (the label under it, in DIPs), and the tile layout derived from them. The defaults are the
    /// sizes used before 3.8 (icon 40, text 10, tile 76 x 68), so a file without the options looks exactly as
    /// it did. UI-free; all numbers are plain doubles (JSON is read and written with the invariant culture by the serializer).
    /// </summary>
    public static class DisplaySizes
    {
        /// <summary>Icon size used before 3.8 and when the option is missing, 0 or not a number.</summary>
        public const double DefaultIconSize = 40;

        /// <summary>Label size used before 3.8 and when the option is missing, 0 or not a number.</summary>
        public const double DefaultTextSize = 10;

        /// <summary>Smallest accepted icon size (smaller values are raised to it).</summary>
        public const double MinIconSize = 16;

        /// <summary>Largest accepted icon size (larger values are lowered to it).</summary>
        public const double MaxIconSize = 128;

        /// <summary>Smallest accepted label size.</summary>
        public const double MinTextSize = 6;

        /// <summary>Largest accepted label size.</summary>
        public const double MaxTextSize = 32;

        /// <summary>Width of the thin drop-position marker, unchanged by the sizes.</summary>
        public const double GapWidth = 10;

        /// <summary>Icon size to use for a stored value: default when missing/0/NaN/infinite, else clamped to the range.</summary>
        public static double NormalizeIcon(double stored) => Normalize(stored, DefaultIconSize, MinIconSize, MaxIconSize);

        /// <summary>Label size to use for a stored value: default when missing/0/NaN/infinite, else clamped to the range.</summary>
        public static double NormalizeText(double stored) => Normalize(stored, DefaultTextSize, MinTextSize, MaxTextSize);

        static double Normalize(double v, double def, double min, double max)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v == 0) return def;
            return Math.Max(min, Math.Min(max, v));
        }

        /// <summary>Width of the label under an icon: at least icon + 32 (72 by default) and wide enough for the text size (7.2 x text, 72 by default).</summary>
        public static double LabelWidth(double iconSize, double textSize) =>
            Math.Round(Math.Max(iconSize + 32, textSize * 7.2));

        /// <summary>Tile width: the label width plus 4 (76 by default).</summary>
        public static double TileWidth(double iconSize, double textSize) => LabelWidth(iconSize, textSize) + 4;

        /// <summary>Tile height: the icon, the label line (1.6 x text) and 12 DIPs of margins (68 by default).</summary>
        public static double TileHeight(double iconSize, double textSize) =>
            iconSize + Math.Round(textSize * 1.6) + 12;

        /// <summary>Font size of the "!" shown over a missing icon (22 by default).</summary>
        public static double MissingMarkSize(double iconSize) => Math.Round(iconSize * 0.55);

        /// <summary>Icon size of the running configuration (set once at start, before the window exists).</summary>
        public static double IconSize { get; private set; } = DefaultIconSize;

        /// <summary>Label size of the running configuration.</summary>
        public static double TextSize { get; private set; } = DefaultTextSize;

        /// <summary>Sets the sizes of the running configuration from the stored values (normalized).</summary>
        public static void Configure(double storedIconSize, double storedTextSize)
        {
            IconSize = NormalizeIcon(storedIconSize);
            TextSize = NormalizeText(storedTextSize);
        }
    }
}