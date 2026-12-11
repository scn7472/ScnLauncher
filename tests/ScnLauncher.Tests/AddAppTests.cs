using System;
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
    /// <summary>3.10 (BL-036): <c>add-app</c> without --row, and --if-missing. Private temp config, real settings.json never touched.</summary>
    public sealed class AddAppTests : IDisposable
    {
        readonly string _dir;
        readonly string _cfg;
        readonly StringWriter _out = new StringWriter();
        readonly StringWriter _err = new StringWriter();

        const string TwoRows = @"{
  ""Left"": 80, ""Top"": 80, ""LeftRatio"": 0.1, ""TopRatio"": 0.2,
  ""Groups"": [
    { ""Name"": ""CAD"", ""Apps"": [ { ""Name"": ""Esprit"", ""Path"": ""C:\\E\\esprit.exe"" } ] },
    { ""Name"": ""Tools"", ""Apps"": [ { ""Name"": ""Notes"", ""Path"": ""C:\\W\\notes.txt"" } ] }
  ],
  ""ScreenWidth"": 1920, ""ScreenHeight"": 1080
}";

        public AddAppTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-addapp-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _cfg = Path.Combine(_dir, "test.json");
            File.WriteAllText(_cfg, TwoRows, new UTF8Encoding(false));
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        CliApp App() => new CliApp(_out, _err)
        {
            DefaultConfigPath = Path.Combine(_dir, "default-settings.json"),
            Starter = (path, kind) => null,
            GuiRunning = () => false,
        };

        int Run(params string[] args) => App().Run(new[] { "--config", _cfg }.Concat(args).ToArray());

        AppSettings Load()
        {
            Assert.Equal(SettingsLoadResult.Ok, new SettingsStore(_cfg).TryLoadReadOnly(out var s, out var error));
            return s;
        }

        string Out() { var t = _out.ToString(); _out.GetStringBuilder().Clear(); return t; }

        static XElement Json(string text)
        {
            using (var r = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(text), XmlDictionaryReaderQuotas.Max))
                return XElement.Load(r);
        }

        static int CountPath(AppSettings s, string path) => s.Groups.SelectMany(g => g.Apps).Count(a => string.Equals(a.Path, path, StringComparison.OrdinalIgnoreCase));

        [Fact]
        public void If_missing_with_the_same_path_twice_gives_one_entry_and_exit_0()
        {
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\Z\z.exe", "--if-missing"));
            Assert.Contains("added", Out());
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\Z\z.exe", "--if-missing"));
            var text = Out();
            Assert.Contains("add-app: already present 'z' in row #2 Tools, nothing written", text);
            Assert.Equal(1, CountPath(Load(), @"C:\Z\z.exe"));
        }

        [Fact]
        public void If_missing_json_says_added_false_and_already_present_true_with_row_and_app()
        {
            Assert.Equal(0, Run("add-app", "--path", @"C:\Z\z.exe", "--name", "Zed", "--if-missing", "--json"));
            var first = Json(Out());
            Assert.Equal("true", first.Element("added")!.Value);
            Assert.Equal("false", first.Element("alreadyPresent")!.Value);
            Assert.Equal(0, Run("add-app", "--path", @"C:\Z\z.exe", "--if-missing", "--json"));
            var j = Json(Out());
            Assert.Equal("false", j.Element("added")!.Value);
            Assert.Equal("true", j.Element("alreadyPresent")!.Value);
            Assert.Equal("false", j.Element("changed")!.Value);
            Assert.Equal("Zed", j.Element("app")!.Element("name")!.Value);
            Assert.Equal("CAD", j.Element("row")!.Element("name")!.Value);
            Assert.Equal("1", j.Element("row")!.Element("position")!.Value);
        }

        [Theory]
        [InlineData(@"c:\z\Z.EXE")]
        [InlineData(@"""C:\Z\z.exe""")]
        [InlineData(@"  C:\Z\z.exe  ")]
        [InlineData(@"C:\Z\..\Z\z.exe")]
        public void If_missing_ignores_case_quotes_spaces_and_dot_segments(string second)
        {
            Assert.Equal(0, Run("add-app", "--path", @"C:\Z\z.exe"));
            Out();
            Assert.Equal(0, Run("add-app", "--path", second, "--if-missing"));
            Assert.Contains("already present", Out());
            Assert.Equal(1, CountPath(Load(), @"C:\Z\z.exe"));
        }

        [Fact]
        public void If_missing_finds_an_entry_in_another_row_and_writes_nothing()
        {
            var before = File.ReadAllText(_cfg);
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\E\esprit.exe", "--if-missing"));
            Assert.Contains("already present 'Esprit' in row #1 CAD", Out());
            Assert.Equal(before, File.ReadAllText(_cfg));
            Assert.False(File.Exists(_cfg + ".bak"));
            Assert.Single(Load().Groups[0].Apps);
            Assert.Single(Load().Groups[1].Apps);
        }

        [Fact]
        public void If_missing_with_dry_run_also_writes_nothing_and_a_new_path_is_added_after_it()
        {
            var before = File.ReadAllText(_cfg);
            Assert.Equal(0, Run("add-app", "--path", @"C:\E\esprit.exe", "--if-missing", "--dry-run"));
            Assert.Contains("already present", Out());
            Assert.Equal(0, Run("add-app", "--path", @"C:\N\new.exe", "--if-missing", "--dry-run"));
            Assert.Contains("Dry run", Out());
            Assert.Equal(before, File.ReadAllText(_cfg));
            Assert.Equal(0, Run("add-app", "--path", @"C:\N\new.exe", "--if-missing"));
            Assert.Equal(1, CountPath(Load(), @"C:\N\new.exe"));
        }

        [Fact]
        public void Without_the_flag_a_duplicate_is_added()
        {
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\Z\z.exe"));
            Out();
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\Z\z.exe", "--json"));
            var j = Json(Out());
            Assert.Equal("true", j.Element("added")!.Value);
            Assert.Equal(2, CountPath(Load(), @"C:\Z\z.exe"));
        }

        [Fact]
        public void Without_row_the_app_goes_to_the_first_row_at_the_end()
        {
            Assert.Equal(0, Run("add-app", "--path", @"C:\Z\z.exe"));
            var s = Load();
            Assert.Equal(2, s.Groups[0].Apps.Count);
            Assert.Equal(@"C:\Z\z.exe", s.Groups[0].Apps[1].Path);
            Assert.Single(s.Groups[1].Apps);
        }

        [Fact]
        public void With_an_explicit_row_the_behaviour_is_unchanged()
        {
            Assert.Equal(0, Run("add-app", "--row", "Tools", "--path", @"C:\Z\z.exe", "--index", "0"));
            var s = Load();
            Assert.Equal(@"C:\Z\z.exe", s.Groups[1].Apps[0].Path);
            Assert.Single(s.Groups[0].Apps);
            Assert.Equal(3, Run("add-app", "--row", "#9", "--path", "x"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_file_with_no_row_gets_one_new_unnamed_row(bool ifMissing)
        {
            File.WriteAllText(_cfg, @"{ ""Left"": 10, ""Top"": 10, ""Groups"": [ ] }", new UTF8Encoding(false));
            var args = new[] { "add-app", "--path", @"C:\Z\z.exe" }.Concat(ifMissing ? new[] { "--if-missing" } : new string[0]).ToArray();
            Assert.Equal(0, Run(args));
            var s = Load();
            Assert.Single(s.Groups);
            Assert.Equal("", s.Groups[0].Name);
            Assert.False(string.IsNullOrEmpty(s.Groups[0].Id));
            Assert.Equal(@"C:\Z\z.exe", Assert.Single(s.Groups[0].Apps).Path);
            // a second call with --if-missing keeps that single row and entry
            Assert.Equal(0, Run("add-app", "--path", @"C:\Z\z.exe", "--if-missing"));
            Assert.Single(Load().Groups);
            Assert.Single(Load().Groups[0].Apps);
        }

        [Fact]
        public void Dry_run_in_a_file_with_no_row_creates_nothing()
        {
            var empty = @"{ ""Left"": 10, ""Top"": 10, ""Groups"": [ ] }";
            File.WriteAllText(_cfg, empty, new UTF8Encoding(false));
            Assert.Equal(0, Run("add-app", "--path", @"C:\Z\z.exe", "--dry-run"));
            Assert.Equal(empty, File.ReadAllText(_cfg));
        }

        [Theory]
        [InlineData(@"C:\A\b.exe", @"c:\a\B.EXE", true)]
        [InlineData(@"C:\A\b.exe", @"""C:\A\b.exe""", true)]
        [InlineData(@"C:\A\b.exe", @" C:\A\..\A\b.exe ", true)]
        [InlineData(@"C:\A\dir", @"C:\A\dir\", true)]
        [InlineData(@"\\srv\share\x.exe", @"\\SRV\Share\X.exe", true)]
        [InlineData(@"C:\A\b.exe", @"C:\A\c.exe", false)]
        [InlineData(@"shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", @"SHELL:::{20d04fe0-3aea-1069-a2d8-08002b30309d}", true)]
        [InlineData("notepad", "NOTEPAD", true)]
        [InlineData("notepad", "wordpad", false)]
        [InlineData("", "", false)]
        public void SamePath_rules(string a, string b, bool expected) => Assert.Equal(expected, SettingsEditor.SamePath(a, b));
    }
}