using System;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.9.1: pure position logic of the Edit-mode settings column (always on the left). On entering Edit mode the window is moved
    /// left so that the rows stay where they are on the screen, clamped to the left edge of the monitor's working area; on leaving
    /// it is moved back by the offset that was really applied. The position written to the settings file is always the Normal-mode
    /// position: while the window is shifted, the applied offset is added back to the window position.
    /// All values are DIPs (WPF window coordinates), so no DPI conversion is needed for the arithmetic; only the monitor working
    /// area, read in physical pixels, is converted to DIPs by the caller.
    /// </summary>
    public sealed class EditModeShift
    {
        /// <summary>Nominal width of the settings column in DIPs (the real shift is measured from the layout).</summary>
        public const double ColumnWidth = 250;

        /// <summary>True between <see cref="Enter"/> and <see cref="Leave"/>.</summary>
        public bool IsShifted { get; private set; }

        /// <summary>Distance in DIPs the window was really moved left on entering Edit mode (0 or more; less than wanted when clamped).</summary>
        public double AppliedOffset { get; private set; }

        /// <summary>
        /// Entering Edit mode. <paramref name="windowLeft"/> is the current window left, <paramref name="workAreaLeft"/> the left edge of the
        /// working area of the monitor the window is on, <paramref name="desiredShift"/> the distance to move left (the space the column adds).
        /// Returns the new window left. A window already at or left of the working-area edge is not moved.
        /// </summary>
        public double Enter(double windowLeft, double workAreaLeft, double desiredShift)
        {
            if (IsShifted) return windowLeft;
            if (double.IsNaN(desiredShift) || desiredShift < 0) desiredShift = 0;
            double target = windowLeft - desiredShift;
            if (target < workAreaLeft) target = workAreaLeft;
            if (target > windowLeft) target = windowLeft;
            AppliedOffset = windowLeft - target;
            IsShifted = true;
            return target;
        }

        /// <summary>Leaving Edit mode. Returns the window left moved back right by the offset that was applied on entering.</summary>
        public double Leave(double windowLeft)
        {
            if (!IsShifted) return windowLeft;
            double restored = windowLeft + AppliedOffset;
            IsShifted = false;
            AppliedOffset = 0;
            return restored;
        }

        /// <summary>The left coordinate to write to the settings file: the Normal-mode position (window left plus the applied offset while shifted).</summary>
        public double SavedLeft(double windowLeft) => IsShifted ? windowLeft + AppliedOffset : windowLeft;
    }
}