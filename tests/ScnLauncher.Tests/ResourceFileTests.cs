using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.5.0.0: every translated resx (ru included) has exactly the keys of the English Resources.resx, each with a non-empty value.</summary>
    public class ResourceFileTests
    {
        static string PropertiesDir()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ScnLauncher", "Properties"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "ScnLauncher", "Properties");
        }

        static string[] Keys(string file, out string[] empty)
        {
            var data = XDocument.Load(file).Root!.Elements("data").ToList();
            empty = data.Where(d => string.IsNullOrWhiteSpace((string?)d.Element("value"))).Select(d => (string)d.Attribute("name")!).ToArray();
            return data.Select(d => (string)d.Attribute("name")!).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        }

        [Theory]
        [InlineData("fr")] [InlineData("de")] [InlineData("es")] [InlineData("it")] [InlineData("pt")]
        [InlineData("nl")] [InlineData("pl")] [InlineData("ja")] [InlineData("zh")] [InlineData("ru")]
        public void Translation_has_every_english_key(string code)
        {
            var en = Keys(Path.Combine(PropertiesDir(), "Resources.resx"), out _);
            var tr = Keys(Path.Combine(PropertiesDir(), "Resources." + code + ".resx"), out var empty);
            Assert.Equal(en, tr);
            Assert.Empty(empty);
        }
    }
}
