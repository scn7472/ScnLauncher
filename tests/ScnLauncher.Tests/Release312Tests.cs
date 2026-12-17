using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.12.0.0: screen-safe position, close badge, empty-row hint, no resize grips (source and resource checks).</summary>
    public sealed class Release312Tests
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
        static string Code() => Src("ScnLauncher", "Views", "ShellWindow.xaml.cs");

        [Fact]
        public void Resize_grips_and_their_handlers_are_gone()
        {
            Assert.DoesNotContain("Resize_Down", Xaml());
            Assert.DoesNotContain("SizeNWSE", Xaml());
            Assert.DoesNotContain("Resize_Down", Code());
            Assert.DoesNotContain("_resizing", Code());
            Assert.Contains("ResizeMode=\"NoResize\"", Xaml());
            Assert.Contains("SizeToContent=\"WidthAndHeight\"", Xaml());
        }

        [Fact]
        public void Position_is_checked_at_start_and_on_display_changes()
        {
            var c = Code();
            Assert.Contains("SourceInitialized += (_, __) => EnsureOnScreen(initial: true);", c);
            Assert.Contains("EnsureOnScreen(initial: false)", c);
            Assert.Contains("WmDisplayChange = 0x007E", c);
            Assert.Contains("WmDpiChanged = 0x02E0", c);
            Assert.Contains("SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged", c);
            Assert.Contains("SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged", c);
        }

        [Fact]
        public void A_correction_is_not_saved_until_the_user_moves_the_window()
        {
            var c = Code();
            Assert.Contains("_saved.Correcting(", c);
            Assert.Contains("_saved.UserMoved();", c);
            Assert.Contains("public double TopForSave => _saved.Top(Top);", c);
            Assert.Contains("_vm.Top = TopForSave;", c);
            Assert.Contains("vm.Top = _window.TopForSave;", Src("ScnLauncher", "App.xaml.cs"));
        }

        [Fact]
        public void First_start_flag_comes_from_the_missing_settings_file()
        {
            var app = Src("ScnLauncher", "App.xaml.cs");
            Assert.Contains("firstRun = !File.Exists(_store.ActivePath)", app);
            Assert.Contains("new ShellWindow(vm) { FirstRun = firstRun }", app);
        }

        [Fact]
        public void Close_badge_is_in_the_top_right_corner_and_uses_the_exit_path()
        {
            var x = Xaml();
            Assert.Contains("x:Name=\"CloseBadge\"", x);
            Assert.Contains("Click=\"CloseBadge_Click\"", x);
            Assert.Contains("ToolTip=\"{x:Static props:Resources.MenuCloseInstance}\"", x);
            var c = Code();
            Assert.Contains("TimeSpan.FromMilliseconds(500)", c);
            Assert.Contains("const double CloseZoneDip = 24;", c);
            Assert.Contains("_vm.ExitCommand.Execute(null)", c);
            Assert.Contains("!_vm.IsEditMode", c);
        }

        [Fact]
        public void Tray_menu_says_close_this_instance()
        {
            Assert.Contains("new WinForms.ToolStripMenuItem(Lang.MenuCloseInstance)", Src("ScnLauncher", "Services", "TrayIcon.cs"));
        }

        [Fact]
        public void Empty_rows_show_the_drop_hint_and_an_empty_start_pulses()
        {
            var x = Xaml();
            Assert.Contains("Text=\"{x:Static props:Resources.HintDropAppHere}\"", x);
            Assert.Contains("Binding=\"{Binding Apps.Count}\" Value=\"0\"", x);
            Assert.Contains("DataContext.ShowEmptyHint", x);
            Assert.Contains("public bool ShowEmptyHint", Src("ScnLauncher", "ViewModels", "ShellViewModel.cs"));
            Assert.Contains("RepeatBehavior = new RepeatBehavior(3)", Code());
        }

        [Theory]
        [InlineData("", "Close this instance", "Drop an app here")]
        [InlineData("fr", "Fermer cette instance", "Déposez une application ici")]
        [InlineData("de", "Diese Instanz schließen", "App hier ablegen")]
        [InlineData("es", "Cerrar esta instancia", "Suelte una aplicación aquí")]
        [InlineData("it", "Chiudi questa istanza", "Rilascia qui un'applicazione")]
        [InlineData("pt", "Fechar esta instância", "Largue uma aplicação aqui")]
        [InlineData("nl", "Deze instantie sluiten", "Zet hier een app neer")]
        [InlineData("pl", "Zamknij tę instancję", "Upuść tutaj aplikację")]
        [InlineData("ru", "Закрыть этот экземпляр", "Перетащите сюда приложение")]
        [InlineData("ja", "このインスタンスを閉じる", "ここにアプリをドロップ")]
        [InlineData("zh", "关闭此实例", "将应用拖放到此处")]
        public void New_strings_exist_in_every_language(string code, string close, string hint)
        {
            var file = Path.Combine(Root(), "ScnLauncher", "Properties", "Resources" + (code.Length > 0 ? "." + code : "") + ".resx");
            var data = XDocument.Load(file).Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value"));
            Assert.Equal(close, data["MenuCloseInstance"]);
            Assert.Equal(hint, data["HintDropAppHere"]);
        }

        [Fact]
        public void Release_files_mention_3_12()
        {
            Assert.Contains("## 3.12.0.0", Src("CHANGES.md"));
            Assert.Contains("3.12.0.0", Src("Setup", "history.txt"));
        }
    }
}
