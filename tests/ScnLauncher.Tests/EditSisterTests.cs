using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.13 beta (SL-EDIT-SISTER): panel placement, instance colour, and source checks of the Edit-mode panel.</summary>
    public sealed class EditSisterTests
    {
        static readonly PxRect Area = new PxRect(0, 0, 1920, 1040);
        const int W = 256, H = 600, Gap = 8;

        static string Root()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray()), Encoding.UTF8);
        static string Panel() => Src("ScnLauncher", "Views", "EditPanelWindow.xaml");
        static string PanelCode() => Src("ScnLauncher", "Views", "EditPanelWindow.xaml.cs");
        static string Main() => Src("ScnLauncher", "Views", "ShellWindow.xaml");
        static string MainCode() => Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");

        // ---------- placement ----------

        [Fact]
        public void Left_side_first_top_aligned_with_a_gap()
        {
            var main = new PxRect(800, 100, 500, 200);
            var r = SisterPlacement.Place(main, W, H, Area, Gap, out var side);
            Assert.Equal(SisterPlacement.Side.Left, side);
            Assert.Equal(800 - Gap - W, r.Left);
            Assert.Equal(100, r.Top);
        }

        [Fact]
        public void Right_side_when_the_left_has_no_room()
        {
            var main = new PxRect(100, 100, 500, 200);
            var r = SisterPlacement.Place(main, W, H, Area, Gap, out var side);
            Assert.Equal(SisterPlacement.Side.Right, side);
            Assert.Equal(600 + Gap, r.Left);
        }

        [Fact]
        public void Below_when_left_and_right_have_no_room()
        {
            var main = new PxRect(100, 50, 1700, 150);
            var r = SisterPlacement.Place(main, W, H, Area, Gap, out var side);
            Assert.Equal(SisterPlacement.Side.Below, side);
            Assert.Equal(200 + Gap, r.Top);
            Assert.Equal(100, r.Left);
        }

        [Fact]
        public void Above_when_only_the_top_has_room()
        {
            var main = new PxRect(100, 800, 1700, 200);
            var r = SisterPlacement.Place(main, W, H, Area, Gap, out var side);
            Assert.Equal(SisterPlacement.Side.Above, side);
            Assert.Equal(800 - Gap - H, r.Top);
        }

        [Fact]
        public void Tall_side_placement_slides_up_to_stay_inside_the_area()
        {
            var main = new PxRect(800, 900, 500, 100);
            var r = SisterPlacement.Place(main, W, H, Area, Gap, out var side);
            Assert.Equal(SisterPlacement.Side.Left, side);
            Assert.Equal(1040 - H, r.Top);
        }

        [Fact]
        public void No_side_fits_uses_the_side_with_most_room_clamped_inside()
        {
            var main = new PxRect(150, 300, 1650, 500); // 150 left, 120 right, 240 below, 300 above
            var r = SisterPlacement.Place(main, W, H, Area, Gap, out var side);
            Assert.Equal(SisterPlacement.Side.Above, side);
            Assert.True(r.Left >= 0 && r.Top >= 0 && r.Right <= 1920 && r.Bottom <= 1040);
        }

        [Fact]
        public void Placement_on_a_negative_monitor()
        {
            var area = new PxRect(-2560, -200, 2560, 1380);
            var main = new PxRect(-1200, 0, 400, 150);
            var r = SisterPlacement.Place(main, W, H, area, 12, out var side);
            Assert.Equal(SisterPlacement.Side.Left, side);
            Assert.Equal(-1200 - 12 - W, r.Left);
        }

        [Fact]
        public void Follow_keeps_the_offset_and_clamps_at_the_edge()
        {
            var main = new PxRect(800, 100, 500, 200);
            var r = SisterPlacement.Follow(main, -264, 0, W, H, Area);
            Assert.Equal(536, r.Left);
            var moved = new PxRect(100, 100, 500, 200);
            var c = SisterPlacement.Follow(moved, -264, 0, W, H, Area);
            Assert.Equal(0, c.Left);
            Assert.Equal(100, c.Top);
        }

        // ---------- instance colour ----------

        [Fact]
        public void Fnv1a_matches_the_reference_values()
        {
            Assert.Equal(2166136261u, InstanceColor.Fnv1a(""));
            Assert.Equal(0xE40C292Cu, InstanceColor.Fnv1a("a"));
            Assert.Equal(0xBF9CF968u, InstanceColor.Fnv1a("foobar"));
        }

        [Fact]
        public void Colour_is_stable_and_ignores_case_and_slashes()
        {
            var a = InstanceColor.For(@"C:\Users\SCN\AppData\Roaming\ScnLauncher\settings.json");
            Assert.Equal(a, InstanceColor.For(@"c:/users/scn/appdata/roaming/scnlauncher/SETTINGS.JSON"));
            Assert.Contains(a, InstanceColor.Palette);
            Assert.Equal(6, InstanceColor.Palette.Length);
            Assert.Equal(6, InstanceColor.Palette.Distinct().Count());
        }

        [Fact]
        public void Different_files_use_several_colours()
        {
            var used = Enumerable.Range(0, 40).Select(i => InstanceColor.Index(@"D:\configs\test" + i + ".json")).Distinct().Count();
            Assert.True(used >= 5, "only " + used + " colours for 40 files");
        }

        // ---------- sources ----------

        [Fact]
        public void Main_window_has_no_edit_bar_and_no_settings_column()
        {
            var x = Main();
            Assert.DoesNotContain("x:Name=\"EditBar\"", x);
            Assert.DoesNotContain("x:Name=\"SettingsRow\"", x);
            Assert.DoesNotContain("x:Name=\"BodyGrid\"", x);
            Assert.Contains("x:Name=\"GroupsHost\"", x);
            Assert.DoesNotContain("EditModeShift", MainCode());
            Assert.False(File.Exists(Path.Combine(Root(), "ScnLauncher.Core", "Services", "EditModeShift.cs")));
        }

        // ---------- 3.13 beta2: focus-driven close badge ----------

        [Theory]
        [InlineData(true, false, false, true)]
        [InlineData(false, false, false, false)]
        [InlineData(false, false, true, false)]
        [InlineData(true, true, false, true)]
        [InlineData(false, true, true, true)]
        [InlineData(true, true, true, true)]
        [InlineData(false, true, false, false)]
        public void Close_badge_visibility_follows_focus_in_normal_and_edit_modes(bool mainActive, bool editMode, bool panelActive, bool expected)
        {
            Assert.Equal(expected, CloseBadgeVisibility.ShouldShow(mainActive, editMode, panelActive));
        }

        [Fact]
        public void Main_window_close_badge_is_focus_driven_with_no_hover_timer()
        {
            var c = MainCode();
            Assert.Contains("CloseBadgeVisibility.ShouldShow(", c);
            Assert.Contains("UpdateCloseBadge()", c);
            Assert.Contains("_panel.Activated +=", c);
            Assert.Contains("_panel.Deactivated +=", c);
            Assert.DoesNotContain("_closeBadgeTimer", c);
            Assert.DoesNotContain("CloseZoneDip", c);
            Assert.DoesNotContain("Window_MouseMove", c);
            Assert.DoesNotContain("Window_MouseMove", Main());
        }

        [Fact]
        public void Panel_holds_the_edit_bar_title_buttons_and_the_column()
        {
            var x = Panel();
            Assert.Contains("x:Name=\"EditBar\"", x);
            Assert.Contains("x:Name=\"SettingsRow\"", x);
            Assert.Contains("Text=\"{Binding EditBarTitle, Mode=OneWay}\"", x);
            Assert.Contains("Text=\"{Binding ActiveConfigFileName, Mode=OneWay}\"", x);
            Assert.DoesNotContain("ActiveConfigTitleSuffix", x);
            foreach (var b in new[] { "Command=\"{Binding AddGroupCommand}\"", "Click=\"StartOtherConfigs_Click\"", "Command=\"{Binding OpenHelpCommand}\"", "Command=\"{Binding ExitEditCommand}\"" })
                Assert.Contains(b, x);
            // 3.13 beta2: check button replaces X; power-off button removed from Settings panel.
            Assert.Contains("Content=\"&#xE73E;\"", x);
            Assert.Contains("Style=\"{StaticResource ExitEditBtn}\"", x);
            Assert.DoesNotContain("Command=\"{Binding ExitCommand}\"", x);
            Assert.DoesNotContain("&#xE7E8;", x);
            Assert.DoesNotContain("&#xE8BB;", x);
            int title = x.IndexOf("EditBarTitle", StringComparison.Ordinal);
            int file = x.IndexOf("ActiveConfigFileName", StringComparison.Ordinal);
            int icons = x.IndexOf("AddGroupCommand", StringComparison.Ordinal);
            Assert.True(title > 0 && file > title && icons > file);
            Assert.True(x.IndexOf("x:Name=\"EditBar\"", StringComparison.Ordinal) < x.IndexOf("x:Name=\"SettingsRow\"", StringComparison.Ordinal));
        }

        [Fact]
        public void Panel_window_is_owned_borderless_not_resizable_and_hidden_until_placed()
        {
            var x = Panel();
            var tag = Regex.Match(x, "<Window [^>]*>", RegexOptions.Singleline).Value;
            Assert.Contains("ShowInTaskbar=\"False\"", tag);
            Assert.Contains("ResizeMode=\"NoResize\"", tag);
            Assert.Contains("WindowStyle=\"None\"", tag);
            Assert.Contains("SizeToContent=\"WidthAndHeight\"", tag);
            Assert.Contains("Opacity=\"0\"", tag);
            Assert.Contains("Owner = main;", PanelCode());
            Assert.Contains("_panel.Opacity = 1;", MainCode());
        }

        [Fact]
        public void Closing_the_panel_or_Esc_leaves_edit_mode()
        {
            var c = PanelCode();
            Assert.Contains("e.Cancel = true;", c);
            Assert.Contains("_main.LeaveEditMode", c);
            Assert.Contains("Key.Escape", c);
            var m = MainCode();
            Assert.Contains("void Window_KeyDown(", m);
            Assert.Contains("KeyDown=\"Window_KeyDown\"", Main());
            Assert.Contains("_vm.ExitEditCommand.Execute(null)", m);
            Assert.Contains("ClosePanel();", m);
        }

        [Fact]
        public void Panel_follows_moves_and_size_changes_and_keeps_a_user_offset()
        {
            var m = MainCode();
            Assert.Contains("FollowMain(resized: false);", m);
            Assert.Contains("SizeChanged += (_, __) => FollowMain(resized: true);", m);
            Assert.Contains("SisterPlacement.Place(", m);
            Assert.Contains("SisterPlacement.Follow(", m);
            Assert.Contains("MovedByUser = true;", PanelCode());
        }

        [Fact]
        public void Edit_mode_frame_is_3_px_in_the_instance_colour()
        {
            var m = MainCode();
            Assert.Contains("Chrome.BorderBrush = InstanceBrush();", m);
            Assert.Contains("Chrome.BorderThickness = new Thickness(3);", m);
            Assert.Contains("InstanceColor.For(path)", m);
            Assert.Contains("SystemColors.HighlightBrush", m);
            Assert.DoesNotContain("Chrome.BorderBrush = Brushes.White;", m);
            Assert.Contains("BorderThickness=\"3\"", Panel());
        }

        [Fact]
        public void Every_save_path_uses_the_window_position_or_a_held_correction()
        {
            var app = Src("ScnLauncher", "App.xaml.cs");
            Assert.Contains("vm.Left = _window.LeftForSave;", app);
            Assert.Contains("vm.Top = _window.TopForSave;", app);
            Assert.True(Regex.Matches(app, @"_settings = Snapshot\(\);").Count == 2);
            var win = MainCode();
            Assert.Contains("public double LeftForSave => _saved.Left(Left);", win);
            Assert.Contains("_vm.Left = LeftForSave;", win);
        }

        [Fact]
        public void Official_version_and_no_setup_suffix()
        {
            var props = Src("Directory.Build.props");
            Assert.Contains("<Version>3.13.0.0</Version>", props);
            Assert.DoesNotContain("beta", props);
            Assert.Contains("<FileVersion>3.13.0.0</FileVersion>", props);
            var iss = Src("Setup", "ScnLauncher_setup.iss");
            Assert.Contains("#define MyAppVersionSuffix \"\"", iss);
            Assert.Contains("OutputBaseFilename={#MyAppName}_setup_{#MyAppVersion}{#MyAppVersionSuffix}", iss);
        }

        [Fact]
        public void Release_files_and_help_describe_the_panel()
        {
            var ch = Src("CHANGES.md");
            Assert.True(ch.IndexOf("## 3.13.0.0 ", StringComparison.Ordinal) >= 0);
            Assert.True(ch.IndexOf("## 3.13.0.0 ", StringComparison.Ordinal) < ch.IndexOf("## 3.13.0.0-beta2", StringComparison.Ordinal));
            Assert.True(ch.IndexOf("## 3.13.0.0-beta2", StringComparison.Ordinal) >= 0);
            Assert.True(ch.IndexOf("## 3.13.0.0-beta2", StringComparison.Ordinal) < ch.IndexOf("## 3.12.0.0", StringComparison.Ordinal));
            var hist = Src("Setup", "history.txt");
            Assert.Contains("3.13.0.0 - ", hist);
            Assert.True(hist.IndexOf("3.13.0.0 - ", StringComparison.Ordinal) < hist.IndexOf("3.13.0.0-beta2 - ", StringComparison.Ordinal));
            foreach (var c in new[] { "en", "fr" })
            {
                var a = Src("ScnLauncher", "Help", "help." + c + ".html");
                Assert.Equal(a, Src("docs", "help." + c + ".html"));
                Assert.Contains("id=\"edit-panel\"", a);
            }
        }

        // ---------- 3.13.0.0: two-way window link and French profile wording ----------

        [Fact]
        public void MainForPanel_keeps_the_offset_when_the_panel_moves()
        {
            var (left, top) = SisterPlacement.MainForPanel(536, 100, -264, 0);
            Assert.Equal(800, left);
            Assert.Equal(100, top);
            var moved = SisterPlacement.MainForPanel(436, 140, -264, 0);
            Assert.Equal(700, moved.Left);
            Assert.Equal(140, moved.Top);
            // Moving the main window there puts the panel back at the dragged place (no clamp needed inside the area).
            var back = SisterPlacement.Follow(new PxRect(moved.Left, moved.Top, 500, 200), -264, 0, W, H, Area);
            Assert.Equal(436, back.Left);
            Assert.Equal(140, back.Top);
        }

        [Fact]
        public void Dragging_the_panel_moves_the_main_window_with_it()
        {
            var panel = PanelCode();
            Assert.Contains("LocationChanged=\"Panel_LocationChanged\"", Panel());
            Assert.Contains("_main.BeginPanelDrag();", panel);
            Assert.Contains("if (_dragging) _main.PanelDragged();", panel);
            var m = MainCode();
            Assert.Contains("SisterPlacement.MainForPanel(", m);
            Assert.Contains("if (_movingMainForPanel) return;", m);
            Assert.Contains("_saved.UserMoved();", m.Substring(m.IndexOf("internal void PanelMovedByUser()", StringComparison.Ordinal)));
            Assert.Contains("Owner = main;", panel);
        }

        [Fact]
        public void French_settings_say_profils_and_exporter_le_profil()
        {
            var fr = Src("ScnLauncher", "Properties", "Resources.fr.resx");
            Assert.Contains("<value>Profils et export</value>", fr);
            Assert.Contains("<value>Exporter le profil</value>", fr);
            Assert.DoesNotContain("Jeux et export", fr);
            Assert.DoesNotContain("Exporter la config<", fr);
            Assert.Contains("<value>Export config</value>", Src("ScnLauncher", "Properties", "Resources.resx"));
            foreach (var dir in new[] { "ScnLauncher", "docs" })
            {
                var help = dir == "docs" ? Src("docs", "help.fr.html") : Src("ScnLauncher", "Help", "help.fr.html");
                Assert.Contains("Profils et export", help);
                Assert.Contains("Exporter le profil", help);
                Assert.DoesNotContain("Jeux et export", help);
                Assert.DoesNotContain("Exporter la config", help);
                Assert.DoesNotContain("bêta", help);
                var en = dir == "docs" ? Src("docs", "help.en.html") : Src("ScnLauncher", "Help", "help.en.html");
                Assert.DoesNotContain("3.13 beta", en);
            }
        }
    }
}
