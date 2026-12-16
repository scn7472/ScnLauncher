using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using ScnLauncher.Cli;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.11 (SL-CLI-HELP): <c>ScnLauncher.Cli.exe</c> answers <c>--help</c>, <c>--help all</c> and <c>--help json</c> through Scn.Cli
    /// (ScnToolPack 0.10.0); <c>--agent-help</c> is removed (exit 2 with a hint). The definition cannot drift from the parser.</summary>
    public sealed class HelpFormatTests : IDisposable
    {
        readonly string _dir;
        readonly StringWriter _out = new StringWriter();
        readonly StringWriter _err = new StringWriter();
        bool _started;

        public HelpFormatTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-help-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        string Default => Path.Combine(_dir, "default-settings.json");

        CliApp App() => new CliApp(_out, _err)
        {
            DefaultConfigPath = Default,
            Starter = (path, kind) => { _started = true; return null; },
            GuiRunning = () => false,
        };

        int Run(params string[] args)
        {
            _out.GetStringBuilder().Clear();
            _err.GetStringBuilder().Clear();
            return App().Run(args);
        }

        string Text(params string[] args)
        {
            Assert.Equal(0, Run(args));
            return _out.ToString();
        }

        static readonly string[] Commands = { "list", "add-app", "remove-app", "add-row", "remove-row", "use-set", "launch" };

        [Theory]
        [InlineData("--help")]
        [InlineData("-h")]
        [InlineData("--help", "all")]
        [InlineData("--help", "json")]
        public void Help_exits_0_stderr_empty_and_nothing_written_or_started(params string[] args)
        {
            var t = Text(args);
            Assert.NotEmpty(t.Trim());
            Assert.Equal("", _err.ToString());
            Assert.False(File.Exists(Default));
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
            Assert.False(_started);
            Assert.DoesNotContain("\r", t);
            Assert.EndsWith("\n", t);
        }

        [Fact]
        public void Short_help_lists_every_command_and_ends_with_the_reference_line()
        {
            var t = Text("--help");
            foreach (var c in Commands) Assert.Contains("ScnLauncher.Cli " + c, t);
            Assert.Contains("ScnLauncher.Cli " + CliApp.Version, t);
            var lines = t.TrimEnd('\n').Split('\n');
            Assert.Equal("Full reference: ScnLauncher.Cli --help all", lines[lines.Length - 1].Trim());
            Assert.DoesNotContain("--agent-help [", t);   // the exit-code text may name the removed option
        }

        [Fact]
        public void Full_help_has_the_sections_every_command_and_option_and_ends_with_the_json_line()
        {
            var t = Text("--help", "all");
            var lines = t.Split('\n');
            var at = -1;
            foreach (var s in new[] { "NAME", "PURPOSE", "USAGE", "COMMANDS", "OPTIONS", "EXIT CODES", "FORMATS", "COMMON MISTAKES" })
            {
                var i = Array.FindIndex(lines, at + 1, l => l == s || l.StartsWith(s + " ", StringComparison.Ordinal));
                Assert.True(i > at, "section missing or out of order: " + s);
                at = i;
            }
            foreach (var c in Commands) Assert.Contains(c, t);
            foreach (var o in new[] { "--config", "--json", "--quiet", "--rows", "--apps", "--row", "--sets", "--path", "--name", "--kind", "--index", "--if-missing", "--dry-run", "--confirm", "--help json" })
                Assert.Contains(o, t);
            var trimmed = t.TrimEnd('\n').Split('\n');
            Assert.Equal("Machine-readable description (JSON, stdout): ScnLauncher.Cli --help json", trimmed[trimmed.Length - 1].Trim());
        }

        [Fact]
        public void Help_json_is_valid_ascii_json_and_lists_every_command()
        {
            var t = Text("--help", "json");
            Assert.All(t, c => Assert.True(c == '\n' || (c >= ' ' && c < '\u007f'), "not ASCII: U+" + ((int)c).ToString("X4", CultureInfo.InvariantCulture)));
            var j = Parse(t);
            Assert.Equal("ScnLauncher.Cli", j.Element("app")!.Value);
            Assert.Equal(CliApp.Version, j.Element("version")!.Value);
            Assert.NotNull(j.Element("schemaVersion"));
            var names = j.Element("commands")!.Elements("command").Concat(j.Element("commands")!.Elements()).Select(e => e.Element("name")?.Value).Where(n => n != null).Distinct().ToList();
            foreach (var c in Commands) Assert.Contains(c, names);
            Assert.NotNull(j.Element("exitCodes"));
            Assert.NotNull(j.Element("formats"));
            Assert.NotNull(j.Element("mistakes"));
            var addApp = j.Element("commands")!.Elements().Single(e => e.Element("name")!.Value == "add-app");
            var props = addApp.Element("inputSchema")!.Element("properties")!;
            foreach (var o in new[] { "path", "row", "name", "kind", "index", "if-missing", "dry-run" }) Assert.NotNull(props.Element(o));
            Assert.Contains("path", addApp.Element("inputSchema")!.Element("required")!.Elements().Select(e => e.Value));
        }

        [Fact]
        public void Per_command_help_is_limited_to_that_command_and_an_unknown_command_exits_2()
        {
            var topic = Text("--help", "all", "add-app");
            Assert.Contains("--if-missing", topic);
            Assert.DoesNotContain("remove-row ROW", topic);
            Assert.True(topic.Split('\n').Length < Text("--help", "all").Split('\n').Length);
            var before = Text("add-app", "--help", "json");
            var j = Parse(before);
            var names = j.Element("commands")!.Elements().Select(e => e.Element("name")!.Value).ToList();
            Assert.Equal(new[] { "add-app" }, names);

            Assert.Equal(2, Run("--help", "json", "bogus"));
            Assert.Equal("", _out.ToString());
            Assert.Contains("bogus", _err.ToString());
        }

        [Theory]
        [InlineData("--agent-help")]
        [InlineData("--agent-help", "add-app")]
        [InlineData("list", "--agent-help")]
        public void Agent_help_is_removed_exit_2_hint_on_stderr_nothing_on_stdout(params string[] args)
        {
            Assert.Equal(2, Run(args));
            Assert.Equal("", _out.ToString());
            Assert.Contains("--agent-help was removed; use --help all or --help json", _err.ToString());
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
        }

        [Fact]
        public void Help_is_identical_under_other_cultures()
        {
            var old = CultureInfo.CurrentCulture;
            var oldUi = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                CultureInfo.CurrentUICulture = new CultureInfo("en-US");
                var en = Text("--help", "json") + Text("--help", "all") + Text("--help");
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                CultureInfo.CurrentUICulture = new CultureInfo("fr-FR");
                var fr = Text("--help", "json") + Text("--help", "all") + Text("--help");
                Assert.Equal(en, fr);
            }
            finally { CultureInfo.CurrentCulture = old; CultureInfo.CurrentUICulture = oldUi; }
        }

        [Fact]
        public void Help_is_answered_before_the_config_is_read_an_invalid_file_is_not_touched()
        {
            var bad = Path.Combine(_dir, "bad.json");
            File.WriteAllText(bad, "{ not json", new UTF8Encoding(false));
            Assert.NotEmpty(Text("--config", bad, "--help", "json"));
            Assert.Equal("{ not json", File.ReadAllText(bad));
            Assert.False(File.Exists(bad + ".bak"));
            Assert.NotEmpty(Text("--help", "all", "--config"));
        }

        [Fact]
        public void An_unknown_option_elsewhere_still_exits_2()
        {
            Assert.Equal(2, App().Run(new[] { "--config", Path.Combine(_dir, "x.json"), "list", "--nonsense" }));
        }

        [Fact]
        public void The_json_format_examples_parse_and_the_add_app_example_has_real_keys()
        {
            var def = LauncherCliDef.Create(CliApp.Version);
            var jsons = def.Formats.Where(f => f.Kind == "json").ToList();
            Assert.Equal(2, jsons.Count);
            foreach (var f in jsons)
            {
                var x = Parse(f.Example);
                Assert.Equal("1", x.Element("schemaVersion")!.Value);
            }
            var cfg = Path.Combine(_dir, "t.json");
            File.WriteAllText(cfg, "{ \"Left\": 1, \"Top\": 1, \"Groups\": [ ] }", new UTF8Encoding(false));
            _out.GetStringBuilder().Clear();
            Assert.Equal(0, App().Run(new[] { "--config", cfg, "add-app", "--path", @"C:\Q\q.exe", "--json" }));
            var real = Parse(_out.ToString());
            var example = Parse(def.Formats.First(f => f.Title.StartsWith("add-app --json", StringComparison.Ordinal)).Example);
            var realKeys = real.Elements().Select(e => e.Name.LocalName).ToList();
            Assert.All(example.Elements().Select(e => e.Name.LocalName), k => Assert.Contains(k, realKeys));
            _out.GetStringBuilder().Clear();
            Assert.Equal(3, App().Run(new[] { "--config", cfg, "remove-row", "nosuchrow", "--json" }));
            var err = Parse(_out.ToString());
            var errExample = Parse(def.Formats.First(f => f.Title.StartsWith("error", StringComparison.Ordinal)).Example);
            Assert.Equal(err.Element("error")!.Elements().Select(e => e.Name.LocalName), errExample.Element("error")!.Elements().Select(e => e.Name.LocalName));
        }

        static XElement Parse(string json)
        {
            using (var r = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max))
                return XElement.Load(r);
        }

        [Fact]
        public void Exit_codes_in_the_help_are_the_ones_of_ExitCodes()
        {
            var def = LauncherCliDef.Create(CliApp.Version);
            var codes = def.ExitCodes.Select(e => e.Code).ToList();
            Assert.Equal(codes.Distinct().Count(), codes.Count);
            foreach (var c in new[] { ExitCodes.Ok, ExitCodes.Error, ExitCodes.Usage, ExitCodes.NotFound, ExitCodes.Refused, ExitCodes.Config, ExitCodes.Ambiguous })
                Assert.Contains(c, codes);
            Assert.All(codes, c => Assert.NotEqual(c.ToString(CultureInfo.InvariantCulture), ExitCodes.Name(c)));
            Assert.InRange(def.Mistakes.Count, 3, 8);
        }

        static readonly string[] BuiltIn = { "--help", "-h", "-?", "/?", "--version" };

        static string Primary(string name)
        {
            var n = name.Trim();
            if (n.StartsWith("<", StringComparison.Ordinal)) return n;
            var sp = n.IndexOfAny(new[] { ',', ' ' });
            return sp > 0 ? n.Substring(0, sp) : n;
        }

        [Fact]
        public void CliDef_and_the_real_parser_do_not_drift()
        {
            var def = LauncherCliDef.Create(CliApp.Version);
            var root = App().BuildRoot();

            Assert.Equal(root.Subcommands.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                         def.Commands.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToList());

            var rootOptions = root.Options.Where(o => !BuiltIn.Contains(o.Name)).ToList();
            var helpNames = new[] { "--help", "--help all", "--help json" };
            var defGlobals = def.GlobalOptions.Select(o => o.Name).Where(n => !helpNames.Contains(n)).ToList();
            Assert.Equal(rootOptions.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                         defGlobals.Select(Primary).OrderBy(n => n, StringComparer.Ordinal).ToList());
            foreach (var o in rootOptions)
            {
                var d = def.GlobalOptions.Single(x => Primary(x.Name) == o.Name);
                if (d.Name.Contains(",")) Assert.Contains(d.Name.Split(',')[1].Trim(), o.Aliases);
                Assert.Equal(d.Required, o.Required);
            }

            foreach (var c in root.Subcommands)
            {
                var d = def.Commands.Single(x => x.Name == c.Name);
                var real = c.Options.Where(o => !BuiltIn.Contains(o.Name)).ToList();
                Assert.Equal(real.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                             d.Options.Where(o => !o.IsPositional).Select(o => Primary(o.Name)).OrderBy(n => n, StringComparer.Ordinal).ToList());
                foreach (var o in real)
                    Assert.Equal(d.Options.Single(x => Primary(x.Name) == o.Name).Required, o.Required);
                Assert.Equal(c.Arguments.Select(a => "<" + a.Name + ">").ToList(), d.Options.Where(o => o.IsPositional).Select(o => o.Name).ToList());
            }
        }

        [Fact]
        public void The_real_exe_prints_utf8_without_bom_with_lf_only_and_starts_no_window()
        {
            var exe = new Uri(typeof(CliApp).Assembly.CodeBase).LocalPath;   // CodeBase: the original folder, not a shadow copy
            Assert.True(File.Exists(exe));
            Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "Scn.Cli.dll")), "Scn.Cli.dll next to the exe");
            foreach (var args in new[] { "--help", "--help all", "--help json" })
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = _dir,
                };
                using (var p = Process.Start(psi)!)
                {
                    var ms = new MemoryStream();
                    p.StandardOutput.BaseStream.CopyTo(ms);
                    var err = p.StandardError.ReadToEnd();
                    Assert.True(p.WaitForExit(20000));
                    Assert.True(p.ExitCode == 0, args + ": exit " + p.ExitCode + " " + err + " " + exe);
                    Assert.Equal("", err);
                    var b = ms.ToArray();
                    Assert.True(b.Length > 300);
                    Assert.False(b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF, "BOM");
                    Assert.DoesNotContain((byte)0x0D, b);
                    Assert.DoesNotContain((byte)0x1B, b);
                    if (args.EndsWith("json", StringComparison.Ordinal)) Assert.All(b, x => Assert.True(x == 0x0A || (x >= 0x20 && x < 0x7F)));
                }
            }
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
            var refs = typeof(CliApp).Assembly.GetReferencedAssemblies().Select(r => r.Name).ToList();
            Assert.DoesNotContain("PresentationFramework", refs);
            Assert.DoesNotContain("System.Windows.Forms", refs);
        }
    }
}
