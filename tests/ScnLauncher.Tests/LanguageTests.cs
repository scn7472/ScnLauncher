using System.Globalization;
using ScnLauncher.Services;
using Xunit;

namespace ScnLauncher.Tests
{
    /// <summary>3.4.2 language rule: Windows display language, English fallback, --lang override. Cultures passed explicitly.</summary>
    public class LanguageTests
    {
        [Theory]
        [InlineData("en", "en")]
        [InlineData("FR", "fr")]
        [InlineData("De", "de")]
        [InlineData("IT", "it")]
        [InlineData("es", "es")]
        [InlineData("PT", "pt")]
        [InlineData("zh-hans", "zh-Hans")]
        [InlineData("ZH_HANS", "zh-Hans")]
        [InlineData("ja", "ja")]
        [InlineData("NL", "nl")]
        [InlineData("pl", "pl")]
        [InlineData("zh", "zh")]
        [InlineData("RU", "ru")]
        public void Lang_codes_are_case_insensitive(string code, string expected)
        {
            var c = UiLanguage.Resolve(code, CultureInfo.GetCultureInfo("en-US"), out var warning);
            Assert.Null(warning);
            Assert.Equal(expected, c.Name);
        }

        [Fact]
        public void Russian_is_translated_since_3_5()
        {
            var c = UiLanguage.Resolve("RU", CultureInfo.GetCultureInfo("fr-FR"), out var warning);
            Assert.Null(warning);
            Assert.Equal("ru", c.Name);
        }

        [Theory]
        [InlineData("xx")]
        [InlineData("sv")]
        [InlineData("klingon")]
        public void Unknown_code_means_english_with_a_warning(string code)
        {
            var c = UiLanguage.Resolve(code, CultureInfo.GetCultureInfo("fr-FR"), out var warning);
            Assert.Equal("en", c.Name);
            Assert.NotNull(warning);
            Assert.Contains(code, warning);
            Assert.Contains("English", warning);
        }

        [Theory]
        [InlineData("fr-FR", "fr-FR")]
        [InlineData("fr-CA", "fr-CA")]
        [InlineData("de-AT", "de-AT")]
        [InlineData("nl-BE", "nl-BE")]
        [InlineData("pl-PL", "pl-PL")]
        [InlineData("zh-CN", "zh-CN")]
        [InlineData("ja-JP", "ja-JP")]
        [InlineData("en-GB", "en-GB")]
        [InlineData("ru-RU", "ru-RU")]
        [InlineData("sv-SE", "en")]
        [InlineData("cs-CZ", "en")]
        public void Without_lang_the_windows_language_is_used_or_english(string windows, string expected)
        {
            var c = UiLanguage.Resolve(null, CultureInfo.GetCultureInfo(windows), out var warning);
            Assert.Null(warning);
            Assert.Equal(expected, c.Name);
        }

        [Fact]
        public void Gui_lang_option_rules()
        {
            Assert.True(StartupOptions.TryParse(new[] { "--lang", "fr" }, out var o, out _));
            Assert.Equal("fr", o.Language);
            Assert.Null(o.ConfigPath);
            Assert.True(StartupOptions.TryParse(new[] { "--LANG=Ja", "--config", "a.json" }, out o, out _));
            Assert.Equal("Ja", o.Language);
            Assert.NotNull(o.ConfigPath);
            Assert.True(StartupOptions.TryParse(new[] { "--lang", "xx" }, out o, out _));
            Assert.Equal("xx", o.Language);
            Assert.False(StartupOptions.TryParse(new[] { "--lang" }, out _, out var e));
            Assert.Equal("--lang needs a language code.", e);
            Assert.False(StartupOptions.TryParse(new[] { "--lang", "--config" }, out _, out e));
            Assert.Equal("--lang needs a language code.", e);
            Assert.False(StartupOptions.TryParse(new[] { "--lang", "fr", "--lang", "de" }, out _, out e));
            Assert.Equal("--lang can be given only once.", e);
            Assert.Contains("--lang <code>", StartupOptions.Usage);
        }

        [Fact]
        public void Cli_does_not_take_lang()
        {
            // The console exe stays English: --lang is left for its parser (unknown option = usage error).
            Assert.True(StartupOptions.TryExtract(new[] { "list", "--lang", "fr" }, out _, out var rest, out _));
            Assert.Equal(new[] { "list", "--lang", "fr" }, rest);
        }
    }
}
