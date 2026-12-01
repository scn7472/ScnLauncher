using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ScnLauncher.Models;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>--config rules (shared by both exes) and reference resolution. Culture set explicitly.</summary>
    public class CoreTests
    {
        public CoreTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        }

        [Fact]
        public void Gui_config_option_rules_are_unchanged()
        {
            Assert.True(StartupOptions.TryParse(new string[0], out var o, out _));
            Assert.Null(o.ConfigPath);
            Assert.True(StartupOptions.TryParse(new[] { "--config", "a.json" }, out o, out _));
            Assert.Equal(Path.GetFullPath("a.json"), o.ConfigPath);
            Assert.True(StartupOptions.TryParse(new[] { "--CONFIG=b.json" }, out o, out _));
            Assert.Equal(Path.GetFullPath("b.json"), o.ConfigPath);
            Assert.False(StartupOptions.TryParse(new[] { "--config" }, out _, out var e));
            Assert.Equal("--config needs a file path.", e);
            Assert.False(StartupOptions.TryParse(new[] { "--config", "--x" }, out _, out e));
            Assert.Equal("--config needs a file path.", e);
            Assert.False(StartupOptions.TryParse(new[] { "--config", "a", "--config", "b" }, out _, out e));
            Assert.Equal("--config can be given only once.", e);
            Assert.False(StartupOptions.TryParse(new[] { "list" }, out _, out e));
            Assert.Equal("Unknown argument: list", e);
        }

        [Fact]
        public void Cli_extracts_config_with_the_same_rules_and_keeps_the_rest()
        {
            Assert.True(StartupOptions.TryExtract(new[] { "list", "--Config=c.json", "--json" }, out var o, out var rest, out _));
            Assert.Equal(Path.GetFullPath("c.json"), o.ConfigPath);
            Assert.Equal(new[] { "list", "--json" }, rest);
            Assert.False(StartupOptions.TryExtract(new[] { "list", "--config" }, out _, out _, out var e));
            Assert.Equal("--config needs a file path.", e);
            Assert.False(StartupOptions.TryExtract(new[] { "--config", "a", "list", "--config=b" }, out _, out _, out e));
            Assert.Equal("--config can be given only once.", e);
        }

        static AppSettings Sample()
        {
            var s = new AppSettings();
            s.Groups.Add(new GroupDto { Id = "11111111-1111-1111-1111-111111111111", Name = "CAD", Apps = new List<AppDto> { new AppDto { Name = "Esprit", Path = @"C:\E\esprit.exe" }, new AppDto { Name = "Notes", Path = @"C:\W\notes.txt" } } });
            s.Groups.Add(new GroupDto { Id = "22222222-2222-2222-2222-222222222222", Name = "", Apps = new List<AppDto> { new AppDto { Name = "Notes", Path = @"C:\X\notes.txt" } } });
            s.Groups.Add(new GroupDto { Id = "33333333-3333-3333-3333-333333333333", Name = "cad", Apps = new List<AppDto>() });
            return s;
        }

        [Fact]
        public void Rows_resolve_by_id_name_position_and_row_n_fallback()
        {
            var s = Sample();
            Assert.Equal(RefStatus.Found, SettingsEditor.FindRow(s, "22222222-2222-2222-2222-222222222222", out var i, out _));
            Assert.Equal(1, i);
            Assert.Equal(RefStatus.Found, SettingsEditor.FindRow(s, "#3", out i, out _));
            Assert.Equal(2, i);
            Assert.Equal(RefStatus.Found, SettingsEditor.FindRow(s, "row 2", out i, out _));
            Assert.Equal(1, i);
            Assert.Equal(RefStatus.Ambiguous, SettingsEditor.FindRow(s, "CAD", out _, out var c));
            Assert.Equal(new[] { 0, 2 }, c);
            Assert.Equal(RefStatus.NotFound, SettingsEditor.FindRow(s, "#4", out _, out _));
            Assert.Equal(RefStatus.NotFound, SettingsEditor.FindRow(s, "nope", out _, out _));
        }

        [Fact]
        public void Apps_resolve_by_name_or_path_and_never_guess()
        {
            var s = Sample();
            Assert.Equal(RefStatus.Found, SettingsEditor.FindApp(s, "ESPRIT", null, out var a, out _));
            Assert.Equal(@"C:\E\esprit.exe", a!.App.Path);
            Assert.Equal(RefStatus.Ambiguous, SettingsEditor.FindApp(s, "notes", null, out _, out var c));
            Assert.Equal(2, c.Count);
            Assert.Equal(RefStatus.Found, SettingsEditor.FindApp(s, "notes", 1, out a, out _));
            Assert.Equal(@"C:\X\notes.txt", a!.App.Path);
            Assert.Equal(RefStatus.Found, SettingsEditor.FindApp(s, @"c:\w\NOTES.txt", null, out a, out _));
            Assert.Equal(1, a!.Index);
            Assert.Equal(RefStatus.NotFound, SettingsEditor.FindApp(s, "nope", null, out _, out _));
        }

        [Fact]
        public void New_settings_file_starts_at_50_percent_row_opacity_existing_files_keep_their_value()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-ro-tests", Guid.NewGuid().ToString("N"));
            try
            {
                var missing = Path.Combine(dir, "sub", "new.json");
                Assert.Equal(50, new SettingsStore(missing).Load().RowBackgroundOpacity);
                Assert.Equal(SettingsLoadResult.Ok, new SettingsStore(missing).TryLoadReadOnly(out var ro, out _));
                Assert.Equal(50, ro.RowBackgroundOpacity);
                Assert.Equal(SettingsLoadResult.Ok, new SettingsStore(missing).TryLoadStrict(out var st, out _));
                Assert.Equal(50, st.RowBackgroundOpacity);
                Assert.Equal(50, SettingsStore.NewFile().RowBackgroundOpacity);
                Assert.Equal(0, new AppSettings().RowBackgroundOpacity); // never in SetDefaults
                // 3.5.0.0: an unreadable default file also falls back to a new file (50 %), so the first empty row stays visible.
                var broken = Path.Combine(dir, "broken.json");
                Directory.CreateDirectory(dir);
                File.WriteAllText(broken, "not json");
                Assert.Equal(50, new SettingsStore(broken).Load().RowBackgroundOpacity);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            const string head = "{\"Groups\":[{\"Name\":\"A\",\"Apps\":[{\"Name\":\"x\",\"Path\":\"C:\\\\x.exe\"}]}]";
            Assert.Equal(10, SettingsStore.Parse(head + "}").RowBackgroundOpacity);
            Assert.Equal(10, SettingsStore.Parse(head + ",\"RowBackgroundOpacity\":0}").RowBackgroundOpacity);
            Assert.Equal(25, SettingsStore.Parse(head + ",\"RowBackgroundOpacity\":25}").RowBackgroundOpacity);
            Assert.Equal(10, SettingsStore.Parse(head + ",\"RowBackgroundOpacity\":5}").RowBackgroundOpacity);
            Assert.Equal(80, SettingsStore.Parse(head + ",\"RowBackgroundOpacity\":80}").RowBackgroundOpacity);
        }

        [Fact]
        public void Remove_row_drops_its_id_from_every_set()
        {
            var s = Sample();
            s.Profiles = new List<ProfileDto> { new ProfileDto { Name = "Stream", HiddenRowIds = new List<string> { "22222222-2222-2222-2222-222222222222", "x" } } };
            SettingsEditor.RemoveRow(s, 1);
            Assert.Equal(new[] { "x" }, s.Profiles[0].HiddenRowIds);
        }

        [Fact]
        public void Add_app_infers_kind_and_writes_it_only_for_folders_and_shell_items()
        {
            var row = new GroupDto { Apps = new List<AppDto>() };
            var f = SettingsEditor.AddApp(row, @"C:\nowhere\tool.exe", null, null, null);
            Assert.Equal("tool", f.Name);
            Assert.Null(f.Kind);
            var sh = SettingsEditor.AddApp(row, "shell:::{645FF040-5081-101B-9F08-00AA002F954E}", null, null, 0);
            Assert.Equal("Shell", sh.Kind);
            Assert.Same(sh, row.Apps[0]);
            var dir = SettingsEditor.AddApp(row, Path.GetTempPath(), "Temp", null, null);
            Assert.Equal("Folder", dir.Kind);
        }
    }
}
