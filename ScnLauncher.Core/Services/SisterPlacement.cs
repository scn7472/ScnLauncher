using System;
using System.Text;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.13 beta (SL-EDIT-SISTER, spec R21/R22): where the Edit-mode panel (the sister window) goes next to the main window.
    /// Pure geometry in physical pixels, inside the working area of the main window's monitor.
    /// </summary>
    public static class SisterPlacement
    {
        /// <summary>Gap between the main window and the panel, in DIPs.</summary>
        public const double GapDip = 8;

        /// <summary>Sides tried in this order.</summary>
        public enum Side { Left, Right, Below, Above }

        /// <summary>
        /// First side that fits (left, right, below, above) with <paramref name="gap"/> pixels between the windows; left/right are
        /// top-aligned with the main window and below/above left-aligned, then shifted to stay inside the area. If no side fits,
        /// the side with the most free space is used and the panel is clamped into the area (it may overlap the main window).
        /// </summary>
        public static PxRect Place(PxRect main, int width, int height, PxRect area, int gap, out Side side)
        {
            int top = ClampStart(main.Top, height, area.Top, area.Bottom);
            int left = ClampStart(main.Left, width, area.Left, area.Right);
            var left0 = new PxRect(main.Left - gap - width, top, width, height);
            var right0 = new PxRect(main.Right + gap, top, width, height);
            var below0 = new PxRect(left, main.Bottom + gap, width, height);
            var above0 = new PxRect(left, main.Top - gap - height, width, height);
            if (Inside(left0, area)) { side = Side.Left; return left0; }
            if (Inside(right0, area)) { side = Side.Right; return right0; }
            if (Inside(below0, area)) { side = Side.Below; return below0; }
            if (Inside(above0, area)) { side = Side.Above; return above0; }

            long freeLeft = main.Left - area.Left, freeRight = area.Right - main.Right;
            long freeBelow = area.Bottom - main.Bottom, freeAbove = main.Top - area.Top;
            side = Side.Left;
            var best = left0;
            long most = freeLeft;
            if (freeRight > most) { most = freeRight; side = Side.Right; best = right0; }
            if (freeBelow > most) { most = freeBelow; side = Side.Below; best = below0; }
            if (freeAbove > most) { side = Side.Above; best = above0; }
            return ScreenPlacement.ClampInto(best, area);
        }

        /// <summary>Follows the main window with a fixed offset (panel minus main, top-left corners), clamped into the area.</summary>
        public static PxRect Follow(PxRect main, int offsetX, int offsetY, int width, int height, PxRect area) =>
            ScreenPlacement.ClampInto(new PxRect(main.Left + offsetX, main.Top + offsetY, width, height), area);

        /// <summary>3.13: where the main window goes so the offset (panel minus main) stays when the user moves the panel.</summary>
        public static (int Left, int Top) MainForPanel(int panelLeft, int panelTop, int offsetX, int offsetY) =>
            (panelLeft - offsetX, panelTop - offsetY);

        static bool Inside(PxRect r, PxRect area) =>
            r.Left >= area.Left && r.Top >= area.Top && r.Right <= area.Right && r.Bottom <= area.Bottom;

        static int ClampStart(int start, int size, int min, int max) =>
            size >= max - min ? min : Math.Min(Math.Max(start, min), max - size);
    }

    /// <summary>
    /// 3.13 beta (G16, spec R26/R27): Edit-mode border colour of an instance, from a stable hash of its configuration file path.
    /// Same file, same colour, on every run and in every process; no communication between instances.
    /// </summary>
    public static class InstanceColor
    {
        /// <summary>Six colours readable on light and dark backgrounds (#AARRGGBB): blue, orange, green, magenta, cyan, yellow.</summary>
        public static readonly string[] Palette = { "#FF2F8FFF", "#FFFF8C1A", "#FF2ECC40", "#FFE040FB", "#FF00CED1", "#FFFFD21A" };

        /// <summary>Path as hashed: trimmed, forward slashes turned into backslashes, upper-case (invariant culture).</summary>
        public static string Normalize(string? path) => (path ?? "").Trim().Replace('/', '\\').ToUpperInvariant();

        /// <summary>32-bit FNV-1a of the UTF-8 bytes (stable, unlike <see cref="string.GetHashCode()"/>).</summary>
        public static uint Fnv1a(string text)
        {
            uint h = 2166136261;
            foreach (var b in Encoding.UTF8.GetBytes(text))
            {
                h ^= b;
                h *= 16777619;
            }
            return h;
        }

        /// <summary>Palette index of a configuration file.</summary>
        public static int Index(string? path) => (int)(Fnv1a(Normalize(path)) % (uint)Palette.Length);

        /// <summary>Colour (#AARRGGBB) of a configuration file.</summary>
        public static string For(string? path) => Palette[Index(path)];
    }
}
