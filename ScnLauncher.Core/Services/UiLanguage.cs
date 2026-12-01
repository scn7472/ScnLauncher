using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.4.2 language rule (30 Nov 2026): no in-app picker. The UI follows the Windows display language
    /// (CurrentUICulture) and falls back to English when ScnLauncher has no translation for it;
    /// <c>--lang &lt;code&gt;</c> forces a language (case-insensitive); an unknown code = English + warning.
    /// </summary>
    public static class UiLanguage
    {
        /// <summary>Codes accepted by <c>--lang</c>: the nine standard codes plus the extra languages ScnLauncher ships (nl, pl, zh).</summary>
        public static readonly IReadOnlyList<string> Codes = new[] { "en", "fr", "de", "it", "es", "pt", "zh-Hans", "ja", "ru", "nl", "pl", "zh" };

        /// <summary>Languages with a translation in ScnLauncher (resx + help). zh-Hans uses the zh files. ru added in 3.5.0.0.</summary>
        public static readonly IReadOnlyList<string> Translated = new[] { "en", "fr", "de", "it", "es", "pt", "zh", "ja", "ru", "nl", "pl" };

        /// <summary>Canonical code (case-insensitive, '_' accepted for '-'), or null when unknown.</summary>
        public static string? Parse(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            var c = code!.Trim().Replace('_', '-');
            foreach (var k in Codes)
                if (string.Equals(k, c, StringComparison.OrdinalIgnoreCase)) return k;
            return null;
        }

        static bool IsTranslated(CultureInfo culture)
        {
            for (var c = culture; c != null && !string.IsNullOrEmpty(c.Name); c = c.Parent)
                foreach (var k in Translated)
                    if (string.Equals(k, c.Name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// UI culture to use: <paramref name="forced"/> (the --lang value, null when absent) when known, else English
        /// with a <paramref name="warning"/>; without --lang the Windows UI culture when translated, else English.
        /// A known code without translation (ru) also gives English, without warning.
        /// </summary>
        public static CultureInfo Resolve(string? forced, CultureInfo windowsUiCulture, out string? warning)
        {
            warning = null;
            var english = CultureInfo.GetCultureInfo("en");
            if (forced != null)
            {
                var k = Parse(forced);
                if (k == null)
                {
                    warning = "Unknown language code '" + forced + "': English is used. Supported: " + string.Join(", ", Codes) + ".";
                    return english;
                }
                var c = CultureInfo.GetCultureInfo(k);
                return IsTranslated(c) ? c : english;
            }
            return IsTranslated(windowsUiCulture) ? windowsUiCulture : english;
        }
    }
}
