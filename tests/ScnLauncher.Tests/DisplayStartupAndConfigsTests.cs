using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ScnLauncher.Models;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.8.0.0 (BL-019, BL-020, BL-021): PerMonitorV2 manifest, the independent IconSize / TextSize options, the Start with Windows
    /// check box (mirror of the Startup folder), the start-another-configuration list and its tray / edit-bar placement.
    /// The Startup folder is always a temp folder with plain files standing in for shortcuts; the real one is never read or written.
    /// Culture is set explicitly (fr-FR for the UI side of the settings JSON round trip, invariant otherwise).
    /// </summary>
    public sealed class DisplayStartupAndConfigsTests : IDisposable
    {
        readonly string _dir;
        readonly CultureInfo _oldCulture = CultureInfo.CurrentCulture;
        readonly CultureInfo _oldUi = CultureInfo.CurrentUICulture;

        public DisplayStartupAndConfigsTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-bl019-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            DisplaySizes.Configure(0, 0);
        }

        public void Dispose()
        {
            DisplaySizes.Configure(0, 0);
            CultureInfo.CurrentCulture = _oldCulture;
            CultureInfo.CurrentUICulture = _oldUi;
            try { Directory.Delete(_dir, true); } catch { }
        }

        static string Root()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray()), Encoding.UTF8);

        // ---------- BL-019: sizes ----------

        [Fact]
        public void Defaults_are_the_sizes_used_before_3_8()
        {
            Assert.Equal(40, DisplaySizes.IconSize);
            Assert.Equal(10, DisplaySizes.TextSize);
            Assert.Equal(76, DisplaySizes.TileWidth(DisplaySizes.IconSize, DisplaySizes.TextSize));
            Assert.Equal(68, DisplaySizes.TileHeight(DisplaySizes.IconSize, DisplaySizes.TextSize));
            Assert.Equal(72, DisplaySizes.LabelWidth(DisplaySizes.IconSize, DisplaySizes.TextSize));
            Assert.Equal(22, DisplaySizes.MissingMarkSize(DisplaySizes.IconSize));
        }

        [Theory]
        [InlineData(0, 40)]
        [InlineData(double.NaN, 40)]
        [InlineData(double.PositiveInfinity, 40)]
        [InlineData(-5, 16)]
        [InlineData(3, 16)]
        [InlineData(64, 64)]
        [InlineData(48.5, 48.5)]
        [InlineData(500, 128)]
        public void Icon_size_is_defaulted_or_clamped(double stored, double expected) => Assert.Equal(expected, DisplaySizes.NormalizeIcon(stored));

        [Theory]
        [InlineData(0, 10)]
        [InlineData(double.NaN, 10)]
        [InlineData(-1, 6)]
        [InlineData(12.5, 12.5)]
        [InlineData(99, 32)]
        public void Text_size_is_defaulted_or_clamped(double stored, double expected) => Assert.Equal(expected, DisplaySizes.NormalizeText(stored));

        [Fact]
        public void Icon_and_text_sizes_are_independent()
        {
            DisplaySizes.Configure(64, 0);
            Assert.Equal(64, DisplaySizes.IconSize);
            Assert.Equal(10, DisplaySizes.TextSize);
            DisplaySizes.Configure(0, 16);
            Assert.Equal(40, DisplaySizes.IconSize);
            Assert.Equal(16, DisplaySizes.TextSize);
            // a bigger icon makes the tile bigger without touching the text size, and the other way round
            Assert.True(DisplaySizes.TileHeight(64, 10) > DisplaySizes.TileHeight(40, 10));
            Assert.True(DisplaySizes.TileHeight(40, 16) > DisplaySizes.TileHeight(40, 10));
            Assert.True(DisplaySizes.TileWidth(64, 10) > DisplaySizes.TileWidth(40, 10));
            Assert.True(DisplaySizes.TileWidth(40, 24) > DisplaySizes.TileWidth(40, 10));
            Assert.Equal(DisplaySizes.TileHeight(40, 16) - DisplaySizes.TileHeight(40, 10), Math.Round(16 * 1.6) - Math.Round(10 * 1.6));
        }

        [Fact]
        public void A_file_without_the_options_loads_with_the_default_sizes_and_does_not_write_them()
        {
            var s = SettingsStore.Parse("{\"Left\":10,\"Top\":20,\"Groups\":[]}");
            Assert.Equal(0, s.IconSize);
            Assert.Equal(0, s.TextSize);
            DisplaySizes.Configure(s.IconSize, s.TextSize);
            Assert.Equal(40, DisplaySizes.IconSize);
            Assert.Equal(10, DisplaySizes.TextSize);
            var json = SettingsStore.ToJson(new AppSettings());
            Assert.DoesNotContain("IconSize", json);
            Assert.DoesNotContain("TextSize", json);
        }

        [Fact]
        public void The_options_round_trip_in_json_with_a_dot_decimal_whatever_the_culture()
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            CultureInfo.CurrentUICulture = new CultureInfo("fr-FR");
            var json = SettingsStore.ToJson(new AppSettings { IconSize = 56, TextSize = 12.5 });
            Assert.Matches("\"IconSize\"\\s*:\\s*56[,\\s}]", json);
            Assert.Matches("\"TextSize\"\\s*:\\s*12\\.5[,\\s}]", json);
            Assert.DoesNotContain("12,5", json);
            var back = SettingsStore.Parse(json);
            Assert.Equal(56, back.IconSize);
            Assert.Equal(12.5, back.TextSize);
            // a hand-written file
            var hand = SettingsStore.Parse("{\"Groups\":[],\"IconSize\":64,\"TextSize\":9.5}");
            Assert.Equal(64, hand.IconSize);
            Assert.Equal(9.5, hand.TextSize);
        }

        [Fact]
        public void Layout_is_bound_to_the_sizes_and_the_old_constants_are_gone()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            Assert.Contains("Height=\"{Binding TileHeight}\"", x);
            Assert.Contains("Width=\"{Binding IconSize}\" Height=\"{Binding IconSize}\"", x);
            Assert.Contains("FontSize=\"{Binding TextSize}\"", x);
            Assert.Contains("Width=\"{Binding LabelWidth}\"", x);
            Assert.Contains("FontSize=\"{Binding MissingMarkSize}\"", x);
            Assert.DoesNotContain("Height=\"68\"", x);
            Assert.DoesNotContain("Width=\"72\" Margin=\"0,3,0,0\"", x);
            var item = Src("ScnLauncher", "ViewModels", "AppItemViewModel.cs");
            Assert.DoesNotContain("IsGap ? 10 : 76", item);
            var vm = Src("ScnLauncher", "ViewModels", "ShellViewModel.cs");
            Assert.Contains("DisplaySizes.Configure(s.IconSize, s.TextSize)", vm);
            // Persist must not drop the options
            var app = Src("ScnLauncher", "App.xaml.cs");
            Assert.Contains("IconSize = _settings.IconSize", app);
            Assert.Contains("TextSize = _settings.TextSize", app);
        }

        [Fact]
        public void Manifest_declares_PerMonitorV2_and_the_project_uses_it()
        {
            var m = XDocument.Parse(Src("ScnLauncher", "app.manifest"));
            var text = m.ToString();
            Assert.Contains("PerMonitorV2", text);
            Assert.Contains("true/pm", text);
            Assert.Contains("http://schemas.microsoft.com/SMI/2016/WindowsSettings", text);
            Assert.Contains("<ApplicationManifest>app.manifest</ApplicationManifest>", Src("ScnLauncher", "ScnLauncher.csproj"));
        }

        // ---------- BL-020: Start with Windows ----------

        string Startup => Path.Combine(_dir, "Startup");
        string Cfg(string name) => Path.Combine(_dir, "configs", name);
        string DefaultCfg => Path.Combine(_dir, "AppData", "ScnLauncher", "settings.json");

        // Plain files stand in for shortcuts: the reader returns what the test registered for each file that exists.
        readonly Dictionary<string, (string Args, string Target)> _fake = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);

        IEnumerable<StartupShortcutInfo> Read(string folder) =>
            Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*.lnk").Select(f => _fake.TryGetValue(f, out var v) ? new StartupShortcutInfo(f, v.Args, v.Target) : new StartupShortcutInfo(f, "", ""))
                : Enumerable.Empty<StartupShortcutInfo>();

        void Create(string lnk, string config) { File.WriteAllText(lnk, "fake"); _fake[lnk] = (ExportRules.LaunchArguments(config), @"C:\Program Files\ScnLauncher\ScnLauncher.exe"); }

        StartupPlan Tick(string config, bool wanted) =>
            StartupToggle.Apply(config, DefaultCfg, wanted, Startup, Read, lnk => Create(lnk, config));

        bool Mirror(string config) => StartupToggle.IsEnabled(config, DefaultCfg, Read(Startup));

        [Fact]
        public void Test_startup_folder_is_never_the_real_one()
        {
            var real = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            Assert.False(string.Equals(Path.GetFullPath(Startup), Path.GetFullPath(real), StringComparison.OrdinalIgnoreCase));
            Assert.StartsWith(Path.GetTempPath(), Startup, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Ticking_creates_one_shortcut_with_the_config_command_line_and_the_box_mirrors_it()
        {
            var c = Cfg("Work.json");
            Directory.CreateDirectory(Path.GetDirectoryName(c)!);
            File.WriteAllText(c, "{}");
            Assert.False(Mirror(c));
            var plan = Tick(c, true);
            Assert.Equal(StartupAction.Create, plan.Action);
            var lnk = Path.Combine(Startup, "Work.lnk");
            Assert.Equal(lnk, plan.Path);
            Assert.True(File.Exists(lnk));
            Assert.Equal("--config \"" + c + "\"", _fake[lnk].Args);
            Assert.True(Mirror(c));
            Assert.Single(Directory.GetFiles(Startup));
        }

        [Fact]
        public void Ticking_again_changes_nothing()
        {
            var c = Cfg("Work.json");
            Tick(c, true);
            var plan = Tick(c, true);
            Assert.Equal(StartupAction.None, plan.Action);
            Assert.Single(Directory.GetFiles(Startup));
        }

        [Fact]
        public void Unticking_removes_only_that_shortcut_and_keeps_the_config_and_other_shortcuts()
        {
            var a = Cfg("A.json"); var b = Cfg("B.json");
            Directory.CreateDirectory(Path.GetDirectoryName(a)!);
            File.WriteAllText(a, "{\"Groups\":[]}"); File.WriteAllText(b, "{\"Groups\":[]}");
            Tick(a, true); Tick(b, true);
            Directory.CreateDirectory(Startup);
            var foreign = Path.Combine(Startup, "Other program.lnk");
            File.WriteAllText(foreign, "x");
            var note = Path.Combine(Startup, "readme.txt");
            File.WriteAllText(note, "x");

            var plan = Tick(a, false);
            Assert.Equal(StartupAction.Remove, plan.Action);
            Assert.False(File.Exists(Path.Combine(Startup, "A.lnk")));
            Assert.True(File.Exists(Path.Combine(Startup, "B.lnk")));
            Assert.True(File.Exists(foreign));
            Assert.True(File.Exists(note));
            Assert.True(File.Exists(a)); // the configuration is kept
            Assert.Equal("{\"Groups\":[]}", File.ReadAllText(a));
            Assert.False(Mirror(a));
            Assert.True(Mirror(b));
        }

        [Fact]
        public void Unticking_with_no_shortcut_does_nothing()
        {
            var c = Cfg("Work.json");
            Assert.Equal(StartupAction.None, Tick(c, false).Action);
            Assert.False(Directory.Exists(Startup));
        }

        [Fact]
        public void The_box_follows_a_shortcut_removed_or_added_outside_the_program()
        {
            var c = Cfg("Work.json");
            Tick(c, true);
            Assert.True(Mirror(c));
            File.Delete(Path.Combine(Startup, "Work.lnk"));
            Assert.False(Mirror(c));
            File.WriteAllText(Path.Combine(Startup, "by hand.lnk"), "x");
            _fake[Path.Combine(Startup, "by hand.lnk")] = ("--lang fr --config \"" + c.ToUpperInvariant() + "\"", "");
            Assert.True(Mirror(c)); // any spelling of the same file, any shortcut name
        }

        [Fact]
        public void A_taken_name_gets_a_number_and_a_shortcut_of_another_config_is_not_a_match()
        {
            var a = Cfg("Work.json");
            Directory.CreateDirectory(Startup);
            var taken = Path.Combine(Startup, "Work.lnk");
            File.WriteAllText(taken, "x");
            _fake[taken] = (ExportRules.LaunchArguments(Cfg("Else.json")), "");
            Assert.False(Mirror(a));
            var plan = Tick(a, true);
            Assert.Equal(Path.Combine(Startup, "Work (2).lnk"), plan.Path);
            Assert.True(File.Exists(taken));
            Assert.True(Mirror(a));
            Tick(a, false);
            Assert.True(File.Exists(taken)); // the other config's shortcut survives
        }

        [Fact]
        public void Default_config_uses_the_name_ScnLauncher_and_finds_an_old_shortcut_without_config()
        {
            Assert.Equal("ScnLauncher", StartupToggle.ShortcutBaseName(DefaultCfg, DefaultCfg));
            Assert.Equal("Work", StartupToggle.ShortcutBaseName(Cfg("Work.json"), DefaultCfg));
            Directory.CreateDirectory(Startup);
            var old = Path.Combine(Startup, "My launcher.lnk");
            File.WriteAllText(old, "x");
            _fake[old] = ("", @"C:\Tools\ScnLauncher.exe");
            Assert.True(Mirror(DefaultCfg));
            Assert.False(Mirror(Cfg("Work.json"))); // an argument-less shortcut only stands for the default file
            Assert.Equal(StartupAction.Remove, Tick(DefaultCfg, false).Action);
            Assert.False(File.Exists(old));
            // a shortcut of another program with no arguments is not ours
            var other = Path.Combine(Startup, "Notepad.lnk");
            File.WriteAllText(other, "x");
            _fake[other] = ("", @"C:\Windows\notepad.exe");
            Assert.False(Mirror(DefaultCfg));
            var plan = Tick(DefaultCfg, true);
            Assert.Equal(Path.Combine(Startup, "ScnLauncher.lnk"), plan.Path);
            Assert.Equal("--config \"" + DefaultCfg + "\"", _fake[plan.Path!].Args);
        }

        [Fact]
        public void Unicode_and_spaces_in_the_config_path_work()
        {
            var c = Cfg("Café Ünï 日本語.json");
            Tick(c, true);
            Assert.True(Mirror(c));
            Assert.True(File.Exists(Path.Combine(Startup, "Café Ünï 日本語.lnk")));
        }

        [Fact]
        public void Remove_refuses_a_file_outside_the_startup_folder_and_an_unknown_startup_folder_is_an_error()
        {
            var victim = Path.Combine(_dir, "victim.lnk");
            File.WriteAllText(victim, "x");
            var c = Cfg("Work.json");
            IEnumerable<StartupShortcutInfo> evil(string _) => new[] { new StartupShortcutInfo(victim, ExportRules.LaunchArguments(c)) };
            Assert.Throws<IOException>(() => StartupToggle.Apply(c, DefaultCfg, false, Startup, evil, _ => { }));
            Assert.True(File.Exists(victim));
            Assert.Throws<IOException>(() => StartupToggle.Apply(c, DefaultCfg, true, "", Read, lnk => Create(lnk, c)));
        }

        [Fact]
        public void A_failing_writer_leaves_no_shortcut_and_the_box_stays_unticked()
        {
            var c = Cfg("Work.json");
            Assert.Throws<InvalidOperationException>(() => StartupToggle.Apply(c, DefaultCfg, true, Startup, Read, _ => throw new InvalidOperationException("boom")));
            Assert.False(Mirror(c));
        }

        [Fact]
        public void Export_dialog_plan_is_unchanged()
        {
            // the 3.7 export check box still uses StartupShortcutPlan (Replace in place, Remove, Create, None)
            var c = Cfg("Work.json");
            var plan = StartupShortcutPlan.Plan(c, true, "Work", Startup, new[] { new StartupShortcutInfo(Path.Combine(Startup, "x.lnk"), ExportRules.LaunchArguments(c), @"C:\a\ScnLauncher.exe") });
            Assert.Equal(StartupAction.Replace, plan.Action);
        }

        [Fact]
        public void Edit_mode_has_the_box_wired_to_the_disk_and_never_to_the_settings()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            Assert.Contains("x:Name=\"StartupCheck\"", x);
            Assert.Contains("Click=\"StartupCheck_Click\"", x);
            Assert.Contains("Resources.LabelStartWithWindows", x);
            Assert.DoesNotMatch("StartupCheck[^>]*IsChecked=\"\\{Binding", x);
            var cs = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            Assert.Contains("StartupToggle.Apply(", cs);
            Assert.Contains("StartupToggle.IsEnabled(", cs);
            Assert.Contains("RefreshStartupCheck();", cs);
            Assert.Contains("Activated +=", cs);
        }

        // ---------- BL-021: start another configuration ----------

        string WriteCfg(string folder, string name, bool valid = true)
        {
            Directory.CreateDirectory(folder);
            var p = Path.Combine(folder, name);
            File.WriteAllText(p, valid ? "{\n  \"Left\": 1,\n  \"Groups\": [\n  ]\n}" : "{ \"hello\": [1,2] }", new UTF8Encoding(false));
            return p;
        }

        [Fact]
        public void Catalog_lists_settings_files_without_the_running_one_sorted_by_name()
        {
            var folder = Path.Combine(_dir, "configs");
            var active = WriteCfg(folder, "Active.json");
            WriteCfg(folder, "zeta.json");
            WriteCfg(folder, "Alpha.json");
            WriteCfg(folder, "notes.json", valid: false);
            File.WriteAllText(Path.Combine(folder, "readme.txt"), "{\"Groups\":[]}");
            File.WriteAllText(Path.Combine(folder, "broken.json"), "{ not json");
            var legacy = Path.Combine(folder, "legacy.json");
            File.WriteAllText(legacy, "{\"Windows\":[]}");
            var found = ConfigCatalog.Find(new[] { folder }, active);
            Assert.Equal(new[] { "Alpha", "legacy", "zeta" }, found.Select(e => e.DisplayName));
            Assert.DoesNotContain(found, e => ExportRules.SameFile(e.Path, active));
            Assert.All(found, e => Assert.True(File.Exists(e.Path)));
        }

        [Fact]
        public void Catalog_ignores_the_active_file_whatever_its_spelling_and_missing_folders()
        {
            var folder = Path.Combine(_dir, "configs");
            var active = WriteCfg(folder, "Active.json");
            WriteCfg(folder, "b.json");
            var found = ConfigCatalog.Find(new[] { Path.Combine(_dir, "nope"), folder, folder.ToUpperInvariant() + "\\", null, "" }, active.ToUpperInvariant());
            Assert.Equal(new[] { "b" }, found.Select(e => e.DisplayName)); // listed once although the folder is given twice
        }

        [Fact]
        public void Catalog_adds_the_folder_when_two_files_share_a_name()
        {
            var own = Path.Combine(_dir, "own");
            var def = Path.Combine(_dir, "def");
            var active = WriteCfg(own, "Active.json");
            WriteCfg(own, "Same.json");
            WriteCfg(def, "Same.json");
            WriteCfg(def, "Only.json");
            var found = ConfigCatalog.Find(new[] { own, def }, active);
            Assert.Equal(3, found.Count);
            Assert.Equal("Only", found[0].DisplayName);
            Assert.Equal("Same (" + own + ")", found[1].DisplayName);
            Assert.Equal("Same (" + def + ")", found[2].DisplayName);
        }

        [Fact]
        public void Search_folders_are_the_own_folder_then_the_default_one_without_repeats()
        {
            var a = ConfigCatalog.SearchFolders(Cfg("x.json"), DefaultCfg);
            Assert.Equal(new[] { Path.GetDirectoryName(Cfg("x.json")), Path.GetDirectoryName(DefaultCfg) }, a);
            var b = ConfigCatalog.SearchFolders(DefaultCfg, DefaultCfg);
            Assert.Equal(new[] { Path.GetDirectoryName(DefaultCfg) }, b);
        }

        [Fact]
        public void Files_to_start_drop_missing_and_repeated_files_and_keep_the_order()
        {
            var folder = Path.Combine(_dir, "configs");
            var a = WriteCfg(folder, "a.json");
            var b = WriteCfg(folder, "b.json");
            var list = ConfigCatalog.FilesToStart(new[] { b, a, b.ToUpperInvariant(), Path.Combine(folder, "gone.json"), "", null! });
            Assert.Equal(new[] { b, a }, list);
            Assert.Empty(ConfigCatalog.FilesToStart(new string[0]));
        }

        [Fact]
        public void Start_command_line_is_the_config_option_with_a_quoted_path()
        {
            Assert.Equal("--config \"C:\\My configs\\a b.json\"", ExportRules.LaunchArguments(@"C:\My configs\a b.json"));
        }

        [Fact]
        public void Edit_bar_button_and_tray_menu_are_wired_and_the_folder_item_moved_to_the_tray()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            Assert.Contains("Click=\"StartOtherConfigs_Click\"", x);
            var cs = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            Assert.Contains("public void StartOtherConfigs()", cs);
            Assert.Contains("public void OpenConfigsFolder()", cs);
            Assert.Contains("ConfigCatalog.Find(", cs);
            Assert.Contains("ConfigCatalog.FilesToStart(", cs);
            Assert.Contains("ExportRules.LaunchArguments(file)", cs);
            var tray = Src("ScnLauncher", "Services", "TrayIcon.cs");
            Assert.Contains("Lang.TooltipOpenConfigsFolder", tray);
            Assert.Contains("_window.OpenConfigsFolder()", tray);
            Assert.Contains("Lang.TooltipStartOtherConfig", tray);
            Assert.Contains("_window.StartOtherConfigs()", tray);
            var dlg = Src("ScnLauncher", "Views", "StartConfigsDialog.cs");
            Assert.Contains("new CheckBox", dlg);
            Assert.DoesNotContain("IsChecked = true", dlg); // nothing is pre-checked
        }

        // ---------- strings, help, version ----------

        static readonly string[] NewKeys =
        {
            "TooltipStartOtherConfig", "LabelStartWithWindows", "TooltipStartWithWindows", "LabelStartConfigsPrompt",
            "ButtonStartConfigs", "MsgNoOtherConfigsFormat", "MsgStartConfigsFailedFormat", "MsgStartupToggleFailedFormat",
        };

        static readonly string[] Codes = { "", "fr", "de", "es", "it", "pt", "nl", "pl", "ja", "zh", "ru" };

        public static IEnumerable<object[]> AllCodes() => Codes.Select(c => new object[] { c });

        static Dictionary<string, string> Resx(string code)
        {
            var file = code.Length == 0 ? "Resources.resx" : "Resources." + code + ".resx";
            return XDocument.Load(Path.Combine(Root(), "ScnLauncher", "Properties", file)).Root!.Elements("data")
                .ToDictionary(d => (string)d.Attribute("name")!, d => ((string?)d.Element("value") ?? "").Replace("\r\n", "\n"));
        }

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void New_strings_exist_with_their_placeholders_in_every_language(string code)
        {
            var r = Resx(code);
            foreach (var k in NewKeys) { Assert.True(r.ContainsKey(k), code + " lacks " + k); Assert.False(string.IsNullOrWhiteSpace(r[k])); }
            Assert.Contains("{0}", r["MsgNoOtherConfigsFormat"]);
            Assert.Contains("{0}", r["MsgStartConfigsFailedFormat"]);
            Assert.Contains("{0}", r["MsgStartupToggleFailedFormat"]);
            Assert.Contains("{1}", r["MsgStartupToggleFailedFormat"]);
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgNoOtherConfigsFormat"], "a"));
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgStartConfigsFailedFormat"], "a"));
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgStartupToggleFailedFormat"], "a", "b"));
            // the Designer exposes every key
            var designer = Src("ScnLauncher", "Properties", "Resources.Designer.cs");
            foreach (var k in NewKeys) Assert.Contains("public static string " + k + " ", designer);
        }

        [Fact]
        public void English_and_French_texts_are_the_ones_of_the_spec_and_other_languages_are_translated()
        {
            var en = Resx("");
            Assert.Equal("Start another configuration", en["TooltipStartOtherConfig"]);
            Assert.Equal("Start with Windows", en["LabelStartWithWindows"]);
            var fr = Resx("fr");
            Assert.Equal("Démarrer une autre configuration", fr["TooltipStartOtherConfig"]);
            Assert.Equal("Démarrer avec Windows", fr["LabelStartWithWindows"]);
            foreach (var c in Codes.Where(c => c.Length > 0))
                Assert.NotEqual(en["TooltipStartOtherConfig"], Resx(c)["TooltipStartOtherConfig"]);
        }

        [Theory]
        [InlineData("en", "icon_size", "text_size", "Start with Windows", "Start another configuration")]
        [InlineData("fr", "icon_size", "text_size", "Démarrer avec Windows", "Démarrer une autre configuration")]
        public void Help_describes_the_three_changes_in_english_and_french_and_docs_is_a_copy(string code, string a, string b, string startup, string other)
        {
            foreach (var sub in new[] { Path.Combine("ScnLauncher", "Help"), "docs" })
            {
                var html = File.ReadAllText(Path.Combine(Root(), sub, "help." + code + ".html"), Encoding.UTF8);
                Assert.Contains("IconSize", html);
                Assert.Contains("TextSize", html);
                Assert.Contains(startup, html);
                Assert.Contains(other, html);
                Assert.DoesNotContain("data:image", html);
                Assert.Matches(new Regex("<footer>[^<]*2026-12-08"), html);
            }
        }

        [Fact]
        public void Changelog_history_and_readme_mention_3_8_0_0()
        {
            var changes = Src("CHANGES.md");
            Assert.Contains("## 3.8.0.0", changes);
            Assert.Contains("BL-019", changes);
            Assert.Contains("BL-020", changes);
            Assert.Contains("BL-021", changes);
            Assert.Contains("3.8.0.0", Src("Setup", "history.txt"));
        }
    }
}