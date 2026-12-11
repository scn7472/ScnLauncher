using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.10.0.0: live Edit-mode background, opaque column, one row of buttons, title bar, resources, help, installer include (text checks; the WPF code is not loaded).</summary>
    public sealed class Release310Tests
    {
        static string Root()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        static string Src(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray()), Encoding.UTF8);

        static string Xaml() => Src("ScnLauncher", "Views", "ShellWindow.xaml");

        public static IEnumerable<object[]> AllCodes() => new[] { "", "fr", "de", "es", "it", "pt", "nl", "pl", "ru", "ja", "zh" }.Select(c => new object[] { c });

        // ---------- BL-045 live background ----------

        [Fact]
        public void Edit_mode_uses_the_background_colour_and_opacity_like_normal_mode()
        {
            var cs = Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");
            var start = cs.IndexOf("void ApplyChrome()", StringComparison.Ordinal);
            var end = cs.IndexOf("void WindowColor_Click", StringComparison.Ordinal);
            Assert.True(start > 0 && end > start);
            var body = cs.Substring(start, end - start);
            var edit = body.Substring(0, body.IndexOf("else", StringComparison.Ordinal));
            Assert.Contains("ColorText.ToBrush(_vm.BackgroundColor, _vm.BackgroundOpacity)", edit);
            Assert.DoesNotContain("0x55", body);
            Assert.DoesNotContain("55202020", body);
            Assert.Contains("Chrome.BorderBrush = Brushes.White;", edit);
            Assert.Contains("new Thickness(2)", edit);
            Assert.Contains("GroupsHost.Margin = new Thickness(0)", edit);
            Assert.Equal(2, Regex.Matches(body, Regex.Escape("ColorText.ToBrush(_vm.BackgroundColor, _vm.BackgroundOpacity)")).Count);
            // one path only: the PropertyChanged hook calls ApplyChrome for all three properties
            Assert.Equal(1, Regex.Matches(cs, "nameof\\(ShellViewModel\\.BackgroundOpacity\\)").Count);
        }

        // ---------- opaque column, one row of buttons ----------

        [Fact]
        public void Settings_column_is_opaque_250_wide_with_no_reset_or_cancel()
        {
            var x = Xaml();
            Assert.DoesNotContain("#CC2A2A2A", x);
            var tag = Regex.Match(x, "<Border x:Name=\"SettingsRow\"[^>]*>", RegexOptions.Singleline).Value;
            Assert.Contains("Background=\"#FF2A2A2A\"", tag);
            Assert.Contains("Width=\"250\"", tag);
            Assert.DoesNotContain("ButtonReset", x);
            Assert.DoesNotContain("ButtonCancel", x);
        }

        [Fact]
        public void The_three_bottom_buttons_are_in_one_uniform_row()
        {
            var x = Xaml();
            var i = x.IndexOf("<UniformGrid Rows=\"1\" Columns=\"3\"", StringComparison.Ordinal);
            Assert.True(i > 0);
            var j = x.IndexOf("</UniformGrid>", i, StringComparison.Ordinal);
            var block = x.Substring(i, j - i);
            Assert.DoesNotContain("WrapPanel", block);
            var order = new[] { "Resources.ButtonUpdateProfile", "Resources.ButtonSaveAsNewProfile", "Resources.ButtonExportConfig" }.Select(k => block.IndexOf(k, StringComparison.Ordinal)).ToArray();
            Assert.True(order[0] > 0 && order[1] > order[0] && order[2] > order[1]);
            Assert.Equal(3, Regex.Matches(block, "Style=\"\\{StaticResource ColBtnFill\\}\"").Count);
            Assert.Equal(2, Regex.Matches(block, "Margin=\"0,0,6,0\"").Count);
            Assert.Equal(1, Regex.Matches(block, "Margin=\"0\"").Count);
            // the buttons exist nowhere else
            foreach (var k in new[] { "Resources.ButtonUpdateProfile", "Resources.ButtonSaveAsNewProfile", "Resources.ButtonExportConfig" })
                Assert.Equal(1, Regex.Matches(x, Regex.Escape(k)).Count);
            Assert.Contains("Command=\"{Binding UpdateProfileCommand}\"", block);
            Assert.Contains("IsEnabled=\"{Binding CanUpdateProfile}\"", block);
            Assert.Contains("Click=\"ExportConfig_Click\"", block);
        }

        [Fact]
        public void ColBtnFill_is_based_on_ColBtn_declared_after_it_and_has_no_max_width()
        {
            var x = Xaml();
            var fill = Regex.Match(x, "<Style x:Key=\"ColBtnFill\".*?</Style>", RegexOptions.Singleline).Value;
            Assert.Contains("BasedOn=\"{StaticResource ColBtn}\"", fill);
            Assert.Contains("TextWrapping=\"Wrap\"", fill);
            Assert.Contains("TextAlignment=\"Center\"", fill);
            Assert.DoesNotContain("MaxWidth", fill);
            Assert.True(x.IndexOf("x:Key=\"ColBtn\"", StringComparison.Ordinal) < x.IndexOf("x:Key=\"ColBtnFill\"", StringComparison.Ordinal));
            Assert.True(x.IndexOf("x:Key=\"ColBtnFill\"", StringComparison.Ordinal) < x.IndexOf("<UniformGrid", StringComparison.Ordinal));
        }

        // ---------- BL-031 title bar ----------

        [Fact]
        public void Title_bar_is_one_text_block_with_the_lowercase_mode_then_the_file_suffix()
        {
            var x = Xaml();
            Assert.Contains("Text=\"{Binding EditBarTitle, Mode=OneWay}\"", x);
            Assert.DoesNotContain("LabelEditVersionFormat", x);
            Assert.DoesNotContain("Resources.LabelEditMode}", x);
            Assert.True(x.IndexOf("EditBarTitle", StringComparison.Ordinal) < x.IndexOf("ActiveConfigTitleSuffix", StringComparison.Ordinal));
            var vm = Src("ScnLauncher", "ViewModels", "ShellViewModel.cs");
            Assert.Contains("EditBarTitle", vm);
            Assert.Contains("LabelEditorModeLower", vm);
        }

        [Fact]
        public void Title_text_is_name_version_and_lowercase_mode_then_dash_file()
        {
            Assert.Equal("ScnLauncher v3.10.0.0 - editor mode", EditModeConfigTitle.Prefix("3.10.0.0", "editor mode"));
            var t = new EditModeConfigTitle(Path.Combine(Path.GetTempPath(), "test.json"));
            Assert.Equal("ScnLauncher v3.10.0.0 - mode éditeur - test.json", EditModeConfigTitle.Prefix("3.10.0.0", "mode éditeur") + t.Suffix);
            Assert.Equal("ScnLauncher v1 - x", EditModeConfigTitle.Prefix(" 1 ", " x "));
        }

        [Theory]
        [InlineData("", "editor mode")]
        [InlineData("fr", "mode éditeur")]
        [InlineData("de", "Bearbeitungsmodus")]
        [InlineData("es", "modo de edición")]
        [InlineData("it", "modalità modifica")]
        [InlineData("pt", "modo de edição")]
        [InlineData("nl", "bewerkingsmodus")]
        [InlineData("pl", "tryb edycji")]
        [InlineData("ru", "режим редактирования")]
        [InlineData("ja", "編集モード")]
        [InlineData("zh", "编辑模式")]
        public void LabelEditorModeLower_exists_in_every_language_and_the_designer(string code, string expected)
        {
            var file = code.Length == 0 ? "Resources.resx" : "Resources." + code + ".resx";
            var d = XDocument.Parse(Src("ScnLauncher", "Properties", file)).Root!.Elements("data")
                .ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);
            var v = d["LabelEditorModeLower"];
            Assert.Equal(expected, v);
            Assert.False(string.IsNullOrWhiteSpace(v));
            if (code != "ja" && code != "zh" && code != "de")   // German nouns keep their capital (the spec text is "Bearbeitungsmodus")
                Assert.Equal(v.ToLowerInvariant(), v);
            Assert.Contains("LabelEditorModeLower", Src("ScnLauncher", "Properties", "Resources.Designer.cs"));
        }

        // ---------- help ----------

        static readonly Dictionary<string, string> RemovedPhrase = new Dictionary<string, string>
        {
            { "", "(normal mode only)" }, { "fr", "(mode normal uniquement)" }, { "de", "(nur im Normalmodus)" }, { "es", "(solo en modo normal)" },
            { "it", "(solo in modalità normale)" }, { "pt", "(só no modo normal)" }, { "nl", "(alleen in normale modus)" }, { "pl", "(tylko w trybie normalnym)" },
            { "ru", "(только в обычном режиме)" }, { "ja", "（通常モードのみ）" }, { "zh", "（仅普通模式）" },
        };

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void Help_describes_3_10_in_every_language(string code)
        {
            var c = code.Length == 0 ? "en" : code;
            var a = Src("ScnLauncher", "Help", "help." + c + ".html");
            Assert.Equal(a, Src("docs", "help." + c + ".html"));
            Assert.DoesNotContain(RemovedPhrase[code], a);
            Assert.Contains("(3.10)</h2>", a);
            Assert.Contains("--agent-help", a);
            Assert.Contains("--if-missing", a);
            Assert.Contains("<code>--row</code>", a);
            Assert.Matches(new Regex("<footer>[^<]*2026-12-11"), a);
            var file = code.Length == 0 ? "Resources.resx" : "Resources." + code + ".resx";
            var mode = XDocument.Parse(Src("ScnLauncher", "Properties", file)).Root!.Elements("data").Single(e => (string)e.Attribute("name")! == "LabelEditorModeLower").Element("value")!.Value;
            Assert.Contains("ScnLauncher v&lt;", a);
            Assert.Contains(mode, a);
            // the new section sits before the screenshots
            Assert.True(a.IndexOf("(3.10)</h2>", StringComparison.Ordinal) < a.IndexOf("<figure", StringComparison.Ordinal));
        }

        // ---------- version, changelog ----------

        [Fact]
        public void Changelog_history_and_readmes_describe_3_10_0_0()
        {
            var ch = Src("CHANGES.md");
            Assert.True(ch.IndexOf("## 3.10.0.0", StringComparison.Ordinal) >= 0);
            Assert.True(ch.IndexOf("## 3.10.0.0", StringComparison.Ordinal) < ch.IndexOf("## 3.9.1.0", StringComparison.Ordinal));
            foreach (var bl in new[] { "BL-045", "BL-036", "BL-035", "BL-031" }) Assert.Contains(bl, ch);
            var hist = Src("Setup", "history.txt");
            Assert.True(hist.IndexOf("3.10.0.0 - ", StringComparison.Ordinal) < hist.IndexOf("3.9.1.0 - ", StringComparison.Ordinal));
            Assert.Contains("--agent-help", Src("README.md"));
            Assert.Contains("--if-missing", Src("ScnLauncher", "README.md"));
        }

        // ---------- installer include (ProjectTemplates layer, pending copy) ----------

        static string IncludePath() => Path.Combine(Root(), "Setup", "ProjectTemplates-pending", "setup", "includes", "AddToScnLauncher.iss");

        [Fact]
        public void Installer_include_has_bom_crlf_task_detection_call_and_ten_messages()
        {
            var path = IncludePath();
            Assert.True(File.Exists(path), "AddToScnLauncher.iss missing");
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "UTF-8 BOM");
            var text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
            Assert.False(text.IndexOf('\ufeff') >= 0);
            Assert.Equal(Regex.Matches(text, "\n").Count, Regex.Matches(text, "\r\n").Count); // CRLF only
            var iss = Src("Setup", "ScnLauncher_setup.iss");
            var appId = Regex.Match(iss, "AppId=\\{(\\{[0-9A-Fa-f-]+\\})").Groups[1].Value;
            Assert.Equal("{6B1E4C2A-3F8D-4A7B-9C51-2D7E8F0A4B63}", appId);
            Assert.Contains(appId + "_is1", text);
            Assert.Contains("RegQueryStringValue(HKCU", text);
            Assert.Contains("RegQueryStringValue(HKLM", text);
            Assert.Contains("InstallLocation", text);
            Assert.Contains("{localappdata}\\Programs\\ScnLauncher\\ScnLauncher.Cli.exe", text);
            Assert.Contains("FileExists", text);
            Assert.Contains("Name: \"addtoscnlauncher\"", text);
            Assert.Contains("Flags: unchecked", text);
            Assert.Contains("Check: ScnLauncherInstalled", text);
            Assert.Contains("{cm:AddToScnLauncher}", text);
            Assert.Contains("CurStepChanged", text);
            Assert.Contains("ssPostInstall", text);
            Assert.Contains("add-app --path", text);
            Assert.Contains("--if-missing --quiet", text);
            Assert.DoesNotContain("--config", text.Replace("without --config", ""));
            Assert.Contains("SW_HIDE, ewWaitUntilTerminated", text);
            Assert.Contains("Log('Add to ScnLauncher:", text);
            Assert.DoesNotContain("MsgBox", text);
            Assert.Contains("ScnLauncher.exe", text);
            Assert.Contains("the new entry may be lost if the window saves later", text);
            var expected = new Dictionary<string, string>
            {
                { "english", "Add to ScnLauncher" }, { "french", "Ajouter à ScnLauncher" }, { "german", "Zu ScnLauncher hinzufügen" },
                { "spanish", "Añadir a ScnLauncher" }, { "italian", "Aggiungi a ScnLauncher" }, { "portuguese", "Adicionar ao ScnLauncher" },
                { "dutch", "Toevoegen aan ScnLauncher" }, { "polish", "Dodaj do ScnLauncher" }, { "japanese", "ScnLauncher に追加" }, { "russian", "Добавить в ScnLauncher" },
            };
            foreach (var kv in expected) Assert.Contains(kv.Key + ".AddToScnLauncher=" + kv.Value + "\r\n", text);
        }

        [Fact]
        public void ScnLauncher_own_setup_does_not_include_the_piece()
        {
            Assert.DoesNotContain("AddToScnLauncher", Src("Setup", "ScnLauncher_setup.iss"));
        }
    }
}