using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using ScnLauncher.Cli;
using ScnLauncher.Models;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.6.0.0: bundled icons and the <c>WindowIcon</c> setting, AppUserModelIDs, Export config rules,
    /// icon-name strings and the help light/dark switch. Temp folders only (%TEMP%\ScnLauncher-icon-tests\{guid}).
    /// </summary>
    public sealed class IconAndExportTests : IDisposable
    {
        readonly string _dir;
        readonly string _exeDir;

        public IconAndExportTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-icon-tests", Guid.NewGuid().ToString("N"));
            _exeDir = Path.Combine(_dir, "app");
            Directory.CreateDirectory(Path.Combine(_exeDir, WindowIcons.FolderName));
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        static string RepoDir()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Icons"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        string Icon(string relative, int bytes = 64)
        {
            var p = Path.Combine(_exeDir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllBytes(p, new byte[bytes]);
            return p;
        }

        // ---- WindowIcons.Resolve ----

        [Fact]
        public void Resolve_finds_bundled_names_relative_and_local_paths()
        {
            var blue = Icon(@"Icons\Cactus_Blue.ico");
            Assert.Equal(blue, WindowIcons.Resolve("Cactus_Blue.ico", _exeDir));
            Assert.Equal(blue, WindowIcons.Resolve("  \"Cactus_Blue.ico\"  ", _exeDir));
            Assert.Equal(blue, WindowIcons.Resolve("cactus_blue.ICO", _exeDir), StringComparer.OrdinalIgnoreCase);
            Assert.Equal(blue, WindowIcons.Resolve(@"Icons\Cactus_Blue.ico", _exeDir));
            Assert.Equal(blue, WindowIcons.Resolve("Icons/Cactus_Blue.ico", _exeDir));
            var own = Icon(@"mine\Own.ico");
            Assert.Equal(own, WindowIcons.Resolve(@"mine\Own.ico", _exeDir));
            Assert.Equal(own, WindowIcons.Resolve(own, _exeDir)); // rooted local drive path, used as is
        }

        [Fact]
        public void Resolve_ignores_bad_values_and_never_throws()
        {
            Icon(@"Icons\Cactus_Blue.ico");
            Icon(@"Icons\picture.png");
            Icon(@"Icons\Huge.ico", (int)WindowIcons.MaxBytes + 1);
            Icon(@"Icons\Empty.ico", 0);
            var bad = new[]
            {
                null, "", "   ", "\"\"", "Missing.ico", "picture.png", "Huge.ico", "Empty.ico",
                @"\\server\share\Cactus_Blue.ico", @"\\?\C:\Icons\Cactus_Blue.ico", @"\\.\C:\x.ico", "//server/share/x.ico",
                "http://example.com/x.ico", "https://example.com/x.ico", "file:///C:/x.ico",
                "a<b.ico", "a|b.ico", "a*.ico", "C:x.ico", @"\Icons\Cactus_Blue.ico", ".", "..", "Cactus_Blue.ico\0",
            };
            foreach (var v in bad) Assert.Null(WindowIcons.Resolve(v, _exeDir));
            Assert.Null(WindowIcons.Resolve("Cactus_Blue.ico", ""));
            Assert.Null(WindowIcons.Resolve("Cactus_Blue.ico", "\0bad"));
        }

        [Fact]
        public void Available_lists_existing_bundled_icons_in_order_and_always_Standard_first()
        {
            Icon(@"Icons\Cactus_Teal.ico");
            Icon(@"Icons\Cactus_Blue.ico");
            Icon(@"Icons\NotBundled.ico");
            var list = WindowIcons.Available(_exeDir);
            Assert.Equal(new[] { WindowIcons.StandardFile, "Cactus_Blue.ico", "Cactus_Teal.ico" }, list.Select(e => e.File));
            Assert.True(list[0].IsStandard);
            Assert.Null(list[0].Path); // missing Standard: the exe icon stands in
            Assert.Equal(Path.Combine(_exeDir, @"Icons\Cactus_Blue.ico"), list[1].Path);
            Assert.Equal("IconNameBlue", list[1].NameKey);

            foreach (var kv in WindowIcons.Table) Icon(@"Icons\" + kv.Key);
            list = WindowIcons.Available(_exeDir);
            Assert.Equal(WindowIcons.Table.Select(kv => kv.Key), list.Select(e => e.File));
            Assert.All(list, e => Assert.NotNull(e.Path));
        }

        [Fact]
        public void Settings_value_shortcut_location_and_picker_default()
        {
            // 3.6.0.1: Standard is stored like the other icons.
            Assert.Equal("Cactus_Standard.ico", WindowIcons.ToSettingsValue(null));
            Assert.Equal("Cactus_Standard.ico", WindowIcons.ToSettingsValue(WindowIcons.StandardFile));
            Assert.Equal("Cactus_Standard.ico", WindowIcons.ToSettingsValue(" cactus_standard.ICO "));
            Assert.Equal("Cactus_Gold.ico", WindowIcons.ToSettingsValue("Cactus_Gold.ico"));
            Assert.Equal("Cactus_Gold.ico", WindowIcons.ToSettingsValue("CACTUS_GOLD.ICO"));

            Assert.Equal(@"C:\App\ScnLauncher.exe,0", WindowIcons.ShortcutIconLocation(@"C:\App\ScnLauncher.exe", null));
            Assert.Equal(@"C:\App\Icons\Cactus_Red.ico,0", WindowIcons.ShortcutIconLocation(@"C:\App\ScnLauncher.exe", @"C:\App\Icons\Cactus_Red.ico"));

            var red = Icon(@"Icons\Cactus_Red.ico");
            var own = Icon(@"mine\Own.ico");
            Assert.Equal("Cactus_Red.ico", WindowIcons.BundledFileFor(red, _exeDir));
            Assert.Equal(WindowIcons.StandardFile, WindowIcons.BundledFileFor(own, _exeDir));
            Assert.Equal(WindowIcons.StandardFile, WindowIcons.BundledFileFor(null, _exeDir));
        }

        [Fact]
        public void Standard_is_stored_and_resolves_to_its_bundled_file_with_exe_icon_fallback()
        {
            // 3.6.0.1 (D150): picking Standard writes "Cactus_Standard.ico" and uses Icons\Cactus_Standard.ico.
            var value = WindowIcons.ToSettingsValue(WindowIcons.StandardFile);
            var s = SettingsStore.NewFile();
            s.WindowIcon = value;
            var json = SettingsStore.ToJson(s);
            Assert.Contains("\"WindowIcon\":\"Cactus_Standard.ico\"", json.Replace(" ", ""));
            var loaded = SettingsStore.Parse(json).WindowIcon;

            Assert.Null(WindowIcons.Resolve(loaded, _exeDir)); // file missing: exe icon
            var std = Icon(@"Icons\Cactus_Standard.ico");
            var resolved = WindowIcons.Resolve(loaded, _exeDir);
            Assert.Equal(std, resolved);
            Assert.Equal(std + ",0", WindowIcons.ShortcutIconLocation(@"C:\App\ScnLauncher.exe", resolved));
            Assert.Equal(WindowIcons.StandardFile, WindowIcons.BundledFileFor(resolved, _exeDir)); // picker default

            // Older configs: no / empty WindowIcon = embedded exe icon, picker defaults to Standard.
            foreach (var old in new string?[] { null, "", "  " })
            {
                Assert.Null(WindowIcons.Resolve(old, _exeDir));
                Assert.Equal(WindowIcons.StandardFile, WindowIcons.BundledFileFor(WindowIcons.Resolve(old, _exeDir), _exeDir));
                Assert.Equal(@"C:\App\ScnLauncher.exe,0", WindowIcons.ShortcutIconLocation(@"C:\App\ScnLauncher.exe", WindowIcons.Resolve(old, _exeDir)));
            }
        }

        // ---- AppUserModelIds ----

        [Fact]
        public void App_ids_default_and_per_config()
        {
            var def = Path.Combine(_dir, "AppData", "settings.json");
            Assert.Equal("StephaneCROCHON.ScnLauncher", AppUserModelIds.Default);
            Assert.Equal(AppUserModelIds.Default, AppUserModelIds.For(null, def));
            Assert.Equal(AppUserModelIds.Default, AppUserModelIds.For("  ", def));
            Assert.Equal(AppUserModelIds.Default, AppUserModelIds.For(def.ToUpperInvariant(), def));

            var id = AppUserModelIds.For(@"C:\Temp\Launchers\Work.json", def);
            Assert.Equal("StephaneCROCHON.ScnLauncher.config.60a4d5b03d2c84fd3a04978259c30765", id); // SHA-256 of "C:\TEMP\LAUNCHERS\WORK.JSON"
            Assert.Equal(id, AppUserModelIds.For(@"c:\temp\launchers\WORK.JSON", def));
            Assert.Equal(id, AppUserModelIds.For(@"C:\Temp\Launchers\..\Launchers\Work.json", def));
            Assert.NotEqual(id, AppUserModelIds.For(@"C:\Temp\Launchers\Home.json", def));
            Assert.True(id.Length <= 128);
            Assert.Matches("^StephaneCROCHON\\.ScnLauncher\\.config\\.[0-9a-f]{32}$", id);
        }

        [Fact]
        public void App_id_path_normalization_and_relaunch_strings()
        {
            Assert.Equal(@"C:\", AppUserModelIds.Normalize(@"c:\"));
            Assert.Equal(@"C:\TEMP\X", AppUserModelIds.Normalize(@"c:\Temp\x\"));
            Assert.Equal("\"C:\\App\\ScnLauncher.exe\" --config \"C:\\L\\Work.json\"", AppUserModelIds.RelaunchCommand(@"C:\App\ScnLauncher.exe", @"C:\L\Work.json"));
            Assert.Equal("ScnLauncher \u2014 Work", AppUserModelIds.RelaunchDisplayName(@"C:\L\Work.json"));
        }

        // ---- Export rules ----

        [Fact]
        public void Remove_visible_rows_only_when_some_row_is_hidden()
        {
            Assert.False(ExportRules.CanRemoveVisibleRows(new bool[0]));
            Assert.False(ExportRules.CanRemoveVisibleRows(new[] { true }));
            Assert.False(ExportRules.CanRemoveVisibleRows(new[] { true, true, true }));
            Assert.True(ExportRules.CanRemoveVisibleRows(new[] { true, false }));
            Assert.True(ExportRules.CanRemoveVisibleRows(new[] { false }));
            Assert.False(ExportRules.CanRemoveVisibleRows(null!));
        }

        [Fact]
        public void Typed_export_paths_are_normalized_or_refused()
        {
            foreach (var bad in new[] { null, "", "   ", "\"\"", @"C:\x\", "C:/x/", "a<b.json", "a|b", "a*.json", @"C:\x\...", "\0" })
                Assert.False(ExportRules.TryNormalizePath(bad, out _));
            Assert.True(ExportRules.TryNormalizePath(@" C:\L\Work ", out var p1));
            Assert.Equal(@"C:\L\Work.json", p1);
            Assert.True(ExportRules.TryNormalizePath("\"C:\\L\\Work.json\"", out var p2));
            Assert.Equal(@"C:\L\Work.json", p2);
            Assert.True(ExportRules.TryNormalizePath(@"C:\L\Work.txt", out var p3));
            Assert.Equal(@"C:\L\Work.txt", p3);
            Assert.True(ExportRules.TryNormalizePath("Work", out var p4));
            Assert.Equal(Path.GetFullPath("Work.json"), p4);
        }

        [Fact]
        public void Proposed_export_file_is_free_and_same_file_is_case_insensitive()
        {
            Assert.Equal(Path.Combine(_dir, "settings.json"), ExportRules.FreeFilePath(_dir, "settings.json"));
            File.WriteAllText(Path.Combine(_dir, "settings.json"), "{}");
            File.WriteAllText(Path.Combine(_dir, "settings (2).json"), "{}");
            Assert.Equal(Path.Combine(_dir, "settings (3).json"), ExportRules.FreeFilePath(_dir, "settings.json"));
            Assert.True(ExportRules.SameFile(@"C:\L\Work.json", @"c:\l\WORK.JSON"));
            Assert.True(ExportRules.SameFile(@"C:\L\.\Work.json", @"C:\L\Work.json"));
            Assert.False(ExportRules.SameFile(@"C:\L\Work.json", @"C:\L\Home.json"));
            Assert.False(ExportRules.SameFile(null, @"C:\L\Work.json"));
            Assert.False(ExportRules.SameFile("a<b", "a<b"));
        }

        // ---- WindowIcon in the JSON ----

        [Fact]
        public void WindowIcon_round_trips_and_is_omitted_when_Standard()
        {
            var s = SettingsStore.NewFile();
            s.Groups.Add(new GroupDto { Name = "Tools", Apps = new List<AppDto> { new AppDto { Name = "calc", Path = @"C:\calc.exe" } } });
            var json = SettingsStore.ToJson(s);
            Assert.DoesNotContain("WindowIcon", json);
            Assert.Null(SettingsStore.Parse(json).WindowIcon);

            s.WindowIcon = "Cactus_Purple.ico";
            json = SettingsStore.ToJson(s);
            Assert.Contains("\"WindowIcon\":\"Cactus_Purple.ico\"", json.Replace(" ", ""));
            Assert.Equal("Cactus_Purple.ico", SettingsStore.Parse(json).WindowIcon);
            // The taskbar identity is derived from the file path, never stored.
            Assert.DoesNotContain("AppUserModel", json);
            Assert.DoesNotContain("StephaneCROCHON", json);
        }

        [Fact]
        public void Older_files_without_WindowIcon_still_load()
        {
            const string old = @"{ ""Left"": 10, ""Top"": 10, ""Groups"": [ { ""Name"": ""A"", ""Apps"": [ { ""Name"": ""n"", ""Path"": ""C:\\n.exe"" } ] } ], ""LaunchOnSingleClick"": true }";
            var s = SettingsStore.Parse(old);
            Assert.Null(s.WindowIcon);
            Assert.True(s.LaunchOnSingleClick);
            Assert.Single(s.Groups);
            Assert.Equal("Cactus_Red.ico", SettingsStore.Parse(@"{ ""WindowIcon"": ""Cactus_Red.ico"", ""Groups"": [] }").WindowIcon);
        }

        [Fact]
        public void Cli_edit_keeps_WindowIcon()
        {
            var cfg = Path.Combine(_dir, "test.json");
            File.WriteAllText(cfg, @"{ ""Groups"": [ { ""Name"": ""Tools"", ""Apps"": [ { ""Name"": ""n"", ""Path"": ""C:\\W\\notes.txt"" } ] } ], ""WindowIcon"": ""Cactus_Teal.ico"" }", new UTF8Encoding(false));
            var app = new CliApp(new StringWriter(), new StringWriter())
            {
                DefaultConfigPath = Path.Combine(_dir, "default-settings.json"),
                Starter = (path, kind) => null,
                GuiRunning = () => false,
            };
            Assert.Equal(0, app.Run(new[] { "--config", cfg, "add-app", "--row", "Tools", "--path", @"C:\nowhere\calc.exe" }));
            var s = SettingsStore.Parse(File.ReadAllText(cfg));
            Assert.Equal(2, s.Groups[0].Apps.Count);
            Assert.Equal("Cactus_Teal.ico", s.WindowIcon);
            Assert.False(File.Exists(Path.Combine(_dir, "default-settings.json")));
        }

        // ---- Shipped files ----

        [Fact]
        public void Icons_folder_holds_exactly_the_10_bundled_multi_size_icons()
        {
            var dir = Path.Combine(RepoDir(), "ScnLauncher", "Icons");
            var files = Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(WindowIcons.Table.Select(kv => kv.Key).OrderBy(n => n, StringComparer.Ordinal), files);
            var expected = new[] { 16, 24, 32, 48, 64, 128, 256 };
            foreach (var f in files)
            {
                var b = File.ReadAllBytes(Path.Combine(dir, f!));
                Assert.True(b.Length <= WindowIcons.MaxBytes, f);
                Assert.Equal(0, BitConverter.ToUInt16(b, 0));
                Assert.Equal(1, BitConverter.ToUInt16(b, 2)); // icon, not cursor
                int count = BitConverter.ToUInt16(b, 4);
                var sizes = new List<int>();
                for (int i = 0; i < count; i++)
                {
                    int e = 6 + 16 * i;
                    int w = b[e] == 0 ? 256 : b[e], h = b[e + 1] == 0 ? 256 : b[e + 1];
                    Assert.Equal(w, h);
                    var len = BitConverter.ToUInt32(b, e + 8);
                    var off = BitConverter.ToUInt32(b, e + 12);
                    Assert.True(len > 0 && off >= 6 + 16 * count && off + len <= b.Length, f + " frame " + w);
                    sizes.Add(w);
                }
                Assert.Equal(expected, sizes.OrderBy(x => x));
            }
        }

        static readonly Dictionary<string, string[]> IconNames = new Dictionary<string, string[]>
        {
            [""] = new[] { "Standard", "Blue", "Teal", "Purple", "Red", "Orange", "Gold", "Pink", "Brown", "Slate" },
            ["fr"] = new[] { "Standard", "Bleu", "Turquoise", "Violet", "Rouge", "Orange", "Or", "Rose", "Marron", "Ardoise" },
        };

        [Fact]
        public void Icon_name_strings_match_the_icon_table()
        {
            var props = Path.Combine(RepoDir(), "ScnLauncher", "Properties");
            foreach (var kv in IconNames)
            {
                var file = Path.Combine(props, kv.Key.Length == 0 ? "Resources.resx" : "Resources." + kv.Key + ".resx");
                var data = XDocument.Load(file).Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value"));
                for (int i = 0; i < WindowIcons.Table.Count; i++)
                    Assert.Equal(kv.Value[i], data[WindowIcons.Table[i].Value]);
            }
            Assert.Equal(10, WindowIcons.Table.Count);
            Assert.Equal(WindowIcons.Table.Count, WindowIcons.Table.Select(kv => kv.Value).Distinct().Count());
            Assert.All(WindowIcons.Table, kv => Assert.Equal("IconName" + kv.Key.Substring(7, kv.Key.Length - 11), kv.Value));
        }

        [Theory]
        [InlineData("en")] [InlineData("fr")] [InlineData("de")] [InlineData("es")] [InlineData("it")] [InlineData("pt")]
        [InlineData("nl")] [InlineData("pl")] [InlineData("ja")] [InlineData("zh")] [InlineData("ru")]
        public void Help_page_has_the_light_dark_switch(string code)
        {
            var html = File.ReadAllText(Path.Combine(RepoDir(), "ScnLauncher", "Help", "help." + code + ".html"), Encoding.UTF8);
            Assert.Matches("<label class=\"theme-toggle\" title=\"[^\"]+\"><input type=\"checkbox\" id=\"theme-switch\" role=\"switch\" aria-label=\"[^\"]+\">", html);
            Assert.Contains("try { saved = window.localStorage.getItem(key); } catch (e)", html);
            Assert.Contains("try { window.localStorage.setItem(", html);
            Assert.Contains("body:not(.light)", html);
            Assert.Contains("@media print", html);
            Assert.Contains("<footer>", html);
            Assert.True(html.IndexOf("theme-toggle\" title", StringComparison.Ordinal) < html.IndexOf("</div>", StringComparison.Ordinal), "switch inside .help-title");
        }
    }
}
