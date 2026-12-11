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
    /// <summary>3.10 (BL-035): <c>ScnLauncher.Cli.exe --agent-help</c> follows the ProjectTemplates standard and cannot drift from the parser.</summary>
    public sealed class AgentHelpTests : IDisposable
    {
        readonly string _dir;
        readonly StringWriter _out = new StringWriter();
        readonly StringWriter _err = new StringWriter();
        bool _started;

        public AgentHelpTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-agenthelp-tests", Guid.NewGuid().ToString("N"));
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

        string Text(params string[] args)
        {
            _out.GetStringBuilder().Clear();
            _err.GetStringBuilder().Clear();
            Assert.Equal(0, App().Run(args));
            return _out.ToString();
        }

        [Fact]
        public void Exit_0_stdout_filled_stderr_empty_and_nothing_written_or_started()
        {
            var t = Text("--agent-help");
            Assert.NotEmpty(t.Trim());
            Assert.Equal("", _err.ToString());
            Assert.False(File.Exists(Default));
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
            Assert.False(_started);
        }

        [Fact]
        public void Has_the_fixed_sections_in_order_and_follows_the_format_rules()
        {
            var t = Text("--agent-help");
            var lines = t.Split('\n');
            var at = -1;
            foreach (var s in AgentHelpRenderer.Sections)
            {
                var i = Array.FindIndex(lines, at + 1, l => l == s || l.StartsWith(s + " ", StringComparison.Ordinal));
                Assert.True(i > at, "section missing or out of order: " + s);
                at = i;
            }
            Assert.True(lines.Length <= 201, "more than 200 lines: " + lines.Length);
            Assert.EndsWith("\n", t);
            Assert.DoesNotContain("\r", t);
            Assert.DoesNotContain("\u001b", t);
            Assert.False(t.IndexOf('\ufeff') >= 0);
            Assert.All(t, c => Assert.True(c == '\n' || (c >= ' ' && c < '\u007f'), "not ASCII: U+" + ((int)c).ToString("X4", CultureInfo.InvariantCulture)));
            Assert.Contains("--if-missing", t);
            Assert.Contains("--agent-help", t);
            Assert.Contains("--row", t);
        }

        [Fact]
        public void Add_app_row_is_not_required_and_the_topic_view_is_shorter()
        {
            var full = Text("--agent-help");
            var line = full.Split('\n').Single(l => l.Contains("--row <string>") && l.Contains("first row"));
            Assert.DoesNotContain("[required]", line);
            var topic = Text("--agent-help", "add-app");
            Assert.Contains("--if-missing", topic);
            Assert.Contains("--icon", topic);                 // explains that there is none
            Assert.DoesNotContain("remove-row <ROW>", topic);
            Assert.True(topic.Split('\n').Length < full.Split('\n').Length);
            Assert.Equal(topic, Text("--agent-help", "ADD-APP"));
        }

        [Fact]
        public void Output_is_identical_under_other_cultures_and_with_lang_fr()
        {
            var old = CultureInfo.CurrentCulture;
            var oldUi = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                CultureInfo.CurrentUICulture = new CultureInfo("en-US");
                var en = Text("--agent-help");
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                CultureInfo.CurrentUICulture = new CultureInfo("fr-FR");
                var fr = Text("--agent-help");
                var lang = Text("--lang", "fr", "--agent-help");
                Assert.Equal(en, fr);
                Assert.Equal(en, lang);
            }
            finally { CultureInfo.CurrentCulture = old; CultureInfo.CurrentUICulture = oldUi; }
        }

        [Fact]
        public void It_is_answered_before_the_config_is_read_an_invalid_file_is_not_touched()
        {
            var bad = Path.Combine(_dir, "bad.json");
            File.WriteAllText(bad, "{ not json", new UTF8Encoding(false));
            var t = Text("--config", bad, "--agent-help");
            Assert.NotEmpty(t);
            Assert.Equal("{ not json", File.ReadAllText(bad));
            Assert.False(File.Exists(bad + ".bak"));
            // and a --config without a value, which would be a usage error elsewhere
            Assert.NotEmpty(Text("--agent-help", "--config"));
        }

        [Fact]
        public void An_extra_bogus_argument_still_exits_0_while_an_unknown_option_elsewhere_exits_2()
        {
            var plain = Text("--agent-help");
            Assert.Equal(plain, Text("--agent-help", "bogus", "--nonsense", "more"));
            Assert.Equal(plain, Text("--agent-help", "--nonsense"));
            Assert.Equal(2, App().Run(new[] { "--config", Path.Combine(_dir, "x.json"), "list", "--nonsense" }));
        }

        [Fact]
        public void The_json_examples_parse_and_the_add_app_example_has_real_keys()
        {
            var def = LauncherCliDef.Create();
            var jsons = def.Formats.Where(f => f.IsJson).ToList();
            Assert.True(jsons.Count >= 2 && jsons.Count <= 3);
            foreach (var f in jsons)
            {
                var x = Parse(f.Example);
                Assert.Equal("1", x.Element("schemaVersion")!.Value);
            }
            // keys of the add-app example exist in a real add-app --json result
            var cfg = Path.Combine(_dir, "t.json");
            File.WriteAllText(cfg, "{ \"Left\": 1, \"Top\": 1, \"Groups\": [ ] }", new UTF8Encoding(false));
            _out.GetStringBuilder().Clear();
            Assert.Equal(0, App().Run(new[] { "--config", cfg, "add-app", "--path", @"C:\Q\q.exe", "--json" }));
            var real = Parse(_out.ToString());
            var example = Parse(def.Formats.First(f => f.Title.StartsWith("add-app --json", StringComparison.Ordinal)).Example);
            var realKeys = real.Elements().Select(e => e.Name.LocalName).ToList();
            Assert.All(example.Elements().Select(e => e.Name.LocalName), k => Assert.Contains(k, realKeys));
            // the error example has the real error shape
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
            var def = LauncherCliDef.Create();
            var codes = def.ExitCodes.Select(e => e.Code).ToList();
            Assert.Equal(codes.Distinct().Count(), codes.Count);
            foreach (var c in new[] { ExitCodes.Ok, ExitCodes.Error, ExitCodes.Usage, ExitCodes.NotFound, ExitCodes.Refused, ExitCodes.Config, ExitCodes.Ambiguous })
                Assert.Contains(c, codes);
            Assert.All(codes, c => Assert.NotEqual(c.ToString(CultureInfo.InvariantCulture), ExitCodes.Name(c)));
            Assert.InRange(def.Mistakes.Count, 3, 5);
        }

        static readonly string[] BuiltIn = { "--help", "-h", "-?", "/?", "--version" };

        [Fact]
        public void CliDef_and_the_real_parser_do_not_drift()
        {
            var def = LauncherCliDef.Create();
            var root = App().BuildRoot();

            Assert.Equal(root.Subcommands.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                         def.Commands.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToList());

            var rootOptions = root.Options.Where(o => !BuiltIn.Contains(o.Name)).ToList();
            Assert.Equal(rootOptions.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                         def.GlobalOptions.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToList());
            foreach (var o in rootOptions)
            {
                var d = def.GlobalOptions.Single(x => x.Name == o.Name);
                if (d.Alias.Length > 0) Assert.Contains(d.Alias, o.Aliases);
                Assert.Equal(d.Required, o.Required);
            }

            foreach (var c in root.Subcommands)
            {
                var d = def.Commands.Single(x => x.Name == c.Name);
                var real = c.Options.Where(o => !BuiltIn.Contains(o.Name)).ToList();
                Assert.Equal(real.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                             d.Options.Select(o => o.Name).OrderBy(n => n, StringComparer.Ordinal).ToList());
                foreach (var o in real)
                    Assert.Equal(d.Options.Single(x => x.Name == o.Name).Required, o.Required);
                Assert.Equal(c.Arguments.Select(a => a.Name).ToList(), d.Arguments.Select(a => a.Name).ToList());
            }
        }

        [Fact]
        public void The_real_exe_prints_utf8_without_bom_with_lf_only_and_starts_no_window()
        {
            var exe = new Uri(typeof(CliApp).Assembly.CodeBase).LocalPath;   // CodeBase: the original folder, not a shadow copy
            Assert.True(File.Exists(exe));
            var psi = new ProcessStartInfo(exe, "--agent-help")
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
                Assert.True(p.ExitCode == 0, "exit " + p.ExitCode + " " + err + " " + exe);
                Assert.Equal("", err);
                var b = ms.ToArray();
                Assert.True(b.Length > 500);
                Assert.False(b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF, "BOM");
                Assert.DoesNotContain((byte)0x0D, b);
                Assert.DoesNotContain((byte)0x1B, b);
                Assert.All(b, x => Assert.True(x == 0x0A || (x >= 0x20 && x < 0x7F)));
            }
            Assert.Empty(Directory.GetFileSystemEntries(_dir));
            // the CLI assembly has no WPF or WinForms reference: nothing can open a window
            var refs = typeof(CliApp).Assembly.GetReferencedAssemblies().Select(r => r.Name).ToList();
            Assert.DoesNotContain("PresentationFramework", refs);
            Assert.DoesNotContain("System.Windows.Forms", refs);
        }
    }
}