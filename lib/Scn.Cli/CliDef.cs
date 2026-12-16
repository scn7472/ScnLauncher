using System;
using System.Collections.Generic;
using System.Linq;

namespace Scn.Cli
{
    /// <summary>Who an option or command is for: <see cref="User"/> items appear in every help; <see cref="Dev"/> items are hidden from <c>--help</c> and shown in <c>--help all</c> and <c>--help json</c>.</summary>
    public enum Audience { User, Dev }

    /// <summary>One option or positional argument (name starting with '&lt;' = positional). Types: string, int, bool, path, enum, date.</summary>
    public sealed class OptionDef
    {
        public OptionDef(string name, string type, string description, bool required = false, string? defaultValue = null, params string[] allowed)
            : this(name, type, description, required, defaultValue, Audience.User, allowed) { }

        /// <summary>Same, with the audience (0.10.0).</summary>
        public OptionDef(string name, string type, string description, bool required, string? defaultValue, Audience audience, params string[] allowed)
        { Name = name; Type = type; Description = description; Required = required; Default = defaultValue; Allowed = allowed; Audience = audience; }

        /// <summary>Same as the first constructor, with the audience (0.10.0). Use it when there are no allowed values.</summary>
        public static OptionDef For(Audience audience, string name, string type, string description, bool required = false, string? defaultValue = null, params string[] allowed)
            => new OptionDef(name, type, description, required, defaultValue, audience, allowed);

        public string Name { get; }
        public string Type { get; }
        public string Description { get; }
        public bool Required { get; }
        public string? Default { get; }
        public IReadOnlyList<string> Allowed { get; }
        public Audience Audience { get; }
        public bool IsPositional => Name.StartsWith("<", StringComparison.Ordinal);
    }

    /// <summary>An input or output format with one minimal valid example (kind: md, json or text). A test parses each example with the real reader.</summary>
    public sealed class FormatDef
    {
        public FormatDef(string title, string kind, string example) { Title = title; Kind = kind; Example = example; }
        public string Title { get; }
        public string Kind { get; }
        public string Example { get; }
    }

    public sealed class ExitCodeDef
    {
        public ExitCodeDef(int code, string meaning) { Code = code; Meaning = meaning; }
        public int Code { get; }
        public string Meaning { get; }
    }

    public sealed class CommandDef
    {
        public CommandDef(string name, string usage, string summary, IEnumerable<OptionDef> options, IEnumerable<FormatDef> formats, IEnumerable<string> mistakes)
            : this(name, usage, summary, options, formats, mistakes, Audience.User) { }

        /// <summary>Same, with the audience of the whole command (0.10.0).</summary>
        public CommandDef(string name, string usage, string summary, IEnumerable<OptionDef> options, IEnumerable<FormatDef> formats, IEnumerable<string> mistakes, Audience audience)
        { Name = name; Usage = usage; Summary = summary; Options = options.ToList(); Formats = formats.ToList(); Mistakes = mistakes.ToList(); Audience = audience; }

        public string Name { get; }
        public string Usage { get; }
        public string Summary { get; }
        public IReadOnlyList<OptionDef> Options { get; }
        public IReadOnlyList<FormatDef> Formats { get; }
        public IReadOnlyList<string> Mistakes { get; }
        public Audience Audience { get; }
    }

    /// <summary>The CLI defined once: drives the parser and the three help outputs (<c>--help</c>, <c>--help all</c>, <c>--help json</c>).</summary>
    public sealed class CliDef
    {
        public CliDef(string exe, string version, string purpose, IEnumerable<CommandDef> commands, IEnumerable<OptionDef> globalOptions,
            IEnumerable<ExitCodeDef> exitCodes, IEnumerable<FormatDef> formats, IEnumerable<string> mistakes)
            : this(exe, version, purpose, commands, globalOptions, exitCodes, formats, mistakes, DefaultFormatsNote) { }

        /// <summary>Same, with the note printed at the top of FORMATS (null = no note). Added in 0.5.0 for CLIs that do not use the middle dot.</summary>
        public CliDef(string exe, string version, string purpose, IEnumerable<CommandDef> commands, IEnumerable<OptionDef> globalOptions,
            IEnumerable<ExitCodeDef> exitCodes, IEnumerable<FormatDef> formats, IEnumerable<string> mistakes, string? formatsNote)
        {
            Exe = exe; Version = version; Purpose = purpose; Commands = commands.ToList();
            GlobalOptions = WithHelpOptions(globalOptions); ExitCodes = exitCodes.ToList(); Formats = formats.ToList(); Mistakes = mistakes.ToList(); FormatsNote = formatsNote;
        }

        /// <summary>The note the QuestionForm CLI prints at the top of FORMATS.</summary>
        public const string DefaultFormatsNote = "(" + HelpText.MiddotToken + " stands for the middle dot U+00B7 used in the Markdown heading; write the real character in files)";

        /// <summary>The three help options, added to the global options when the definition does not list them.</summary>
        public static IReadOnlyList<OptionDef> HelpOptions { get; } = new[]
        {
            new OptionDef("--help", "bool", "Short help: purpose, usage, user options and exit codes."),
            OptionDef.For(Audience.Dev, "--help all", "string", "Full reference: all commands and options, exit codes, formats and common mistakes. An optional command name limits it to that command."),
            OptionDef.For(Audience.Dev, "--help json", "string", "Machine-readable description (JSON, ASCII) on stdout. An optional command name limits it to that command."),
        };

        private static List<OptionDef> WithHelpOptions(IEnumerable<OptionDef> given)
        {
            // an old "--agent-help" entry is dropped: the option no longer exists
            var list = given.Where(o => !string.Equals(o.Name, "--agent-help", StringComparison.Ordinal)).ToList();
            bool Has(string key) => list.Any(o => o.Name == key || o.Name.StartsWith(key + " ", StringComparison.Ordinal) || o.Name.StartsWith(key + ",", StringComparison.Ordinal) || o.Name.StartsWith(key + "/", StringComparison.Ordinal) || o.Name.StartsWith(key + " /", StringComparison.Ordinal));
            bool hasHelp = list.Any(o => o.Name == "--help" || o.Name.StartsWith("--help ", StringComparison.Ordinal) || o.Name.StartsWith("--help,", StringComparison.Ordinal) || o.Name.StartsWith("--help/", StringComparison.Ordinal) || o.Name.StartsWith("-h", StringComparison.Ordinal) && !o.Name.StartsWith("--h", StringComparison.Ordinal));
            if (!hasHelp) list.Add(HelpOptions[0]);
            if (!Has("--help all")) list.Add(HelpOptions[1]);
            if (!Has("--help json")) list.Add(HelpOptions[2]);
            return list;
        }

        public string? FormatsNote { get; }
        public string Exe { get; }
        public string Version { get; }
        public string Purpose { get; }
        public IReadOnlyList<CommandDef> Commands { get; }
        public IReadOnlyList<OptionDef> GlobalOptions { get; }
        public IReadOnlyList<ExitCodeDef> ExitCodes { get; }
        public IReadOnlyList<FormatDef> Formats { get; }
        public IReadOnlyList<string> Mistakes { get; }
        public CommandDef? Find(string name)
        {
            if (name.StartsWith("--", StringComparison.Ordinal)) name = name.Substring(2);
            return Commands.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Text helpers for the help outputs.</summary>
    public static class HelpText
    {
        public const string MiddotToken = "<MIDDOT>";
        /// <summary>Kept for compatibility: replaces the middle dot by &lt;MIDDOT&gt; and every other non-ASCII character by '?'.</summary>
        public static string Ascii(string s)
        {
            s = s.Replace("\u00B7", MiddotToken);
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (var c in s) sb.Append(c < 128 ? c : '?');
            return sb.ToString();
        }
        /// <summary>Turns a help example back into real file text.</summary>
        public static string ExpandExample(string example) => example.Replace(MiddotToken, "\u00B7");
    }
}
