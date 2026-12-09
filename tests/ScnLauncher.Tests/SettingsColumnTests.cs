using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.9.0.0 (BL-027): the Edit-mode settings column. Number-box rules and the column side are UI-free (Core) and tested for real;
    /// the WPF XAML and code are checked as text (the window is never shown). Culture is set explicitly.
    /// </summary>
    public sealed class SettingsColumnTests : IDisposable
    {
        readonly CultureInfo _oldCulture = CultureInfo.CurrentCulture;

        public SettingsColumnTests() { CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; }

        public void Dispose() { CultureInfo.CurrentCulture = _oldCulture; }

        static readonly string[] Codes = { "", "fr", "de", "es", "it", "pt", "nl", "pl", "ja", "zh", "ru" };
        public static IEnumerable<object[]> AllCodes() => Codes.Select(c => new object[] { c });

        static string Root()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray()), Encoding.UTF8);

        // ---------- side rule ----------

        [Theory]
        [InlineData("Left", SettingsSide.Right)]
        [InlineData("Center", SettingsSide.Right)]
        [InlineData("Centre", SettingsSide.Right)]
        [InlineData("Right", SettingsSide.Left)]
        [InlineData("right", SettingsSide.Left)]
        [InlineData("", SettingsSide.Right)]
        [InlineData(null, SettingsSide.Right)]
        public void Column_is_right_unless_the_icons_are_right_aligned(string? alignment, SettingsSide expected)
        {
            Assert.Equal(expected, NumberBoxRules.SideFor(alignment));
        }

        // ---------- number box rules ----------

        [Theory]
        [InlineData("", true)]
        [InlineData("0123456789", true)]
        [InlineData("12a", false)]
        [InlineData("-5", false)]
        [InlineData("1.5", false)]
        [InlineData("1,5", false)]
        [InlineData(" 5", false)]
        [InlineData("\u0663\u0664", false)] // Arabic-Indic digits are not accepted
        public void Only_ascii_digits_can_be_typed(string text, bool ok)
        {
            Assert.Equal(ok, NumberBoxRules.IsDigits(text));
        }

        [Theory]
        [InlineData(40, 1, 2, 16, 128, 42)]
        [InlineData(40, -1, 2, 16, 128, 38)]
        [InlineData(127, 1, 2, 16, 128, 128)]
        [InlineData(128, 1, 2, 16, 128, 128)]
        [InlineData(17, -1, 2, 16, 128, 16)]
        [InlineData(16, -1, 2, 16, 128, 16)]
        [InlineData(10, 1, 1, 6, 32, 11)]
        [InlineData(32, 1, 1, 6, 32, 32)]
        [InlineData(6, -1, 1, 6, 32, 6)]
        [InlineData(500, -1, 1, 6, 32, 31)]   // an out-of-range value first comes back in range
        [InlineData(10, 0, 1, 6, 32, 10)]
        public void Arrows_wheel_and_keys_step_and_clamp(double value, int dir, double step, double min, double max, double expected)
        {
            Assert.Equal(expected, NumberBoxRules.Step(value, dir, step, min, max));
        }

        [Theory]
        [InlineData("24", 16, 128, true, 24)]
        [InlineData("  24  ", 16, 128, true, 24)]
        [InlineData("007", 6, 32, true, 7)]
        [InlineData("1", 16, 128, true, 16)]      // below the range: clamped
        [InlineData("999", 16, 128, true, 128)]   // above the range: clamped
        [InlineData("999999", 6, 32, true, 32)]
        [InlineData("", 16, 128, false, 0)]
        [InlineData("  ", 16, 128, false, 0)]
        [InlineData("abc", 16, 128, false, 0)]
        [InlineData("-5", 16, 128, false, 0)]
        [InlineData("2.5", 16, 128, false, 0)]
        [InlineData("1234567", 16, 128, false, 0)] // longer than MaxDigits
        public void Typed_text_is_committed_clamped_or_refused(string text, double min, double max, bool ok, double expected)
        {
            Assert.Equal(ok, NumberBoxRules.TryCommit(text, min, max, out var value));
            if (ok) Assert.Equal(expected, value);
        }

        [Theory]
        [InlineData("fr-FR")]
        [InlineData("de-DE")]
        [InlineData("ar-SA")]
        [InlineData("")]
        public void Typed_digits_commit_the_same_under_any_culture(string culture)
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                Assert.True(NumberBoxRules.TryCommit("48", 16, 128, out var v));
                Assert.Equal(48, v);
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [Fact]
        public void Format_rounds_to_a_whole_number()
        {
            Assert.Equal("40", NumberBoxRules.Format(40));
            Assert.Equal("13", NumberBoxRules.Format(12.5));
            Assert.Equal("10", NumberBoxRules.Format(9.6));
        }

        [Fact]
        public void Display_sizes_follow_the_values_set_live()
        {
            try
            {
                DisplaySizes.Configure(64, 14);
                Assert.Equal(64, DisplaySizes.IconSize);
                Assert.Equal(14, DisplaySizes.TextSize);
                DisplaySizes.Configure(0, 0);
                Assert.Equal(40, DisplaySizes.IconSize);
                Assert.Equal(10, DisplaySizes.TextSize);
            }
            finally { DisplaySizes.Configure(0, 0); }
        }

        // ---------- XAML structure ----------

        static XDocument Xaml() => XDocument.Parse(Src("ScnLauncher", "Views", "ShellWindow.xaml"));

        static XElement Named(XDocument d, string name) =>
            d.Descendants().First(e => e.Attributes().Any(a => a.Name.LocalName == "Name" && a.Value == name));

        [Fact]
        public void The_horizontal_settings_bar_is_gone_and_the_column_is_250_wide_in_a_scroll_viewer()
        {
            var d = Xaml();
            var col = Named(d, "SettingsRow");
            Assert.Equal("Border", col.Name.LocalName);
            Assert.Equal("250", (string?)col.Attribute("Width"));
            Assert.Equal("1", (string?)col.Attribute("Grid.Column"));
            var scroll = col.Descendants().First(e => e.Name.LocalName == "ScrollViewer");
            Assert.Equal("Auto", (string?)scroll.Attribute("VerticalScrollBarVisibility"));
            Assert.Equal("Disabled", (string?)scroll.Attribute("HorizontalScrollBarVisibility"));
            var body = Named(d, "BodyGrid");
            Assert.Equal(2, body.Descendants().First(e => e.Name.LocalName == "Grid.ColumnDefinitions").Elements().Count());
            Assert.Equal("0", (string?)Named(d, "GroupsHost").Attribute("Grid.Column"));
            // the column is a body column, not a docked bar
            Assert.Null(col.Attribute("DockPanel.Dock"));
        }

        [Fact]
        public void The_four_sections_are_in_the_specified_order()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            var i1 = x.IndexOf("Resources.SectionAppearance", StringComparison.Ordinal);
            var i2 = x.IndexOf("Resources.SectionSize", StringComparison.Ordinal);
            var i3 = x.IndexOf("Resources.SectionBehaviour", StringComparison.Ordinal);
            var i4 = x.IndexOf("Resources.SectionSetsExport", StringComparison.Ordinal);
            Assert.True(i1 > 0 && i1 < i2 && i2 < i3 && i3 < i4);
            // controls live in their section
            Assert.Contains("Resources.SectionAppearance", x);
            Assert.True(x.IndexOf("IconSizeBox", StringComparison.Ordinal) > i2 && x.IndexOf("IconSizeBox", StringComparison.Ordinal) < i3);
            Assert.True(x.IndexOf("TextSizeBox", StringComparison.Ordinal) > i2 && x.IndexOf("TextSizeBox", StringComparison.Ordinal) < i3);
            Assert.True(x.IndexOf("StartupCheck", StringComparison.Ordinal) > i3 && x.IndexOf("StartupCheck", StringComparison.Ordinal) < i4);
            Assert.True(x.IndexOf("Resources.ButtonUpdateProfile", StringComparison.Ordinal) > i4 || x.IndexOf("UpdateProfile", StringComparison.Ordinal) > i4);
        }

        [Fact]
        public void The_two_number_boxes_have_the_specified_ranges_and_bind_both_ways()
        {
            var d = Xaml();
            var icon = Named(d, "IconSizeBox");
            Assert.Equal("16", (string?)icon.Attribute("Minimum"));
            Assert.Equal("128", (string?)icon.Attribute("Maximum"));
            Assert.Equal("2", (string?)icon.Attribute("Step"));
            Assert.Equal("{Binding IconSize, Mode=TwoWay}", (string?)icon.Attribute("Value"));
            var text = Named(d, "TextSizeBox");
            Assert.Equal("6", (string?)text.Attribute("Minimum"));
            Assert.Equal("32", (string?)text.Attribute("Maximum"));
            Assert.Equal("1", (string?)text.Attribute("Step"));
            Assert.Equal("{Binding TextSize, Mode=TwoWay}", (string?)text.Attribute("Value"));
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            Assert.Contains("Resources.LabelIconSize", x);
            Assert.Contains("Resources.LabelTextSize", x);
        }

        [Fact]
        public void Labels_and_check_boxes_wrap_and_have_no_fixed_width_that_could_clip_them()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            var label = Regex.Match(x, "<Style x:Key=\"SetLabel\".*?</Style>", RegexOptions.Singleline).Value;
            Assert.Contains("TextWrapping", label);
            Assert.Contains("Wrap", label);
            var check = Regex.Match(x, "<Style x:Key=\"SetCheck\".*?</Style>", RegexOptions.Singleline).Value;
            Assert.Contains("TextWrapping", check);
            var colBtn = Regex.Match(x, "<Style x:Key=\"ColBtn\".*?</Style>", RegexOptions.Singleline).Value;
            Assert.Contains("TextWrapping", colBtn);
            Assert.DoesNotContain("Name=\"Width\"", colBtn);
        }

        [Fact]
        public void Styles_are_declared_before_the_styles_based_on_them()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            Assert.True(x.IndexOf("x:Key=\"SetCheck\"", StringComparison.Ordinal) < x.IndexOf("x:Key=\"ColCheck\"", StringComparison.Ordinal));
            Assert.True(x.IndexOf("x:Key=\"TextBtn\"", StringComparison.Ordinal) < x.IndexOf("x:Key=\"ColBtn\"", StringComparison.Ordinal));
        }

        [Fact]
        public void Existing_settings_controls_are_kept()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            foreach (var needle in new[] { "Resources.LabelStartWithWindows", "StartupCheck_Click", "LaunchOnSingleClick", "DesktopIconsVisible", "AskRestoreDesktopIcons", "SelectedProfile", "RenameProfileCommand", "DeleteProfileCommand", "UpdateProfileCommand", "SaveAsNewProfileCommand", "ExportConfig_Click", "Resources.ButtonUpdateProfile", "Resources.ButtonSaveAsNewProfile", "Resources.ButtonExportConfig" })
                Assert.Contains(needle, x);
            Assert.Equal(2, Regex.Matches(x, "<ComboBox").Count);   // flash on focus + visible rows set
            Assert.Equal(3, Regex.Matches(x, "<RadioButton").Count); // alignment
        }

        // ---------- side swap and view model ----------

        [Fact]
        public void The_window_swaps_the_column_side_with_the_alignment_rule()
        {
            var cs = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            Assert.Contains("void ApplySettingsSide()", cs);
            Assert.Contains("NumberBoxRules.SideFor(_vm.Alignment)", cs);
            Assert.Contains("nameof(ShellViewModel.Alignment)", cs);
            Assert.Contains("Grid.SetColumn(SettingsRow", cs);
            Assert.Contains("Grid.SetColumn(GroupsHost", cs);
            Assert.Contains("SettingsRow.MaxHeight", cs);
            // called once at start and again on alignment changes
            Assert.True(Regex.Matches(cs, "ApplySettingsSide\\(\\)").Count >= 3);
        }

        [Fact]
        public void The_view_model_applies_sizes_live_and_saves_them()
        {
            var vm = Src("ScnLauncher", "ViewModels", "ShellViewModel.cs");
            Assert.Contains("public double IconSize", vm);
            Assert.Contains("public double TextSize", vm);
            Assert.Contains("void ApplySizes()", vm);
            Assert.Contains("DisplaySizes.Configure(_iconSize, _textSize)", vm);
            Assert.Contains("s.IconSize = IconSize;", vm);
            Assert.Contains("s.TextSize = TextSize;", vm);
            Assert.Contains("vm._iconSize = DisplaySizes.IconSize;", vm);
            var item = Src("ScnLauncher", "ViewModels", "AppItemViewModel.cs");
            Assert.Contains("RefreshSizes()", item);
            foreach (var p in new[] { "TileWidth", "TileHeight", "IconSize", "TextSize", "LabelWidth", "MissingMarkSize" })
                Assert.Contains("nameof(" + p + ")", item.Substring(item.IndexOf("void RefreshSizes()", StringComparison.Ordinal)));
            var app = Src("ScnLauncher", "App.xaml.cs");
            Assert.DoesNotContain("IconSize = _settings.IconSize", app);
        }

        [Fact]
        public void Number_box_control_filters_input_and_supports_arrows_wheel_and_keys()
        {
            var cs = Src("ScnLauncher", "Views", "NumberBox.xaml.cs");
            Assert.Contains("NumberBoxRules.IsDigits", cs);
            Assert.Contains("NumberBoxRules.TryCommit", cs);
            Assert.Contains("NumberBoxRules.Step", cs);
            Assert.Contains("PreviewMouseWheel", cs);
            Assert.Contains("Key.Up", cs);
            Assert.Contains("Key.Down", cs);
            Assert.Contains("Key.Escape", cs);
            Assert.Contains("DataObject", cs);   // paste is filtered too
            var xaml = Src("ScnLauncher", "Views", "NumberBox.xaml");
            Assert.Equal(2, Regex.Matches(xaml, "<RepeatButton").Count);
            Assert.Contains("MaxLength=\"6\"", xaml);
        }

        // ---------- strings ----------

        static Dictionary<string, string> Resx(string code)
        {
            var file = code.Length == 0 ? "Resources.resx" : "Resources." + code + ".resx";
            return XDocument.Parse(Src("ScnLauncher", "Properties", file)).Root!.Elements("data")
                .ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);
        }

        static readonly string[] NewKeys = { "SectionAppearance", "SectionSize", "SectionBehaviour", "SectionSetsExport", "LabelIconSize", "LabelTextSize" };

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void New_strings_exist_in_every_language_and_the_designer(string code)
        {
            var r = Resx(code);
            var designer = Src("ScnLauncher", "Properties", "Resources.Designer.cs");
            foreach (var k in NewKeys)
            {
                Assert.True(r.ContainsKey(k) && r[k].Trim().Length > 0, code + " " + k);
                Assert.Contains("public static string " + k, designer);
            }
        }

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void New_strings_are_translated(string code)
        {
            if (code.Length == 0) return;
            var en = Resx("");
            var r = Resx(code);
            // "Size" and "Appearance" etc. differ from English in every other language
            foreach (var k in new[] { "SectionAppearance", "SectionBehaviour", "SectionSetsExport", "LabelIconSize", "LabelTextSize" })
                Assert.NotEqual(en[k], r[k]);
        }

        // ---------- help ----------

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void Help_describes_the_settings_column_in_every_language_and_docs_is_a_copy(string code)
        {
            var c = code.Length == 0 ? "en" : code;
            var a = File.ReadAllText(Path.Combine(Root(), "ScnLauncher", "Help", "help." + c + ".html"), Encoding.UTF8);
            var b = File.ReadAllText(Path.Combine(Root(), "docs", "help." + c + ".html"), Encoding.UTF8);
            Assert.Equal(a, b);
            Assert.Contains("id=\"settings-column\"", a);
            Assert.Contains("250", a);
            Assert.Contains("IconSize", a);
            Assert.Contains("TextSize", a);
            Assert.Contains("--config", a);
            Assert.Matches(new Regex("<footer>[^<]*2026-12-09"), a);
            Assert.DoesNotContain("data:image", a);
            // the section names of the column appear in the help text (translated)
            var r = Resx(code);
            Assert.Contains(r["SectionAppearance"].Replace("&", "&amp;"), a);
            Assert.Contains(r["SectionBehaviour"].Replace("&", "&amp;"), a);
        }

        [Fact]
        public void Help_no_longer_calls_the_folder_command_a_top_bar_button_in_any_language()
        {
            foreach (var c in Codes.Select(x => x.Length == 0 ? "en" : x))
            {
                var html = File.ReadAllText(Path.Combine(Root(), "ScnLauncher", "Help", "help." + c + ".html"), Encoding.UTF8);
                var lines = html.Split('\n').Where(l => l.Contains("AppData") && l.Contains("--config") && l.Contains("<li>"));
                foreach (var l in lines)
                    Assert.DoesNotContain("button in the top bar", l.ToLowerInvariant());
            }
            var fr = File.ReadAllText(Path.Combine(Root(), "ScnLauncher", "Help", "help.de.html"), Encoding.UTF8);
            Assert.DoesNotContain("Ordner-Schaltfläche", fr);
        }

        // ---------- version and history ----------

        [Fact]
        public void Version_changelog_history_and_readmes_say_3_9_0_0()
        {
            var props = Src("Directory.Build.props");
            Assert.Contains("<Version>3.9.0.0</Version>", props);
            Assert.Contains("MyAppExpectedVersion \"3.9.0.0\"", Src("Setup", "ScnLauncher_setup.iss"));
            var changes = Src("CHANGES.md");
            Assert.Contains("## 3.9.0.0", changes);
            Assert.Contains("BL-027", changes);
            Assert.True(changes.IndexOf("## 3.9.0.0", StringComparison.Ordinal) < changes.IndexOf("## 3.8.0.0", StringComparison.Ordinal));
            Assert.Contains("3.9.0.0", Src("Setup", "history.txt"));
            Assert.Contains("(3.9)", Src("README.md"));
            Assert.Contains("(3.9)", Src("ScnLauncher", "README.md"));
        }
    }
}