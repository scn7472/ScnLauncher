using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using ScnLauncher.Cli;
using ScnLauncher.Models;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// ScnLauncher.Cli on a private temp config (%TEMP%\ScnLauncher-cli-tests\{guid}). The real settings.json is never
    /// read or written (the default path is redirected) and launch uses a fake starter.
    /// </summary>
    public sealed class CliTests : IDisposable
    {
        readonly string _dir;
        readonly string _cfg;
        readonly StringWriter _out = new StringWriter();
        readonly StringWriter _err = new StringWriter();
        string? _started;

        // A 3.1.0.2-style file: no row ids, a set, Kind only on the folder.
        const string Legacy3102 = @"{
  ""Left"": 80, ""Top"": 80, ""LeftRatio"": 0.1, ""TopRatio"": 0.2,
  ""Groups"": [
    { ""Name"": ""CAD"", ""Apps"": [ { ""Name"": ""Esprit"", ""Path"": ""C:\\E\\esprit.exe"" }, { ""Name"": ""Docs"", ""Path"": ""C:\\Docs"", ""Kind"": ""Folder"" } ] },
    { ""Name"": ""Tools"", ""Apps"": [ { ""Name"": ""Notes"", ""Path"": ""C:\\W\\notes.txt"" } ] },
    { ""Name"": ""Empty"", ""Apps"": [ ] }
  ],
  ""ScreenWidth"": 1920, ""ScreenHeight"": 1080,
  ""Profiles"": [ { ""Name"": ""Stream"", ""HiddenRowIds"": [ ] } ],
  ""ActiveProfile"": ""Stream""
}";

        public CliTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-cli-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _cfg = Path.Combine(_dir, "test.json");
            File.WriteAllText(_cfg, Legacy3102, new UTF8Encoding(false));
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        CliApp App() => new CliApp(_out, _err)
        {
            DefaultConfigPath = Path.Combine(_dir, "default-settings.json"),
            Starter = (path, kind) => { _started = path + "|" + kind; return null; },
            GuiRunning = () => false,
        };

        int Run(params string[] args) => App().Run(new[] { "--config", _cfg }.Concat(args).ToArray());

        static XElement Json(string text)
        {
            using (var r = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(text), XmlDictionaryReaderQuotas.Max))
                return XElement.Load(r);
        }

        string Out() { var s = _out.ToString(); _out.GetStringBuilder().Clear(); return s; }

        AppSettings File_() => SettingsStore.Parse(File.ReadAllText(_cfg));

        [Fact]
        public void Lists_a_3102_file_with_rows_apps_and_sets()
        {
            Assert.Equal(0, Run("list", "--json"));
            var j = Json(Out());
            Assert.Equal("1", j.Element("schemaVersion")!.Value);
            Assert.Equal("Stream", j.Element("activeSet")!.Value);
            var rows = j.Element("rows")!.Elements().ToList();
            Assert.Equal(3, rows.Count);
            Assert.Equal("CAD", rows[0].Element("name")!.Value);
            Assert.Equal("Folder", rows[0].Element("apps")!.Elements().ElementAt(1).Element("kind")!.Value);
            Assert.Equal("true", rows[0].Element("visible")!.Value);
            var sets = j.Element("sets")!.Elements().ToList();
            Assert.Equal("All", sets[0].Element("name")!.Value);
            Assert.Equal("true", sets[1].Element("active")!.Value);
            Assert.Equal(Legacy3102, File.ReadAllText(_cfg)); // list never writes
        }

        [Fact]
        public void Json_is_identical_under_french_and_english_culture()
        {
            new SettingsStore(_cfg).WriteAtomic(File_()); // a 3.1 file gets new row ids on every load: save them once
            string Once(string c)
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(c);
                Assert.Equal(0, Run("list", "--json"));
                return Out();
            }
            var fr = Once("fr-FR");
            var en = Once("en-US");
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(fr, en);
        }

        [Fact]
        public void Add_app_writes_atomically_and_keeps_one_bak()
        {
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\nowhere\calc.exe", "--index", "0", "--json"));
            var j = Json(Out());
            Assert.Equal("true", j.Element("changed")!.Value);
            Assert.Equal("calc", j.Element("app")!.Element("name")!.Value);
            var s = File_();
            Assert.Equal("calc", s.Groups[1].Apps[0].Name);
            Assert.Null(s.Groups[1].Apps[0].Kind);
            Assert.Equal(Legacy3102, File.ReadAllText(_cfg + ".bak"));
            Assert.False(File.Exists(_cfg + ".tmp"));
            Assert.Contains("target not found", _err.ToString());
            Assert.All(s.Groups, g => Assert.False(string.IsNullOrEmpty(g.Id))); // 3.1 file: ids generated and saved
        }

        [Fact]
        public void Dry_run_writes_nothing()
        {
            foreach (var args in new[]
            {
                new[] { "add-app", "--row", "#1", "--path", @"C:\x.exe", "--dry-run" },
                new[] { "remove-app", "Esprit", "--dry-run" },
                new[] { "add-row", "--name", "New", "--dry-run" },
                new[] { "remove-row", "CAD", "--dry-run" },
                new[] { "use-set", "All", "--dry-run" },
            })
            {
                Assert.Equal(0, Run(args));
                Assert.StartsWith("Dry run, nothing written", Out());
            }
            Assert.Equal(Legacy3102, File.ReadAllText(_cfg));
            Assert.False(File.Exists(_cfg + ".bak"));
        }

        [Fact]
        public void Remove_app_add_row_use_set_change_the_file()
        {
            Assert.Equal(0, Run("remove-app", @"c:\w\NOTES.TXT"));
            Assert.Empty(File_().Groups[1].Apps);
            Assert.Equal(0, Run("add-row", "--name", "Media", "--index", "0"));
            Assert.Equal("Media", File_().Groups[0].Name);
            Assert.Equal(0, Run("use-set", "all"));
            Assert.Null(File_().ActiveProfile);
            Assert.Equal(0, Run("use-set", "STREAM"));
            Assert.Equal("Stream", File_().ActiveProfile);
            Assert.Equal(3, Run("use-set", "Nope"));
        }

        [Fact]
        public void Remove_row_with_apps_needs_confirm_and_cleans_sets()
        {
            var s = File_();
            s.Profiles![0].HiddenRowIds.Add(s.Groups[1].Id!);
            new SettingsStore(_cfg).WriteAtomic(s);
            var before = File.ReadAllText(_cfg);
            Assert.Equal(4, Run("remove-row", "Tools"));
            Assert.Equal(before, File.ReadAllText(_cfg));
            Assert.Equal(0, Run("remove-row", "Empty"));             // empty row: no --confirm needed
            Assert.Equal(0, Run("remove-row", "Tools", "--confirm"));
            var after = File_();
            Assert.Equal(new[] { "CAD" }, after.Groups.Select(g => g.Name));
            Assert.Empty(after.Profiles![0].HiddenRowIds);
        }

        [Fact]
        public void Refuses_to_write_a_file_without_icons()
        {
            Assert.Equal(0, Run("remove-row", "Tools", "--confirm"));
            Assert.Equal(0, Run("remove-row", "Empty"));
            var before = File.ReadAllText(_cfg);
            Assert.Equal(4, Run("remove-row", "CAD", "--confirm"));
            Assert.Equal(before, File.ReadAllText(_cfg));
            Assert.Contains("no icons", _err.ToString());
        }

        [Fact]
        public void Ambiguous_and_missing_references()
        {
            Assert.Equal(0, Run("add-app", "--row", "CAD", "--path", @"C:\Y\notes.txt", "--name", "Notes"));
            Out();
            Assert.Equal(7, Run("remove-app", "notes", "--json"));
            var j = Json(Out());
            Assert.Equal("Ambiguous", j.Element("error")!.Element("code")!.Value);
            Assert.Equal(2, j.Element("error")!.Element("candidates")!.Elements().Count());
            Assert.Equal(0, Run("remove-app", "notes", "--row", "Tools"));
            Assert.Equal(3, Run("remove-app", "nope"));
            Assert.Equal(3, Run("add-app", "--row", "#9", "--path", "x"));
        }

        [Fact]
        public void Launch_starts_like_a_click_and_dry_run_starts_nothing()
        {
            Assert.Equal(0, Run("launch", "Docs", "--dry-run", "--json"));
            var j = Json(Out());
            Assert.Equal("explorer.exe", j.Element("fileName")!.Value);
            Assert.Equal("false", j.Element("started")!.Value);
            Assert.Null(_started);
            Assert.Equal(0, Run("launch", "Esprit", "--json"));
            j = Json(Out());
            Assert.Equal("true", j.Element("started")!.Value);
            Assert.Null(j.Element("pid")); // the fake starter returns no process
            Assert.Equal(@"C:\E\esprit.exe|File", _started);
        }

        [Fact]
        public void Launch_failure_returns_1()
        {
            var app = App();
            app.Starter = (p, k) => throw new System.ComponentModel.Win32Exception(2);
            Assert.Equal(1, app.Run(new[] { "--config", _cfg, "launch", "Esprit" }));
        }

        [Fact]
        public void Invalid_config_returns_6_and_is_never_overwritten()
        {
            File.WriteAllText(_cfg, "{ not json");
            Assert.Equal(6, Run("add-row", "--name", "x"));
            Assert.Equal(6, Run("list"));
            Assert.Equal("{ not json", File.ReadAllText(_cfg));
        }

        [Fact]
        public void Missing_config_means_defaults_and_nothing_is_created()
        {
            var missing = Path.Combine(_dir, "sub", "none.json");
            Assert.Equal(0, App().Run(new[] { "list", "--config=" + missing }));
            Assert.False(Directory.Exists(Path.Combine(_dir, "sub")));
        }

        [Fact]
        public void Usage_errors_return_2()
        {
            Assert.Equal(2, Run("explode"));
            Assert.Equal(2, Run("add-app", "--row", "CAD"));          // --path missing
            Assert.Equal(2, Run("list", "--rows", "--apps"));
            Assert.Equal(2, Run("add-app", "--row", "CAD", "--path", "x", "--kind", "pipe"));
            Assert.Equal(2, App().Run(new[] { "list", "--config" }));
            Assert.Equal(2, Run());
            Assert.Equal(2, Run("list", "--lang", "fr"));          // 3.4.2: the console exe has no --lang
        }

        [Fact]
        public void Help_is_english_and_lists_the_commands()
        {
            Assert.Equal(0, App().Run(new[] { "-h" }));
            var h = Out();
            // 3.11: -h shows the Scn.Cli short help (commands, global options, exit codes); --version is still accepted by System.CommandLine.
            foreach (var c in new[] { "list", "add-app", "remove-app", "add-row", "remove-row", "use-set", "launch", "--config", "--json", "--quiet", "Exit codes:" })
                Assert.Contains(c, h);
            Assert.Contains("Full reference: ScnLauncher.Cli --help all", h);
            Assert.Equal(0, App().Run(new[] { "--version" }));
            Assert.Equal(0, App().Run(new[] { "remove-row", "--help" }));
            Assert.Contains("--confirm", Out());
        }

        [Fact]
        public void Default_file_is_not_the_real_settings_in_tests()
        {
            Assert.NotEqual(SettingsStore.DefaultPath, App().DefaultConfigPath);
        }
    }
}
