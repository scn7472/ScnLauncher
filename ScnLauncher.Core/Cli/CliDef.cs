using System;
using System.Collections.Generic;

namespace ScnLauncher.Cli
{
    /// <summary>One option of a command line tool (3.10, ProjectTemplates --agent-help standard).</summary>
    public sealed class OptionDef
    {
        /// <summary>Long name with the dashes, e.g. <c>--row</c>.</summary>
        public string Name { get; set; } = "";

        /// <summary>Short alias with its dash (e.g. <c>-q</c>), or empty.</summary>
        public string Alias { get; set; } = "";

        /// <summary>Value type: string, int, bool, path, enum.</summary>
        public string Type { get; set; } = "bool";

        /// <summary>True when the option must be given.</summary>
        public bool Required { get; set; }

        /// <summary>Default value text, or empty.</summary>
        public string Default { get; set; } = "";

        /// <summary>Allowed values (enum), or empty.</summary>
        public string Allowed { get; set; } = "";

        /// <summary>One-line meaning, English, ASCII.</summary>
        public string Description { get; set; } = "";
    }

    /// <summary>A positional argument of a command.</summary>
    public sealed class ArgumentDef
    {
        /// <summary>Name as shown in <c>--help</c> (for example APP).</summary>
        public string Name { get; set; } = "";

        /// <summary>One-line meaning.</summary>
        public string Description { get; set; } = "";
    }

    /// <summary>An input or output format with one minimal valid example (the tests parse the example).</summary>
    public sealed class FormatDef
    {
        /// <summary>Title, for example "add-app --json output".</summary>
        public string Title { get; set; } = "";

        /// <summary>The example text (JSON for the JSON formats).</summary>
        public string Example { get; set; } = "";

        /// <summary>True when <see cref="Example"/> is JSON and must parse.</summary>
        public bool IsJson { get; set; }
    }

    /// <summary>One command.</summary>
    public sealed class CommandDef
    {
        /// <summary>Command name.</summary>
        public string Name { get; set; } = "";

        /// <summary>One-line summary.</summary>
        public string Summary { get; set; } = "";

        /// <summary>Positional arguments.</summary>
        public List<ArgumentDef> Arguments { get; } = new List<ArgumentDef>();

        /// <summary>Options of this command.</summary>
        public List<OptionDef> Options { get; } = new List<OptionDef>();

        /// <summary>Extra notes for the topic view (<c>--agent-help &lt;command&gt;</c>).</summary>
        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>An exit code and its meaning.</summary>
    public sealed class ExitCodeDef
    {
        /// <summary>Process exit code.</summary>
        public int Code { get; set; }

        /// <summary>Meaning.</summary>
        public string Meaning { get; set; } = "";
    }

    /// <summary>
    /// 3.10 (BL-035): the command line of a tool, defined once. <see cref="AgentHelpRenderer"/> prints it for <c>--agent-help</c>;
    /// a drift test compares it with the real parser (names of commands, options and arguments), so the two cannot disagree.
    /// </summary>
    public sealed class CliDef
    {
        /// <summary>Executable name.</summary>
        public string Exe { get; set; } = "";

        /// <summary>One-line purpose.</summary>
        public string Purpose { get; set; } = "";

        /// <summary>Options valid for every command.</summary>
        public List<OptionDef> GlobalOptions { get; } = new List<OptionDef>();

        /// <summary>Commands.</summary>
        public List<CommandDef> Commands { get; } = new List<CommandDef>();

        /// <summary>Exit codes.</summary>
        public List<ExitCodeDef> ExitCodes { get; } = new List<ExitCodeDef>();

        /// <summary>Formats with examples.</summary>
        public List<FormatDef> Formats { get; } = new List<FormatDef>();

        /// <summary>3 to 8 short "Wrong: ... Right: ..." lines.</summary>
        public List<string> Mistakes { get; } = new List<string>();

        /// <summary>Finds a command by name, ignoring case.</summary>
        public CommandDef? Find(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            return Commands.Find(c => string.Equals(c.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}