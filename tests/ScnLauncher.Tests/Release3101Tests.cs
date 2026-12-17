using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.10.1.0 (BL-053): the three profile buttons are stacked, full column width (text checks of the XAML and the release files).</summary>
    public sealed class Release3101Tests
    {
        static string Root()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray()), Encoding.UTF8);

        static readonly string[] Keys = { "Resources.ButtonUpdateProfile", "Resources.ButtonSaveAsNewProfile", "Resources.ButtonExportConfig" };

        static string Block()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            var first = x.IndexOf(Keys[0], StringComparison.Ordinal);
            var start = x.LastIndexOf("<StackPanel Margin=\"0,4,0,0\">", first, StringComparison.Ordinal);
            Assert.True(start > 0, "stacked StackPanel not found");
            var end = x.IndexOf("</StackPanel>", first, StringComparison.Ordinal);
            return x.Substring(start, end - start);
        }

        [Fact]
        public void The_three_buttons_are_stacked_in_order_in_a_vertical_StackPanel()
        {
            var block = Block();
            var order = Keys.Select(k => block.IndexOf(k, StringComparison.Ordinal)).ToArray();
            Assert.True(order[0] > 0 && order[1] > order[0] && order[2] > order[1]);
            Assert.DoesNotContain("Orientation=\"Horizontal\"", block);
            Assert.DoesNotContain("WrapPanel", block);
            Assert.DoesNotContain("UniformGrid", block);
            Assert.Equal(3, Regex.Matches(block, "Style=\"\\{StaticResource ColBtn\\}\"").Count);
            Assert.Equal(3, Regex.Matches(block, "HorizontalAlignment=\"Stretch\"").Count);
            Assert.Equal(2, Regex.Matches(block, "Margin=\"0,0,0,4\"").Count);
            Assert.Equal(1, Regex.Matches(block, "Margin=\"0\"").Count);
            Assert.Contains("Command=\"{Binding UpdateProfileCommand}\"", block);
            Assert.Contains("IsEnabled=\"{Binding CanUpdateProfile}\"", block);
            Assert.Contains("Command=\"{Binding SaveAsNewProfileCommand}\"", block);
            Assert.Contains("Click=\"ExportConfig_Click\"", block);
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            foreach (var k in Keys) Assert.Equal(1, Regex.Matches(x, Regex.Escape(k)).Count);
        }

        [Fact]
        public void The_one_row_style_and_grid_are_gone_and_ColBtn_has_no_max_width()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            Assert.DoesNotContain("ColBtnFill", x);
            Assert.DoesNotContain("<UniformGrid", x);
            var colBtn = Regex.Match(x, "<Style x:Key=\"ColBtn\".*?</Style>", RegexOptions.Singleline).Value;
            Assert.DoesNotContain("MaxWidth", colBtn);
            Assert.Contains("MinHeight\" Value=\"24\"", colBtn);
            Assert.Contains("TextWrapping=\"Wrap\"", colBtn);   // wrapping stays as a fallback
            Assert.Contains("TextAlignment=\"Center\"", colBtn);
        }

        [Fact]
        public void Strings_and_commands_are_unchanged_and_the_column_stays_opaque_250_wide()
        {
            var x = Src("ScnLauncher", "Views", "ShellWindow.xaml");
            var tag = Regex.Match(x, "<Border x:Name=\"SettingsRow\"[^>]*>", RegexOptions.Singleline).Value;
            Assert.Contains("Background=\"#FF2A2A2A\"", tag);
            Assert.Contains("Width=\"250\"", tag);
            Assert.Contains("ScrollViewer", x);
        }

        [Fact]
        public void Version_changelog_history_readmes_and_setup_say_3_10_1_0()
        {
            var props = Src("Directory.Build.props");
            Assert.Contains("<AssemblyVersion>" + TestVersion.Current + "</AssemblyVersion>", props);
            Assert.Contains("<FileVersion>" + TestVersion.Current + "</FileVersion>", props);
            Assert.Contains("<Version>" + TestVersion.Current + "</Version>", props);
            Assert.Contains("#define MyAppExpectedVersion \"" + TestVersion.Current + "\"", Src("Setup", "ScnLauncher_setup.iss"));
            var ch = Src("CHANGES.md");
            Assert.True(ch.IndexOf("## 3.10.1.0", StringComparison.Ordinal) >= 0);
            Assert.True(ch.IndexOf("## 3.10.1.0", StringComparison.Ordinal) < ch.IndexOf("## 3.10.0.0", StringComparison.Ordinal));
            Assert.Contains("BL-053", ch);
            var hist = Src("Setup", "history.txt");
            Assert.True(hist.IndexOf("3.10.1.0 - ", StringComparison.Ordinal) < hist.IndexOf("3.10.0.0 - ", StringComparison.Ordinal));
            Assert.Contains("stacked", Src("README.md"));
            Assert.Contains("stacked", Src("ScnLauncher", "README.md"));
        }

        [Theory]
        [InlineData("en")] [InlineData("fr")] [InlineData("de")] [InlineData("es")] [InlineData("it")] [InlineData("pt")]
        [InlineData("nl")] [InlineData("pl")] [InlineData("ru")] [InlineData("ja")] [InlineData("zh")]
        public void Help_says_the_buttons_are_stacked_and_no_longer_one_row(string c)
        {
            var a = Src("ScnLauncher", "Help", "help." + c + ".html");
            Assert.Equal(a, Src("docs", "help." + c + ".html"));
            Assert.Contains("3.10.1", a);
            foreach (var old in new[] { "share one row", "tiennent sur une seule ligne", "stehen in einer Zeile", "van en una sola fila", "stanno su un'unica riga", "ficam numa única linha", "staan op één rij", "mieszczą się w jednym rzędzie", "стоят в одном ряду", "1 行に並び", "排在同一行" })
                Assert.DoesNotContain(old, a);
            Assert.Matches(new Regex("<footer>[^<]*2026-12-(12|17)"), a);
        }
    }
}