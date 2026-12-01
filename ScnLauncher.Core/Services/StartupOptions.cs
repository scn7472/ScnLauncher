using System;
using System.IO;

namespace ScnLauncher.Services
{
    /// <summary>
    /// Command-line options (3.3). GUI exe: <c>--config &lt;file&gt;</c> and (3.4.2) <c>--lang &lt;code&gt;</c>.
    /// Kept isolated on purpose: a later version can replace the body of <see cref="TryParse"/>
    /// with System.CommandLine without touching the rest of the application.
    /// </summary>
    public sealed class StartupOptions
    {
        /// <summary>Short usage line (mentions only the options that exist).</summary>
        public const string Usage = "Usage: ScnLauncher.exe [--config <file>] [--lang <code>]";

        /// <summary>Hint shown with a usage error of the GUI exe (3.4).</summary>
        public const string CliHint = "For commands (list, add-app, remove-app, add-row, remove-row, use-set, launch), use ScnLauncher.Cli.exe.";

        /// <summary>Full path of the settings file given with <c>--config</c>, or null for the default file.</summary>
        public string? ConfigPath { get; private set; }

        /// <summary>Value given with <c>--lang</c> (as typed; see <see cref="UiLanguage.Resolve"/>), or null.</summary>
        public string? Language { get; private set; }

        /// <summary>
        /// Parses <paramref name="args"/>. Accepts <c>--config PATH</c> and <c>--config=PATH</c>
        /// (option name case-insensitive). A relative path is resolved against the current directory.
        /// Returns false with a short <paramref name="error"/> for a missing value, a repeated
        /// <c>--config</c>, an invalid path or any unknown argument.
        /// </summary>
        public static bool TryParse(string[] args, out StartupOptions options, out string error)
        {
            const string LangName = "--lang";
            // GUI exe: --config only; anything else is reported (3.4: the message points to ScnLauncher.Cli.exe).
            options = new StartupOptions();
            error = "";
            const string Name = "--config";
            for (int i = 0; i < (args?.Length ?? 0); i++)
            {
                var arg = args![i] ?? "";
                string? value;
                if (string.Equals(arg, Name, StringComparison.OrdinalIgnoreCase))
                    value = i + 1 < args.Length ? args[++i] : null;
                else if (arg.StartsWith(Name + "=", StringComparison.OrdinalIgnoreCase))
                    value = arg.Substring(Name.Length + 1);
                else if (string.Equals(arg, LangName, StringComparison.OrdinalIgnoreCase) || arg.StartsWith(LangName + "=", StringComparison.OrdinalIgnoreCase))
                {
                    // 3.4.2: --lang CODE / --lang=CODE, once; an unknown code is not an error (English + warning).
                    var code = arg.Length > LangName.Length ? arg.Substring(LangName.Length + 1) : (i + 1 < args.Length ? args[++i] : null);
                    if (options.Language != null) { error = "--lang can be given only once."; return false; }
                    if (string.IsNullOrWhiteSpace(code) || code!.StartsWith("--", StringComparison.Ordinal)) { error = "--lang needs a language code."; return false; }
                    options.Language = code.Trim();
                    continue;
                }
                else
                {
                    error = "Unknown argument: " + arg;
                    return false;
                }

                if (!TryAccept(options, value, out error)) return false;
            }
            return true;
        }

        /// <summary>
        /// The one implementation of the <c>--config</c> rules (3.3), shared by ScnLauncher.exe
        /// (<see cref="TryParse"/>) and ScnLauncher.Cli.exe (<see cref="TryExtract"/>, 3.4):
        /// given once, a value that does not start with "--", resolved to a full path.
        /// </summary>
        static bool TryAccept(StartupOptions options, string? value, out string error)
        {
            error = "";
            if (options.ConfigPath != null)
            {
                error = "--config can be given only once.";
                return false;
            }
            // A following option ("--...") is not taken as the file name.
            if (string.IsNullOrWhiteSpace(value) || value!.StartsWith("--", StringComparison.Ordinal))
            {
                error = "--config needs a file path.";
                return false;
            }
            try
            {
                options.ConfigPath = Path.GetFullPath(value!.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                error = "Invalid --config path: " + ex.Message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// For ScnLauncher.Cli.exe (3.4): takes <c>--config PATH</c> / <c>--config=PATH</c> (same rules as
        /// <see cref="TryParse"/>, anywhere on the line) out of <paramref name="args"/> and returns the other
        /// arguments in <paramref name="rest"/> for the command parser.
        /// </summary>
        public static bool TryExtract(string[] args, out StartupOptions options, out string[] rest, out string error)
        {
            options = new StartupOptions();
            error = "";
            const string Name = "--config";
            var others = new System.Collections.Generic.List<string>();
            rest = Array.Empty<string>();
            for (int i = 0; i < (args?.Length ?? 0); i++)
            {
                var arg = args![i] ?? "";
                string? value;
                if (string.Equals(arg, Name, StringComparison.OrdinalIgnoreCase))
                    value = i + 1 < args.Length ? args[++i] : null;
                else if (arg.StartsWith(Name + "=", StringComparison.OrdinalIgnoreCase))
                    value = arg.Substring(Name.Length + 1);
                else
                {
                    others.Add(arg);
                    continue;
                }
                if (!TryAccept(options, value, out error)) return false;
            }
            rest = others.ToArray();
            return true;
        }
    }
}
