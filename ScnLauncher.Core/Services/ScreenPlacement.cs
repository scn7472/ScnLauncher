using System;
using System.Collections.Generic;
using System.Linq;

namespace ScnLauncher.Services
{
    /// <summary>3.12 (SL-SCREEN-SAFE): a rectangle in physical pixels (virtual-screen coordinates, may be negative).</summary>
    public readonly struct PxRect
    {
        /// <summary>Creates a rectangle; a negative size is taken as 0.</summary>
        public PxRect(int left, int top, int width, int height)
        {
            Left = left; Top = top; Width = Math.Max(0, width); Height = Math.Max(0, height);
        }

        /// <summary>Left edge.</summary>
        public int Left { get; }
        /// <summary>Top edge.</summary>
        public int Top { get; }
        /// <summary>Width (never negative).</summary>
        public int Width { get; }
        /// <summary>Height (never negative).</summary>
        public int Height { get; }
        /// <summary>Right edge (exclusive).</summary>
        public int Right => Left + Width;
        /// <summary>Bottom edge (exclusive).</summary>
        public int Bottom => Top + Height;

        /// <summary>Same size at another position.</summary>
        public PxRect Offset(int left, int top) => new PxRect(left, top, Width, Height);

        /// <summary>Common part of two rectangles (size 0 when they do not overlap).</summary>
        public PxRect Intersect(PxRect o)
        {
            int l = Math.Max(Left, o.Left), t = Math.Max(Top, o.Top);
            int r = Math.Min(Right, o.Right), b = Math.Min(Bottom, o.Bottom);
            return r > l && b > t ? new PxRect(l, t, r - l, b - t) : new PxRect(l, t, 0, 0);
        }

        /// <summary>Text form for test messages.</summary>
        public override string ToString() => Left + "," + Top + " " + Width + "x" + Height;
    }

    /// <summary>3.12: one monitor: its working area (without the taskbar) in physical pixels and its scale (DPI / 96).</summary>
    public sealed class MonitorArea
    {
        /// <summary>Creates a monitor; a scale of 0 or less is taken as 1.</summary>
        public MonitorArea(PxRect workArea, double scale, bool isPrimary)
        {
            WorkArea = workArea; Scale = scale <= 0 ? 1.0 : scale; IsPrimary = isPrimary;
        }

        /// <summary>Working area (without the taskbar), physical pixels.</summary>
        public PxRect WorkArea { get; }
        /// <summary>DPI / 96 of this monitor.</summary>
        public double Scale { get; }
        /// <summary>True for the primary monitor.</summary>
        public bool IsPrimary { get; }
    }

    /// <summary>
    /// 3.12 (SL-SCREEN-SAFE): pure geometry that keeps a window reachable. All values are physical pixels, so monitors with
    /// different scaling are compared correctly; DIP sizes (100 x 40, 80 from the top) are converted with the monitor's scale.
    /// </summary>
    public static class ScreenPlacement
    {
        /// <summary>Minimum visible width, in DIPs, that makes a window reachable (spec R2).</summary>
        public const double MinVisibleWidthDip = 100;
        /// <summary>Minimum visible height, in DIPs (spec R2).</summary>
        public const double MinVisibleHeightDip = 40;
        /// <summary>First start: distance from the top of the primary working area, in DIPs (spec R16).</summary>
        public const double FirstRunTopDip = 80;

        /// <summary>
        /// True when some working area contains the window's top edge and a part of the window of at least 100 x 40 DIPs
        /// (or the whole window when it is smaller than that).
        /// </summary>
        public static bool IsReachable(PxRect window, IReadOnlyList<MonitorArea> monitors)
        {
            foreach (var m in monitors)
            {
                var wa = m.WorkArea;
                if (window.Top < wa.Top || window.Top >= wa.Bottom) continue;
                var part = window.Intersect(wa);
                int needW = (int)Math.Min(window.Width, Math.Ceiling(MinVisibleWidthDip * m.Scale));
                int needH = (int)Math.Min(window.Height, Math.Ceiling(MinVisibleHeightDip * m.Scale));
                if (part.Width >= Math.Max(1, needW) && part.Height >= Math.Max(1, needH)) return true;
            }
            return false;
        }

        /// <summary>Squared distance between two rectangles (0 when they touch or overlap).</summary>
        public static long Distance2(PxRect a, PxRect b)
        {
            long dx = Math.Max(0, Math.Max(b.Left - a.Right, a.Left - b.Right));
            long dy = Math.Max(0, Math.Max(b.Top - a.Bottom, a.Top - b.Bottom));
            return dx * dx + dy * dy;
        }

        /// <summary>
        /// Monitor nearest to the window: the largest overlap when it overlaps some working areas, else the smallest distance;
        /// the primary monitor wins a tie. Null only when the list is empty.
        /// </summary>
        public static MonitorArea? Nearest(PxRect window, IReadOnlyList<MonitorArea> monitors)
        {
            MonitorArea? best = null;
            long bestArea = -1, bestDist = long.MaxValue;
            foreach (var m in monitors)
            {
                var part = window.Intersect(m.WorkArea);
                long area = (long)part.Width * part.Height;
                long dist = Distance2(window, m.WorkArea);
                bool better;
                if (best == null) better = true;
                else if (area > 0 || bestArea > 0) better = area > bestArea || (area == bestArea && m.IsPrimary && !best.IsPrimary);
                else better = dist < bestDist || (dist == bestDist && m.IsPrimary && !best.IsPrimary);
                if (better) { best = m; bestArea = area; bestDist = dist; }
            }
            return best;
        }

        /// <summary>
        /// Moves the window fully inside the working area. A window wider or taller than the area is aligned on its left or top
        /// edge, so the top strip stays reachable (spec R7).
        /// </summary>
        public static PxRect ClampInto(PxRect window, PxRect area)
        {
            int left = window.Width >= area.Width ? area.Left : Math.Min(Math.Max(window.Left, area.Left), area.Right - window.Width);
            int top = window.Height >= area.Height ? area.Top : Math.Min(Math.Max(window.Top, area.Top), area.Bottom - window.Height);
            return window.Offset(left, top);
        }

        /// <summary>The corrected rectangle, or null when the window is already reachable (or there is no monitor).</summary>
        public static PxRect? Correct(PxRect window, IReadOnlyList<MonitorArea> monitors)
        {
            if (monitors == null || monitors.Count == 0 || IsReachable(window, monitors)) return null;
            var m = Nearest(window, monitors)!;
            return ClampInto(window, m.WorkArea);
        }

        /// <summary>First start (no settings file): centred horizontally, 80 DIPs below the top of the primary working area.</summary>
        public static PxRect FirstRun(PxRect window, IReadOnlyList<MonitorArea> monitors)
        {
            var m = monitors.FirstOrDefault(x => x.IsPrimary) ?? monitors.FirstOrDefault();
            if (m == null) return window;
            var wa = m.WorkArea;
            int left = wa.Left + (wa.Width - window.Width) / 2;
            int top = wa.Top + (int)Math.Round(FirstRunTopDip * m.Scale);
            return ClampInto(window.Offset(left, top), wa);
        }
    }

    /// <summary>
    /// 3.12 (spec R6, G4): a position corrected by the program is never saved. The position read from the settings file is kept
    /// and written by every save until the user moves the window himself; then the window position is saved again.
    /// </summary>
    public sealed class SavedPosition
    {
        double _left, _top;

        /// <summary>True while the saved position is held (the window was moved by a correction, not by the user).</summary>
        public bool IsHeld { get; private set; }

        /// <summary>Called before a correction moves the window: holds the position that belongs in the file (only the first time).</summary>
        public void Correcting(double savedLeft, double savedTop)
        {
            if (IsHeld) return;
            _left = savedLeft; _top = savedTop; IsHeld = true;
        }

        /// <summary>The user moved the window: from now on the window position is saved.</summary>
        public void UserMoved() => IsHeld = false;

        /// <summary>The left to save: the held one, or the window left.</summary>
        public double Left(double windowLeft) => IsHeld ? _left : windowLeft;
        /// <summary>The top to save: the held one, or the window top.</summary>
        public double Top(double windowTop) => IsHeld ? _top : windowTop;
    }
}
