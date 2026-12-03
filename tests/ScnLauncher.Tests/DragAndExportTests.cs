using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using ScnLauncher.Models;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>
    /// 3.6.1.0: drag payload between ScnLauncher windows (UTF-8 JSON), drop-marker cleanup, export file name
    /// from the first visible row, "Start the new configuration" arguments and strings.
    /// Temp folders only (%TEMP%\ScnLauncher-drag-tests\{guid}).
    /// </summary>
    public sealed class DragAndExportTests : IDisposable
    {
        readonly string _dir;

        public DragAndExportTests()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _dir = Path.Combine(Path.GetTempPath(), "ScnLauncher-drag-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        static readonly string Other = Guid.NewGuid().ToString("N");

        // ---- Drag payload ----

        [Fact]
        public void Payload_round_trips_as_utf8_json_through_bytes_stream_and_string()
        {
            var dto = new AppDto { Name = "Café 日本 Écran", Path = @"C:\Outils\Été\app.exe" };
            var bytes = AppDragPayload.ToUtf8(dto, Other);
            var text = Encoding.UTF8.GetString(bytes);
            Assert.Contains("\"Version\":1", text);
            Assert.Contains(Other, text);
            Assert.DoesNotContain("\0", text);

            foreach (var data in new object[] { bytes, new MemoryStream(bytes), text })
            {
                Assert.True(AppDragPayload.TryRead(data, out var p));
                Assert.Equal(dto.Name, p.App!.Name);
                Assert.Equal(dto.Path, p.App.Path);
                Assert.Null(p.App.Kind);
                Assert.Equal(Other, p.Instance);
                Assert.False(p.IsFromThisProcess);
            }

            var folder = AppDragPayload.ToUtf8(new AppDto { Name = "Docs", Path = @"C:\Docs", Kind = "Folder" }, AppDragPayload.ProcessInstance);
            Assert.True(AppDragPayload.TryRead(folder, out var own));
            Assert.Equal("Folder", own.App!.Kind);
            Assert.True(own.IsFromThisProcess);
        }

        [Fact]
        public void Payload_padded_with_nuls_or_with_a_bom_is_accepted()
        {
            var bytes = AppDragPayload.ToUtf8(new AppDto { Name = "n", Path = @"C:\n.exe" }, Other);
            var padded = bytes.Concat(new byte[64]).ToArray(); // HGLOBAL rounding
            Assert.True(AppDragPayload.TryRead(new MemoryStream(padded), out var p1));
            Assert.Equal(@"C:\n.exe", p1.App!.Path);
            var bom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(bytes).ToArray();
            Assert.True(AppDragPayload.TryRead(bom, out _));
        }

        [Fact]
        public void Foreign_or_malformed_drag_data_is_refused_without_throwing()
        {
            string J(string s) => s;
            var bad = new object?[]
            {
                null, 42, new object(), new byte[0], new MemoryStream(), new byte[] { 0, 1, 2, 3 }, new byte[] { 0xFF, 0xFE, 0x00, 0x41 },
                "", "not json", "{", "{}", "[]", "null",
                J("{\"Version\":2,\"Instance\":\"x\",\"App\":{\"Name\":\"n\",\"Path\":\"C:\\\\n.exe\"}}"),
                J("{\"Version\":1,\"Instance\":\"x\"}"),
                J("{\"Version\":1,\"App\":{\"Name\":\"n\",\"Path\":\"C:\\\\n.exe\"}}"),
                J("{\"Version\":1,\"Instance\":\"x\",\"App\":{\"Name\":\"n\",\"Path\":\"   \"}}"),
                J("{\"Version\":1,\"Instance\":\"x\",\"App\":{\"Name\":\"n\",\"Path\":\"C:\\\\a\\u0007b.exe\"}}"),
                J("{\"Version\":\"one\",\"Instance\":\"x\",\"App\":{\"Path\":\"C:\\\\n.exe\"}}"),
                new string('x', AppDragPayload.MaxBytes + 1),
                new byte[AppDragPayload.MaxBytes + 1],
                new MemoryStream(Encoding.UTF8.GetBytes("{\"Version\":1,\"Instance\":\"x\",\"App\":{\"Path\":\"C:\\\\n.exe\",\"Name\":\"" + new string('a', AppDragPayload.MaxBytes) + "\"}}")),
            };
            foreach (var data in bad) Assert.False(AppDragPayload.TryRead(data, out _));

            // Unknown kinds are dropped (inferred from the path later), not trusted.
            Assert.True(AppDragPayload.TryRead("{\"Version\":1,\"Instance\":\"x\",\"App\":{\"Name\":\" n \",\"Path\":\" C:\\\\n.exe \",\"Kind\":\"Evil\"}}", out var p));
            Assert.Null(p.App!.Kind);
            Assert.Equal(@"C:\n.exe", p.App.Path);
            Assert.Equal("n", p.App.Name);
        }

        [Fact]
        public void Row_drag_marker_is_recognized_only_for_this_process()
        {
            var own = AppDragPayload.RowMarker(AppDragPayload.ProcessInstance);
            Assert.True(AppDragPayload.IsOwnRowMarker(own));
            Assert.True(AppDragPayload.IsOwnRowMarker(new MemoryStream(own.Concat(new byte[16]).ToArray())));
            Assert.False(AppDragPayload.IsOwnRowMarker(AppDragPayload.RowMarker(Other)));
            foreach (var bad in new object?[] { null, 7, "", new byte[0], new MemoryStream(new byte[4096]), new object() })
                Assert.False(AppDragPayload.IsOwnRowMarker(bad));
        }

        // ---- Drop-position marker cleanup ----

        [Fact]
        public void Marker_is_cleared_after_leaving_but_not_when_moving_onto_a_child()
        {
            var m = new DropMarkerTracker();
            m.Shown();
            var t1 = m.DragLeave();
            m.DragOver();                 // entered a child element of the same row
            Assert.False(m.LeaveElapsed(t1));
            Assert.True(m.IsVisible);
            var t2 = m.DragLeave();       // really left
            Assert.True(m.LeaveElapsed(t2));
            Assert.False(m.IsVisible);
        }

        [Fact]
        public void Marker_is_always_cleared_on_drop_and_when_the_own_drag_ends()
        {
            var m = new DropMarkerTracker();
            m.Shown();
            Assert.True(m.Drop());
            Assert.False(m.IsVisible);
            Assert.True(m.Drop()); // even with nothing shown (drop of foreign or broken data)
            m.Shown();
            Assert.True(m.DragSourceEnded());
            Assert.False(m.IsVisible);
        }

        [Fact]
        public void Stray_marker_from_an_aborted_cross_window_drag_is_cleared_by_deactivation_or_mouse_move()
        {
            var m = new DropMarkerTracker();
            m.Shown();                                     // gap shown for a drag from another window...
            Assert.False(m.MouseMove(dragSourceActive: true)); // own drag running: keep it
            Assert.True(m.IsVisible);
            Assert.True(m.MouseMove(dragSourceActive: false)); // ...whose source died: first mouse move clears it
            Assert.False(m.IsVisible);
            Assert.False(m.MouseMove(false));              // nothing shown: nothing to do

            m.Shown();
            Assert.True(m.Deactivated());
            Assert.False(m.IsVisible);
            Assert.False(m.Deactivated());

            m.Shown();
            var t = m.DragLeave();
            Assert.True(m.Drop());
            Assert.True(m.LeaveElapsed(t) || !m.IsVisible); // a late leave timer is harmless
            Assert.False(m.IsVisible);
        }

        // ---- Export: proposed file name ----

        [Theory]
        [InlineData("Tools", "Tools.json")]
        [InlineData("  CAD 2026  ", "CAD 2026.json")]
        [InlineData("Café Été", "Café Été.json")]
        [InlineData("日本語の行", "日本語の行.json")]
        [InlineData("Ряд 1", "Ряд 1.json")]
        [InlineData("a/b:c*?", "a_b_c__.json")]
        [InlineData("x<y>z|\"w\\", "x_y_z__w_.json")]
        [InlineData(" ..name.. ", "name.json")]
        [InlineData("v1.2", "v1.2.json")]
        [InlineData("CON", "CON_.json")]
        [InlineData("con", "con_.json")]
        [InlineData("Nul", "Nul_.json")]
        [InlineData("LPT9", "LPT9_.json")]
        [InlineData("COM1", "COM1_.json")]
        [InlineData("con.backup", "con_.backup.json")]
        [InlineData("Console", "Console.json")]
        [InlineData("COM10", "COM10.json")]
        public void Row_name_becomes_a_safe_file_name(string row, string expected)
        {
            Assert.Equal(expected, ExportRules.SuggestedFileName(row));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("...")]
        [InlineData("???")]
        [InlineData(" . / . ")]
        public void Unusable_row_names_give_no_proposal(string? row)
        {
            Assert.Null(ExportRules.SuggestedFileName(row));
        }

        [Fact]
        public void Long_row_names_are_cut()
        {
            var name = ExportRules.SuggestedFileName(new string('a', 300) + "b");
            Assert.Equal(ExportRules.MaxSuggestedNameLength + 5, name!.Length);
            Assert.EndsWith(".json", name);
        }

        [Fact]
        public void Proposed_path_uses_the_row_name_made_free_else_the_usual_name()
        {
            Assert.Equal(Path.Combine(_dir, "Tools.json"), ExportRules.SuggestedExportPath(_dir, "Tools", "settings.json"));
            File.WriteAllText(Path.Combine(_dir, "Tools.json"), "{}");
            Assert.Equal(Path.Combine(_dir, "Tools (2).json"), ExportRules.SuggestedExportPath(_dir, "Tools", "settings.json"));
            File.WriteAllText(Path.Combine(_dir, "Tools (2).json"), "{}");
            Assert.Equal(Path.Combine(_dir, "tools (3).json"), ExportRules.SuggestedExportPath(_dir, "tools", "settings.json")); // collision check ignores case

            // Unnamed first visible row: the usual name, made free.
            Assert.Equal(Path.Combine(_dir, "settings.json"), ExportRules.SuggestedExportPath(_dir, null, "settings.json"));
            File.WriteAllText(Path.Combine(_dir, "settings.json"), "{}");
            Assert.Equal(Path.Combine(_dir, "settings (2).json"), ExportRules.SuggestedExportPath(_dir, "  ", "settings.json"));
            Assert.Equal(Path.Combine(_dir, "settings (2).json"), ExportRules.SuggestedExportPath(_dir, "???", "settings.json"));
        }

        // ---- Start the new configuration ----

        [Fact]
        public void Launch_arguments_always_quote_the_config_path()
        {
            Assert.Equal("--config \"C:\\L\\My Work.json\"", ExportRules.LaunchArguments(@"C:\L\My Work.json"));
            Assert.Equal("--config \"C:\\L\\Café (2).json\"", ExportRules.LaunchArguments(@"C:\L\Café (2).json"));
            Assert.True(StartupOptions.TryParse(new[] { "--config", @"C:\L\My Work.json" }, out var o, out _));
            Assert.Equal(@"C:\L\My Work.json", o.ConfigPath);
        }

        static string PropertiesDir()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Properties"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "ScnLauncher", "Properties");
        }

        [Theory]
        [InlineData("")] [InlineData("fr")] [InlineData("de")] [InlineData("es")] [InlineData("it")] [InlineData("pt")]
        [InlineData("nl")] [InlineData("pl")] [InlineData("ja")] [InlineData("zh")] [InlineData("ru")]
        public void Start_button_and_its_error_are_translated(string code)
        {
            var file = Path.Combine(PropertiesDir(), code.Length == 0 ? "Resources.resx" : "Resources." + code + ".resx");
            var data = XDocument.Load(file).Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value"));
            Assert.False(string.IsNullOrWhiteSpace(data["ButtonStartNewConfig"]));
            var msg = data["MsgStartNewConfigFailedFormat"]!;
            Assert.Contains("{0}", msg);
            Assert.Contains("{1}", msg);
            Assert.Equal("{0}|{1}", string.Join("|", System.Text.RegularExpressions.Regex.Matches(msg, @"\{\d\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value)));
            if (code.Length == 0) Assert.Equal("Start the new configuration", data["ButtonStartNewConfig"]);
        }
    }
}
