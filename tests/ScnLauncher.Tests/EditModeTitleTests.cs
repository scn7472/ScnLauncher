using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.8.0.0: the configuration file name after "Edit mode" in the title bar (T1–T4).
    /// The view-model lives in the WPF project, so the rules are tested on <see cref="EditModeConfigTitle"/>
    /// (the object the view-model wraps) plus source checks of the XAML (ellipsis, tooltip, button dock).
    /// </summary>
    public sealed class EditModeTitleTests : IDisposable
    {
        readonly string _dir;

        public EditModeTitleTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-title-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        static string RepoDir(string sub)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", sub))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "ScnLauncher", sub);
        }

        // T1
        [Fact]
        public void Loaded_config_exposes_file_name_and_full_path_without_a_folder_part()
        {
            var file = Path.Combine(_dir, "My Configs", "my_config.json");
            var t = new EditModeConfigTitle(file);
            Assert.True(t.HasFile);
            Assert.Equal("my_config.json", t.FileName);
            Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), t.FileName);
            Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), t.FileName);
            Assert.Equal(Path.GetFullPath(file), t.FilePath);
            Assert.Equal(" - my_config.json", t.Suffix);
            Assert.StartsWith(" - ", t.Suffix, StringComparison.Ordinal);
        }

        [Fact]
        public void Default_settings_file_is_shown_as_settings_json()
        {
            var t = new EditModeConfigTitle(SettingsStore.DefaultPath);
            Assert.Equal("settings.json", t.FileName);
            Assert.Equal(Path.GetFullPath(SettingsStore.DefaultPath), t.FilePath);
        }

        [Fact]
        public void Unicode_and_spaces_in_the_file_name_are_kept()
        {
            var file = Path.Combine(_dir, "Atelier été", "日本語 ключ (2).json");
            var t = new EditModeConfigTitle(file);
            Assert.Equal("日本語 ключ (2).json", t.FileName);
            Assert.Equal(Path.GetFullPath(file), t.FilePath);
        }

        // T2
        [Fact]
        public void Name_and_path_update_after_switching_to_another_configuration()
        {
            var a = Path.Combine(_dir, "a.json");
            var b = Path.Combine(_dir, "other", "b.json");
            var t = new EditModeConfigTitle(a);
            Assert.Equal("a.json", t.FileName);
            t.SetPath(b);
            Assert.Equal("b.json", t.FileName);
            Assert.Equal(Path.GetFullPath(b), t.FilePath);
            Assert.Equal(" - b.json", t.Suffix);
            t.SetPath(a);
            Assert.Equal("a.json", t.FileName);
            Assert.Equal(Path.GetFullPath(a), t.FilePath);
        }

        // T3
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void No_file_hides_the_name_and_the_separator(string? path)
        {
            var t = new EditModeConfigTitle(path);
            Assert.False(t.HasFile);
            Assert.Equal("", t.FileName);
            Assert.Equal("", t.FilePath);
            Assert.Equal("", t.Suffix);
        }

        [Fact]
        public void Switching_to_no_file_clears_the_title()
        {
            var t = new EditModeConfigTitle(Path.Combine(_dir, "a.json"));
            Assert.True(t.HasFile);
            t.SetPath(null);
            Assert.False(t.HasFile);
            Assert.Equal("", t.Suffix);
        }

        [Fact]
        public void A_folder_path_with_no_file_name_shows_nothing()
        {
            var t = new EditModeConfigTitle("C:\\");
            Assert.False(t.HasFile);
            Assert.Equal("", t.Suffix);
        }

        // T4 — trimming is in XAML; the model keeps the full name
        [Fact]
        public void A_long_name_is_kept_in_full_by_the_model()
        {
            var name = new string('a', 120) + ".json";
            var t = new EditModeConfigTitle(Path.Combine(_dir, name));
            Assert.Equal(name, t.FileName);
            Assert.True(t.FileName.Length > 80);
        }

        static string Xaml() => EditUiXaml.Text(); // 3.13 beta: main window + Edit-mode panel

        [Fact]
        public void Title_bar_shows_the_file_name_after_Edit_mode_with_ellipsis_and_a_path_tooltip()
        {
            var x = Xaml();
            var edit = x.IndexOf("Text=\"{Binding EditBarTitle, Mode=OneWay}\"", StringComparison.Ordinal);
            var file = x.IndexOf("Text=\"{Binding ActiveConfigFileName, Mode=OneWay}\"", StringComparison.Ordinal);
            var buttons = x.IndexOf("DockPanel.Dock=\"Right\"", file, StringComparison.Ordinal);
            Assert.True(edit > 0 && file > edit);
            Assert.True(buttons > file); // 3.13 beta2: unified icon bar sits below title and filename
            Assert.Contains("TextTrimming=\"CharacterEllipsis\"", x);
            Assert.Contains("ToolTip=\"{Binding ActiveConfigFilePath}\"", x);
            Assert.Contains("ActiveConfigTitleVisibility", x);
        }

        [Fact]
        public void View_model_wraps_the_title_object_and_app_sets_the_path()
        {
            var root = Directory.GetParent(Path.GetDirectoryName(RepoDir("Views"))!)!.FullName;
            var vm = File.ReadAllText(Path.Combine(root, "ScnLauncher", "ViewModels", "ShellViewModel.cs"), Encoding.UTF8);
            Assert.Contains("EditModeConfigTitle", vm);
            Assert.Contains("ActiveConfigFileName", vm);
            Assert.Contains("ActiveConfigFilePath", vm);
            Assert.Contains("ActiveConfigTitleSuffix", vm);
            Assert.Contains("SetActiveConfigPath", vm);
            var app = File.ReadAllText(Path.Combine(root, "ScnLauncher", "App.xaml.cs"), Encoding.UTF8);
            Assert.Contains("SetActiveConfigPath", app);
        }

        [Fact]
        public void Version_is_3_10_1_0_in_Directory_Build_props_and_in_the_installer_script()
        {
            var root = Directory.GetParent(Path.GetDirectoryName(RepoDir("Help"))!)!.FullName;
            var props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"), Encoding.UTF8);
            Assert.Contains("<AssemblyVersion>" + TestVersion.Current + "</AssemblyVersion>", props);
            Assert.Contains("<FileVersion>" + TestVersion.Current + "</FileVersion>", props);
            Assert.Contains("<Version>" + TestVersion.Informational + "</Version>", props);
            var iss = File.ReadAllText(Path.Combine(root, "Setup", "ScnLauncher_setup.iss"), Encoding.UTF8);
            Assert.Contains("#define MyAppExpectedVersion \"" + TestVersion.Current + "\"", iss);
        }
    }
}
