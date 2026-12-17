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
    /// 3.7.0.0: <c>--config</c> path taken from shortcut arguments, the Startup-shortcut plan (Create / Replace /
    /// Remove / None), the settings-folder rule of the edit-bar button, the new strings in all 11 resx, the help
    /// footer, the version in both places and static checks of the XAML (the watermark and the opaque fill are
    /// otherwise manual). Temp folders only: the real Startup folder is never used.
    /// </summary>
    public sealed class StartupAndFolderTests : IDisposable
    {
        readonly string _dir;

        public StartupAndFolderTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-startup-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        string Startup => Path.Combine(_dir, "Startup");

        static StartupShortcutInfo Lnk(string path, string? args) => new StartupShortcutInfo(path, args);

        // ---- Argument parser ----

        [Theory]
        [InlineData("--config \"C:\\Users\\Me\\My Configs\\a.json\"", "C:\\Users\\Me\\My Configs\\a.json")]
        [InlineData("--config C:\\cfg\\a.json", "C:\\cfg\\a.json")]
        [InlineData("--config=C:\\cfg\\a.json", "C:\\cfg\\a.json")]
        [InlineData("--config=\"C:\\my cfg\\a.json\"", "C:\\my cfg\\a.json")]
        [InlineData("--config \"C:\\Ünï côdé\\日本語 ключ.json\"", "C:\\Ünï côdé\\日本語 ключ.json")]
        [InlineData("--lang fr --config \"D:\\x y\\z.json\"", "D:\\x y\\z.json")]
        [InlineData("--config \"D:\\x y\\z.json\" --lang fr", "D:\\x y\\z.json")]
        [InlineData("  --CONFIG   \"D:\\a.json\"  ", "D:\\a.json")]
        [InlineData("--config=\"D:\\a.json\" --config \"D:\\b.json\"", "D:\\a.json")]
        [InlineData("--config \"\\\\server\\share\\my cfg\\a.json\"", "\\\\server\\share\\my cfg\\a.json")]
        public void Config_path_is_read_from_shortcut_arguments(string args, string expected)
        {
            Assert.Equal(expected, ExportRules.ConfigPathFromArguments(args));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("--lang fr")]
        [InlineData("--config")]
        [InlineData("--config=")]
        [InlineData("--config \"\"")]
        [InlineData("--configuration x.json")]
        [InlineData("--configx=a.json")]
        [InlineData("C:\\a.json")]
        [InlineData("-config C:\\a.json")]
        public void Arguments_without_a_config_option_give_no_match(string? args)
        {
            Assert.Null(ExportRules.ConfigPathFromArguments(args));
        }

        [Theory]
        [InlineData("C:\\Users\\Me\\a.json")]
        [InlineData("C:\\Users\\Me\\My Configs\\Café (2).json")]
        [InlineData("D:\\données\\日本語.json")]
        public void Parser_reads_back_what_LaunchArguments_wrote(string path)
        {
            Assert.Equal(path, ExportRules.ConfigPathFromArguments(ExportRules.LaunchArguments(path)));
        }

        // ---- Plan ----

        [Fact]
        public void No_existing_shortcut_and_checked_creates_with_a_free_name()
        {
            var plan = StartupShortcutPlan.Plan(Path.Combine(_dir, "Work.json"), true, "Work", Startup, new StartupShortcutInfo[0]);
            Assert.Equal(StartupAction.Create, plan.Action);
            Assert.Equal(Path.Combine(Startup, "Work.lnk"), plan.Path);
        }

        [Fact]
        public void No_existing_shortcut_and_unchecked_does_nothing()
        {
            var other = Lnk(Path.Combine(Startup, "Other.lnk"), ExportRules.LaunchArguments(Path.Combine(_dir, "other.json")));
            var plan = StartupShortcutPlan.Plan(Path.Combine(_dir, "Work.json"), false, "Work", Startup, new[] { other });
            Assert.Equal(StartupAction.None, plan.Action);
            Assert.Null(plan.Path);
        }

        [Fact]
        public void Existing_shortcut_of_the_same_config_and_checked_replaces_it_in_place()
        {
            var json = Path.Combine(_dir, "Work.json");
            var mine = Lnk(Path.Combine(Startup, "My own name.lnk"), ExportRules.LaunchArguments(json));
            var plan = StartupShortcutPlan.Plan(json, true, "Work", Startup, new[] { mine });
            Assert.Equal(StartupAction.Replace, plan.Action);
            Assert.Equal(mine.Path, plan.Path); // not Work.lnk and not a second file
        }

        [Fact]
        public void Existing_shortcut_of_the_same_config_and_unchecked_removes_that_path_only()
        {
            var json = Path.Combine(_dir, "Work.json");
            var other = Lnk(Path.Combine(Startup, "Work.lnk"), ExportRules.LaunchArguments(Path.Combine(_dir, "another", "Work.json")));
            var mine = Lnk(Path.Combine(Startup, "Work (2).lnk"), ExportRules.LaunchArguments(json));
            var plan = StartupShortcutPlan.Plan(json, false, "Work", Startup, new[] { other, mine });
            Assert.Equal(StartupAction.Remove, plan.Action);
            Assert.Equal(mine.Path, plan.Path);
        }

        [Fact]
        public void A_different_config_that_owns_the_name_gives_name_2()
        {
            var other = Lnk(Path.Combine(Startup, "Work.lnk"), ExportRules.LaunchArguments(Path.Combine(_dir, "elsewhere", "Work.json")));
            var plan = StartupShortcutPlan.Plan(Path.Combine(_dir, "Work.json"), true, "Work", Startup, new[] { other });
            Assert.Equal(StartupAction.Create, plan.Action);
            Assert.Equal(Path.Combine(Startup, "Work (2).lnk"), plan.Path);
        }

        [Fact]
        public void Names_taken_by_listed_shortcuts_or_by_files_on_disk_are_skipped()
        {
            Directory.CreateDirectory(Startup);
            File.WriteAllBytes(Path.Combine(Startup, "Work (3).lnk"), new byte[0]); // unreadable / not listed: still taken
            var l1 = Lnk(Path.Combine(Startup, "WORK.lnk"), "--config \"" + Path.Combine(_dir, "x", "a.json") + "\""); // case-insensitive
            var l2 = Lnk(Path.Combine(Startup, "Work (2).lnk"), "");
            var plan = StartupShortcutPlan.Plan(Path.Combine(_dir, "Work.json"), true, "Work", Startup, new[] { l1, l2 });
            Assert.Equal(StartupAction.Create, plan.Action);
            Assert.Equal(Path.Combine(Startup, "Work (4).lnk"), plan.Path);
        }

        [Fact]
        public void Same_file_is_recognised_despite_a_different_spelling()
        {
            var json = Path.Combine(_dir, "Work.json");
            var spellings = new[]
            {
                json.ToUpperInvariant(),
                json.ToLowerInvariant(),
                json.Replace('\\', '/'),
                Path.Combine(_dir, "sub", "..", "Work.json"),
            };
            foreach (var s in spellings)
            {
                var existing = new[] { Lnk(Path.Combine(Startup, "w.lnk"), "--config \"" + s + "\"") };
                var plan = StartupShortcutPlan.Plan(json, false, "Work", Startup, existing);
                Assert.Equal(StartupAction.Remove, plan.Action);
                Assert.True(StartupShortcutPlan.IsStartupEnabled(json, existing));
            }
            var not = new[] { Lnk(Path.Combine(Startup, "w.lnk"), "--config \"" + Path.Combine(_dir, "Work2.json") + "\"") };
            Assert.False(StartupShortcutPlan.IsStartupEnabled(json, not));
        }

        [Fact]
        public void Identity_is_the_config_path_not_the_exe_path()
        {
            var json = Path.Combine(_dir, "Work.json");
            // Only the arguments are looked at: an exe that moved after an upgrade does not matter.
            var existing = new[]
            {
                Lnk(Path.Combine(Startup, "a.lnk"), "--lang de"),
                Lnk(Path.Combine(Startup, "b.lnk"), null),
                Lnk(Path.Combine(Startup, "c.lnk"), "--config \"" + json + "\" --lang fr"),
            };
            var found = StartupShortcutPlan.FindExisting(json, existing);
            Assert.NotNull(found);
            Assert.Equal(existing[2].Path, found!.Path);
        }

        [Fact]
        public void Pre_check_follows_the_existing_shortcut_only()
        {
            var json = Path.Combine(_dir, "Work.json");
            Assert.False(StartupShortcutPlan.IsStartupEnabled(json, null));
            Assert.False(StartupShortcutPlan.IsStartupEnabled(json, new StartupShortcutInfo[0]));
            Assert.True(StartupShortcutPlan.IsStartupEnabled(json, new[] { Lnk(Path.Combine(Startup, "x.lnk"), ExportRules.LaunchArguments(json)) }));
        }

        [Fact]
        public void Planning_never_writes_to_the_disk()
        {
            var json = Path.Combine(_dir, "Work.json");
            StartupShortcutPlan.Plan(json, true, "Work", Startup, new StartupShortcutInfo[0]);
            StartupShortcutPlan.Plan(json, false, "Work", Startup, new[] { Lnk(Path.Combine(Startup, "x.lnk"), ExportRules.LaunchArguments(json)) });
            Assert.False(Directory.Exists(Startup));
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
        }

        [Fact]
        public void Unicode_and_spaces_in_the_base_name_are_kept()
        {
            var plan = StartupShortcutPlan.Plan(Path.Combine(_dir, "Atelier été 日本.json"), true, "Atelier été 日本", Startup, null);
            Assert.Equal(Path.Combine(Startup, "Atelier été 日本.lnk"), plan.Path);
        }

        // ---- Settings folder of the edit-bar button ----

        [Fact]
        public void Config_folder_is_the_directory_of_the_settings_file()
        {
            var f = Path.Combine(_dir, "My configs", "settings.json");
            Assert.Equal(Path.Combine(_dir, "My configs"), ExportRules.ConfigFolder(f));
            Assert.Equal(Path.GetDirectoryName(SettingsStore.DefaultPath), ExportRules.ConfigFolder(SettingsStore.DefaultPath));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("bad\0name.json")]
        public void Config_folder_is_null_when_it_cannot_be_determined(string? path)
        {
            Assert.Null(ExportRules.ConfigFolder(path));
        }

        [Fact]
        public void Config_folder_does_not_create_anything()
        {
            var f = Path.Combine(_dir, "missing", "deeper", "a.json");
            Assert.Equal(Path.Combine(_dir, "missing", "deeper"), ExportRules.ConfigFolder(f));
            Assert.False(Directory.Exists(Path.Combine(_dir, "missing")));
        }

        // ---- Strings (11 resx) ----

        static readonly string[] Codes = { "", "de", "es", "fr", "it", "ja", "nl", "pl", "pt", "ru", "zh" };

        public static IEnumerable<object[]> AllCodes() => Codes.Select(c => new object[] { c });

        static string RepoDir(string sub)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", sub))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "ScnLauncher", sub);
        }

        static Dictionary<string, string> Resx(string code)
        {
            var file = Path.Combine(RepoDir("Properties"), code.Length == 0 ? "Resources.resx" : "Resources." + code + ".resx");
            return XDocument.Load(file).Root!.Elements("data")
                .ToDictionary(d => (string)d.Attribute("name")!, d => ((string?)d.Element("value") ?? "").Replace("\r\n", "\n"));
        }

        static readonly string[] NewKeys =
        {
            "CheckExportStartAtLogon", "TooltipOpenConfigsFolder", "MsgOpenConfigsFolderFailedFormat",
            "MsgExportDoneWithStartupFormat", "MsgExportDoneStartupRemovedFormat", "MsgStartupShortcutFailedFormat",
        };

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void New_keys_are_present_and_not_empty_in_every_language(string code)
        {
            var r = Resx(code);
            foreach (var k in NewKeys)
            {
                Assert.True(r.ContainsKey(k), code + " lacks " + k);
                Assert.False(string.IsNullOrWhiteSpace(r[k]), code + " has an empty " + k);
            }
            // placeholders
            Assert.Contains("{0}", r["MsgOpenConfigsFolderFailedFormat"]);
            foreach (var n in new[] { "{0}", "{1}", "{2}" }) Assert.Contains(n, r["MsgExportDoneWithStartupFormat"]);
            foreach (var n in new[] { "{0}", "{1}" }) Assert.Contains(n, r["MsgExportDoneStartupRemovedFormat"]);
            foreach (var n in new[] { "{0}", "{1}", "{2}", "{3}" }) Assert.Contains(n, r["MsgStartupShortcutFailedFormat"]);
            // the done messages keep the layout of MsgExportDoneFormat
            Assert.StartsWith(r["MsgExportDoneFormat"], r["MsgExportDoneStartupRemovedFormat"]);
            Assert.Equal(r["MsgExportDoneFormat"].Split('\n')[0], r["MsgExportDoneWithStartupFormat"].Split('\n')[0]);
            // every format string formats with the expected number of arguments
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgOpenConfigsFolderFailedFormat"], "x"));
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgExportDoneWithStartupFormat"], "a", "b", "c"));
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgExportDoneStartupRemovedFormat"], "a", "b"));
            Assert.NotNull(string.Format(CultureInfo.InvariantCulture, r["MsgStartupShortcutFailedFormat"], "a", "b", "c", "d"));
        }

        [Fact]
        public void English_and_French_strings_are_the_ones_of_the_spec()
        {
            var en = Resx("");
            Assert.Equal("Start this configuration when I sign in to Windows", en["CheckExportStartAtLogon"]);
            Assert.Equal("Open configurations folder", en["TooltipOpenConfigsFolder"]);
            Assert.Equal("The configurations folder could not be opened: {0}", en["MsgOpenConfigsFolderFailedFormat"]);
            Assert.Equal("Configuration exported:\n{0}\n\nShortcut:\n{1}\n\nStart when I sign in:\n{2}", en["MsgExportDoneWithStartupFormat"]);
            Assert.Equal("Configuration exported:\n{0}\n\nShortcut:\n{1}\n\nThe shortcut that started this configuration when you sign in to Windows has been removed.", en["MsgExportDoneStartupRemovedFormat"]);
            Assert.Equal("The configuration was exported to:\n{0}\n\nThe desktop shortcut was created:\n{1}\n\nbut the sign-in shortcut could not be created, updated or removed:\n{2}\n\n{3}", en["MsgStartupShortcutFailedFormat"]);
            var fr = Resx("fr");
            Assert.Equal("Démarrer cette configuration à l'ouverture de la session", fr["CheckExportStartAtLogon"]);
            Assert.Equal("Ouvrir le dossier des configurations", fr["TooltipOpenConfigsFolder"]);
            Assert.Equal("Le dossier des configurations n'a pas pu être ouvert : {0}", fr["MsgOpenConfigsFolderFailedFormat"]);
            Assert.Equal("Configuration exportée :\n{0}\n\nRaccourci :\n{1}\n\nRaccourci de démarrage :\n{2}", fr["MsgExportDoneWithStartupFormat"]);
            Assert.EndsWith("\n\nLe raccourci qui démarrait cette configuration à l'ouverture de la session a été supprimé.", fr["MsgExportDoneStartupRemovedFormat"]);
            Assert.StartsWith("La configuration a été exportée vers :\n{0}\n\nLe raccourci du Bureau a été créé :\n{1}\n\nmais le raccourci de démarrage n'a pas pu être créé, mis à jour ou supprimé :\n{2}\n\n{3}", fr["MsgStartupShortcutFailedFormat"]);
        }

        [Fact]
        public void Translations_differ_from_english_for_the_new_check_box_and_tooltip()
        {
            var en = Resx("");
            foreach (var c in Codes.Where(c => c.Length > 0))
            {
                var r = Resx(c);
                Assert.NotEqual(en["CheckExportStartAtLogon"], r["CheckExportStartAtLogon"]);
                Assert.NotEqual(en["TooltipOpenConfigsFolder"], r["TooltipOpenConfigsFolder"]);
            }
        }

        // ---- Help ----

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void Help_footer_date_is_the_release_date_and_the_pill_toggle_is_kept(string code)
        {
            var c = code.Length == 0 ? "en" : code;
            var html = File.ReadAllText(Path.Combine(RepoDir("Help"), "help." + c + ".html"), Encoding.UTF8);
            // 3.9: all eleven pages were updated on 2026-12-12.
            var date = "2026-12-(12|17)"; // 3.12: EN and FR updated on 2026-12-17
            Assert.Matches(new Regex("<footer>[^<]*" + date), html);
            Assert.Contains("prefers-color-scheme", html);
            Assert.Contains("localStorage", html);
        }

        // ---- Version ----

        [Fact]
        public void Version_is_3_10_1_0_in_Directory_Build_props_and_in_the_installer_script()
        {
            var root = Directory.GetParent(Path.GetDirectoryName(RepoDir("Help"))!)!.FullName;
            var props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"), Encoding.UTF8);
            Assert.Contains("<AssemblyVersion>" + TestVersion.Current + "</AssemblyVersion>", props);
            Assert.Contains("<FileVersion>" + TestVersion.Current + "</FileVersion>", props);
            Assert.Contains("<Version>" + TestVersion.Current + "</Version>", props);
            var iss = File.ReadAllText(Path.Combine(root, "Setup", "ScnLauncher_setup.iss"), Encoding.UTF8);
            Assert.Contains("#define MyAppExpectedVersion \"" + TestVersion.Current + "\"", iss);
        }

        // ---- XAML (placeholder and opaque fill are verified by eye; these only guard the source) ----

        static string Xaml() => File.ReadAllText(Path.Combine(RepoDir("Views"), "ShellWindow.xaml"), Encoding.UTF8);

        [Fact]
        public void Row_name_box_is_opaque_and_not_the_window_brush()
        {
            var x = Xaml();
            var m = Regex.Match(x, "<TextBox x:Name=\"RowNameBox\"[^>]*?Background=\"(#[0-9A-Fa-f]+)\"", RegexOptions.Singleline);
            Assert.True(m.Success);
            Assert.Equal("#FF202020", m.Groups[1].Value.ToUpperInvariant());
            Assert.DoesNotContain("#66000000", x);
        }

        [Fact]
        public void Placeholder_follows_keyboard_focus_and_the_box_own_text_with_an_explicit_source_trigger()
        {
            var x = Xaml();
            Assert.Contains("Text=\"{Binding Name, UpdateSourceTrigger=Explicit}\"", x);
            Assert.DoesNotContain("PlaceholderVisibility", x);
            Assert.Contains("{Binding IsKeyboardFocused, ElementName=RowNameBox}", x);
            Assert.Contains("{Binding Text.Length, ElementName=RowNameBox}", x);
        }

        [Fact]
        public void Edit_bar_has_the_start_another_configuration_button_between_Add_row_and_Help_and_no_gear()
        {
            // 3.8 (BL-021): the folder button (E8B7) was replaced by the start-another-configuration button (E8A7).
            var x = Xaml();
            var add = x.IndexOf("Content=\"&#xE710;\"", StringComparison.Ordinal);
            var other = x.IndexOf("Content=\"&#xE8A7;\"", StringComparison.Ordinal);
            var help = x.IndexOf("Content=\"&#xE897;\"", StringComparison.Ordinal);
            Assert.True(add > 0 && other > add && help > other);
            Assert.Contains("TooltipStartOtherConfig", x);
            Assert.DoesNotContain("&#xE8B7;", x);
            Assert.DoesNotContain("OpenConfigsFolder_Click", x);
            Assert.DoesNotContain("&#xE713;", x);
        }
    }
}
