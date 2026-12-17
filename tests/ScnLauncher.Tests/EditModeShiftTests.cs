using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.9.1.0: the settings column is always on the left; entering Edit mode moves the window left by the space the column adds
    /// (clamped to the left edge of the monitor working area) and leaving moves it back by the offset really applied; the position
    /// saved in the settings file is always the Normal-mode position. The pure logic (<see cref="EditModeShift"/>) is tested for real;
    /// the WPF wiring is checked as text.
    /// </summary>
    public sealed class EditModeShiftTests
    {
        static string Root()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray()), Encoding.UTF8);

        // ---------- shift and clamp ----------

        [Fact]
        public void Enter_moves_the_window_left_by_the_wanted_shift_when_there_is_room()
        {
            var s = new EditModeShift();
            Assert.Equal(342, s.Enter(600, 0, 258));
            Assert.True(s.IsShifted);
            Assert.Equal(258, s.AppliedOffset);
        }

        [Theory]
        [InlineData(100, 0, 258, 0, 100)]      // not enough room: clamped to the working-area edge
        [InlineData(300, 0, 258, 42, 258)]
        [InlineData(258, 0, 258, 0, 258)]      // exactly at the limit
        [InlineData(3600, 3440, 258, 3440, 160)] // secondary monitor starting at x = 3440
        [InlineData(3500, 3440, 258, 3440, 60)]
        [InlineData(-1800, -1920, 258, -1920, 120)] // monitor left of the primary one
        [InlineData(600, 0, 0, 600, 0)]        // nothing to shift
        public void Enter_is_clamped_to_the_left_edge_of_the_working_area(double left, double workLeft, double wanted, double expectedLeft, double expectedApplied)
        {
            var s = new EditModeShift();
            Assert.Equal(expectedLeft, s.Enter(left, workLeft, wanted));
            Assert.Equal(expectedApplied, s.AppliedOffset);
        }

        [Fact]
        public void A_window_already_left_of_the_working_area_is_not_moved_right()
        {
            var s = new EditModeShift();
            Assert.Equal(-50, s.Enter(-50, 0, 258));
            Assert.Equal(0, s.AppliedOffset);
        }

        [Fact]
        public void Enter_twice_does_not_shift_twice()
        {
            var s = new EditModeShift();
            s.Enter(600, 0, 258);
            Assert.Equal(342, s.Enter(342, 0, 258));
            Assert.Equal(258, s.AppliedOffset);
        }

        // ---------- restore by the applied offset ----------

        [Fact]
        public void Leave_moves_the_window_back_by_the_applied_offset()
        {
            var s = new EditModeShift();
            s.Enter(600, 0, 258);
            Assert.Equal(600, s.Leave(342));
            Assert.False(s.IsShifted);
            Assert.Equal(0, s.AppliedOffset);
        }

        [Fact]
        public void Leave_after_a_clamped_shift_moves_back_only_by_what_was_applied()
        {
            var s = new EditModeShift();
            s.Enter(100, 0, 258);            // applied 100
            Assert.Equal(100, s.Leave(0));
        }

        [Fact]
        public void Leave_keeps_a_move_made_by_the_user_while_in_edit_mode()
        {
            var s = new EditModeShift();
            s.Enter(600, 0, 258);            // window at 342
            Assert.Equal(450, s.Leave(192)); // user dragged the window 150 to the left
        }

        [Fact]
        public void Leave_without_entering_changes_nothing()
        {
            var s = new EditModeShift();
            Assert.Equal(500, s.Leave(500));
        }

        [Fact]
        public void Enter_leave_enter_again_works()
        {
            var s = new EditModeShift();
            s.Enter(600, 0, 258);
            s.Leave(342);
            Assert.Equal(342, s.Enter(600, 0, 258));
            Assert.Equal(600, s.Leave(342));
        }

        // ---------- saved position ----------

        [Fact]
        public void Save_during_edit_mode_writes_the_unshifted_position()
        {
            var s = new EditModeShift();
            s.Enter(600, 0, 258);
            Assert.Equal(600, s.SavedLeft(342));
        }

        [Fact]
        public void Save_during_edit_mode_after_a_clamped_shift_writes_the_unshifted_position()
        {
            var s = new EditModeShift();
            s.Enter(100, 0, 258);
            Assert.Equal(100, s.SavedLeft(0));
        }

        [Fact]
        public void Close_during_edit_mode_writes_the_unshifted_position_even_after_the_user_moved_the_window()
        {
            var s = new EditModeShift();
            s.Enter(600, 0, 258);
            Assert.Equal(700, s.SavedLeft(442)); // dragged 100 to the right in Edit mode
        }

        [Fact]
        public void Save_in_normal_mode_writes_the_window_position()
        {
            var s = new EditModeShift();
            Assert.Equal(600, s.SavedLeft(600));
            s.Enter(600, 0, 258);
            s.Leave(342);
            Assert.Equal(600, s.SavedLeft(600));
        }

        // ---------- wiring (source checks) ----------

        [Fact]
        public void Every_save_path_uses_the_unshifted_position()
        {
            var app = Src("ScnLauncher", "App.xaml.cs");
            Assert.Contains("vm.Left = _window.LeftForSave;", app);
            Assert.DoesNotContain("vm.Left = _window.Left;", app);
            // Persist and PersistAtomic (and the export snapshot) all build on Snapshot
            Assert.True(Regex.Matches(app, @"_settings = Snapshot\(\);").Count == 2);
            var win = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            // 3.12: a held screen-safe correction (SavedPosition) wraps the unshifted position.
            Assert.Contains("public double LeftForSave => _saved.Left(_editShift.SavedLeft(Left));", win);
            Assert.Contains("_vm.Left = LeftForSave;", win);
            Assert.DoesNotContain("_vm.Left = Left;", win);
        }

        [Fact]
        public void The_window_shifts_on_entering_and_restores_on_leaving_edit_mode()
        {
            var win = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            Assert.Contains("void OnEditModePosition(bool entering)", win);
            Assert.Contains("OnEditModePosition(vm.IsEditMode);", win);
            Assert.Contains("_editShift.Enter(Left, WorkAreaLeftDip(), desired)", win);
            Assert.Contains("Left = _editShift.Leave(Left);", win);
            Assert.Contains("Screen.FromHandle(h).WorkingArea.Left", win);
            Assert.Contains("TransformFromDevice", win);   // pixels -> DIPs
        }

        [Fact]
        public void The_closing_handler_persists_through_the_snapshot()
        {
            var win = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            var i = win.IndexOf("void Window_Closing(", StringComparison.Ordinal);
            Assert.True(i > 0);
            var body = win.Substring(i, win.IndexOf("void Window_Moved(", StringComparison.Ordinal) - i);
            Assert.Contains("Persist();", body);
        }

        // ---------- column always on the left ----------

        [Fact]
        public void The_side_flip_logic_is_gone()
        {
            foreach (var f in new[] { Src("ScnLauncher", "Views", "ShellWindow.xaml.cs"), Src("ScnLauncher.Core", "Services", "NumberBoxRules.cs"), Src("ScnLauncher", "Views", "ShellWindow.xaml") })
            {
                Assert.DoesNotContain("ApplySettingsSide", f);
                Assert.DoesNotContain("SideFor", f);
                Assert.DoesNotContain("SettingsSide", f);
            }
        }
    }
}