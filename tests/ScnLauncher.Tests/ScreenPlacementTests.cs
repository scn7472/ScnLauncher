using System.Collections.Generic;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.12 (SL-SCREEN-SAFE): pure geometry in physical pixels, fake monitor layouts (negative coordinates, mixed DPI).</summary>
    public class ScreenPlacementTests
    {
        // Primary 1920x1080 at 100 % (taskbar 40 px at the bottom); a 2560x1440 monitor at 150 % on its left.
        static readonly MonitorArea Primary = new MonitorArea(new PxRect(0, 0, 1920, 1040), 1.0, true);
        static readonly MonitorArea LeftHiDpi = new MonitorArea(new PxRect(-2560, -200, 2560, 1380), 1.5, false);
        static List<MonitorArea> Two() => new List<MonitorArea> { Primary, LeftHiDpi };
        static List<MonitorArea> One() => new List<MonitorArea> { Primary };

        [Fact]
        public void Window_fully_inside_is_reachable_and_not_moved()
        {
            var w = new PxRect(80, 80, 400, 120);
            Assert.True(ScreenPlacement.IsReachable(w, One()));
            Assert.Null(ScreenPlacement.Correct(w, One()));
        }

        [Fact]
        public void Window_on_a_negative_monitor_is_reachable_while_that_monitor_exists()
        {
            var w = new PxRect(-1500, 100, 600, 180);
            Assert.True(ScreenPlacement.IsReachable(w, Two()));
            Assert.Null(ScreenPlacement.Correct(w, Two()));
        }

        [Fact]
        public void Removed_monitor_moves_the_window_to_the_nearest_working_area()
        {
            var w = new PxRect(-1500, 100, 600, 180);
            var c = ScreenPlacement.Correct(w, One());
            Assert.NotNull(c);
            Assert.Equal(0, c!.Value.Left);
            Assert.Equal(100, c.Value.Top);
            Assert.Equal(600, c.Value.Width);
            Assert.True(ScreenPlacement.IsReachable(c.Value, One()));
        }

        [Fact]
        public void Partly_visible_window_with_enough_top_strip_is_left_alone()
        {
            // 150 px wide and 120 px high still on the primary (needs 100 x 40 at 100 %).
            var w = new PxRect(1770, 500, 600, 200);
            Assert.True(ScreenPlacement.IsReachable(w, One()));
        }

        [Fact]
        public void Too_small_visible_part_is_corrected()
        {
            var w = new PxRect(1870, 500, 600, 200); // only 50 px visible
            Assert.False(ScreenPlacement.IsReachable(w, One()));
            var c = ScreenPlacement.Correct(w, One())!.Value;
            Assert.Equal(1920 - 600, c.Left);
            Assert.Equal(500, c.Top);
        }

        [Fact]
        public void Top_edge_above_the_working_area_is_corrected()
        {
            var w = new PxRect(200, -60, 400, 200); // the drag strip is off screen
            Assert.False(ScreenPlacement.IsReachable(w, One()));
            Assert.Equal(0, ScreenPlacement.Correct(w, One())!.Value.Top);
        }

        [Fact]
        public void Top_edge_under_the_taskbar_is_corrected()
        {
            var w = new PxRect(200, 1050, 400, 200);
            Assert.False(ScreenPlacement.IsReachable(w, One()));
            Assert.Equal(1040 - 200, ScreenPlacement.Correct(w, One())!.Value.Top);
        }

        [Fact]
        public void Visible_part_threshold_uses_the_monitor_scale()
        {
            // 120 px visible: enough at 100 % (100 px) but not at 150 % (150 px).
            var onPrimary = new PxRect(1800, 300, 500, 200);
            Assert.True(ScreenPlacement.IsReachable(onPrimary, One()));
            var hi = new List<MonitorArea> { new MonitorArea(new PxRect(0, 0, 1920, 1040), 1.5, true) };
            Assert.False(ScreenPlacement.IsReachable(onPrimary, hi));
        }

        [Fact]
        public void Window_wider_than_the_area_is_aligned_left_and_top_strip_stays_reachable()
        {
            var w = new PxRect(-3000, 2000, 2500, 1200);
            var c = ScreenPlacement.Correct(w, One())!.Value;
            Assert.Equal(0, c.Left);
            Assert.Equal(0, c.Top);
            Assert.Equal(2500, c.Width);
            Assert.True(ScreenPlacement.IsReachable(c, One()));
        }

        [Fact]
        public void Nearest_prefers_overlap_then_distance_then_primary()
        {
            var right = new MonitorArea(new PxRect(1920, 0, 1920, 1040), 1.0, false);
            var mons = new List<MonitorArea> { Primary, right };
            Assert.Same(right, ScreenPlacement.Nearest(new PxRect(1800, 10, 400, 100), mons)); // 280 px on the right, 120 on the primary
            Assert.Same(right, ScreenPlacement.Nearest(new PxRect(4000, 10, 100, 100), mons));
            // Exactly between two monitors that are far apart: the primary wins the tie.
            var other = new MonitorArea(new PxRect(3000, 0, 1000, 1000), 1.0, false);
            var tie = new List<MonitorArea> { other, Primary };
            Assert.Same(Primary, ScreenPlacement.Nearest(new PxRect(2410, 0, 100, 100), tie));
        }

        [Fact]
        public void No_monitor_means_no_correction()
        {
            Assert.Null(ScreenPlacement.Correct(new PxRect(-5000, -5000, 100, 100), new List<MonitorArea>()));
        }

        [Fact]
        public void First_run_is_centred_80_dip_below_the_top_of_the_primary()
        {
            var w = new PxRect(80, 80, 300, 90);
            var c = ScreenPlacement.FirstRun(w, Two());
            Assert.Equal((1920 - 300) / 2, c.Left);
            Assert.Equal(80, c.Top);
            var hi = new List<MonitorArea> { new MonitorArea(new PxRect(0, 0, 3840, 2100), 2.0, true) };
            Assert.Equal(160, ScreenPlacement.FirstRun(w, hi).Top);
        }

        [Fact]
        public void Saved_position_is_held_after_a_correction_until_the_user_moves()
        {
            var s = new SavedPosition();
            Assert.False(s.IsHeld);
            Assert.Equal(12, s.Left(12));
            s.Correcting(-1500, 100);
            Assert.True(s.IsHeld);
            Assert.Equal(-1500, s.Left(0));
            Assert.Equal(100, s.Top(5));
            s.Correcting(0, 0); // a second correction keeps the first saved position
            Assert.Equal(-1500, s.Left(0));
            s.UserMoved();
            Assert.False(s.IsHeld);
            Assert.Equal(300, s.Left(300));
            Assert.Equal(40, s.Top(40));
        }
    }
}
