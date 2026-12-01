using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.4.1.0 help spec + 3.4.2.1 rule: translated credit, "&amp;bull;", links to the other languages, footer, no embedded image.
    /// 3.5.0.0: Russian page, UPPERCASE link labels, same pages published in docs/ for GitHub Pages.</summary>
    public class HelpFileTests
    {
        static readonly Dictionary<string, (string Credit, string Updated)> Expected = new Dictionary<string, (string, string)>
        {
            ["en"] = ("Developed by S. CROCHON with Grok", "Last updated: "),
            ["fr"] = ("Développé par S. CROCHON avec Grok", "Dernière mise à jour : "),
            ["de"] = ("Entwickelt von S. CROCHON mit Grok", "Zuletzt aktualisiert: "),
            ["es"] = ("Desarrollado por S. CROCHON con Grok", "Última actualización: "),
            ["it"] = ("Sviluppato da S. CROCHON con Grok", "Ultimo aggiornamento: "),
            ["pt"] = ("Desenvolvido por S. CROCHON com Grok", "Última atualização: "),
            ["zh"] = ("由 S. CROCHON 与 Grok 开发", "最后更新："),
            ["ja"] = ("S. CROCHON と Grok によって開発", "最終更新: "),
            ["nl"] = ("Ontwikkeld door S. CROCHON met Grok", "Laatst bijgewerkt: "),
            ["pl"] = ("Opracowane przez S. CROCHON z Grok", "Ostatnia aktualizacja: "),
            ["ru"] = ("Разработано S. CROCHON с Grok", "Последнее обновление: "),
        };

        static string HelpDir()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Help"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "ScnLauncher", "Help");
        }

        public static IEnumerable<object[]> Codes() => Expected.Keys.Select(c => new object[] { c });

        [Theory]
        [MemberData(nameof(Codes))]
        public void Credit_bullet_links_footer(string code)
        {
            var html = File.ReadAllText(Path.Combine(HelpDir(), "help." + code + ".html"), Encoding.UTF8);
            var (credit, updated) = Expected[code];
            Assert.Matches(new Regex("<p class=\"dev-by\"[^>]*>" + Regex.Escape(credit) + " &bull; <a href=\"help\\.[a-z]+\\.html\">"), html);
            var matches = Regex.Matches(html, "<a href=\"help\\.([a-z]+)\\.html\">([A-Za-z]+)</a>").Cast<Match>().ToList();
            Assert.All(matches, m => Assert.Equal(m.Groups[1].Value.ToUpperInvariant(), m.Groups[2].Value));
            var links = matches.Select(m => m.Groups[1].Value).ToList();
            Assert.Equal(Expected.Keys.Where(c => c != code).OrderBy(c => c, StringComparer.Ordinal), links);
            Assert.Matches(new Regex("<footer>" + Regex.Escape(updated) + "\\d{4}-\\d{2}-\\d{2}"), html);
            Assert.DoesNotContain("data:image", html);
            Assert.Contains("images/app-icon.png", html);
            Assert.True(File.Exists(Path.Combine(HelpDir(), "images", "app-icon.png")));
        }

        static string DocsDir() => Path.Combine(Directory.GetParent(Path.GetDirectoryName(HelpDir())!)!.FullName, "docs");

        [Fact]
        public void Every_help_language_has_a_page()
        {
            var pages = Directory.GetFiles(HelpDir(), "help.*.html").Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal);
            Assert.Equal(Expected.Keys.OrderBy(c => c, StringComparer.Ordinal).Select(c => "help." + c + ".html"), pages);
        }

        [Fact]
        public void Docs_folder_is_an_exact_copy_of_Help_for_GitHub_Pages()
        {
            var help = HelpDir();
            var docs = DocsDir();
            Assert.True(File.Exists(Path.Combine(docs, ".nojekyll")));
            var index = File.ReadAllText(Path.Combine(docs, "index.html"), Encoding.UTF8);
            Assert.Contains("help.en.html", index);
            foreach (var f in Directory.GetFiles(help, "*", SearchOption.AllDirectories))
            {
                var rel = f.Substring(help.Length + 1);
                var copy = Path.Combine(docs, rel);
                Assert.True(File.Exists(copy), "docs is missing " + rel);
                Assert.Equal(File.ReadAllBytes(f), File.ReadAllBytes(copy));
            }
        }
    }
}
