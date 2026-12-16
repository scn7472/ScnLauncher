using System.Collections.Generic;
using Scn.Cli;

namespace ScnLauncher.Cli
{
    /// <summary>
    /// 3.10 (BL-035): the single definition of the ScnLauncher.Cli command line. Since 3.11 it uses the <see cref="Scn.Cli.CliDef"/> model of
    /// Scn.Cli (ScnToolPack 0.10.0, vendored in lib\Scn.Cli); <c>--help</c>, <c>--help all</c> and <c>--help json</c> are rendered from it
    /// (<c>--agent-help</c> is removed). A drift test compares it with the parser built in <c>CliApp.BuildRoot()</c>. Keep this text English.
    /// </summary>
    public static class LauncherCliDef
    {
        static OptionDef Opt(string name, string type, string description, bool required = false, string? def = null, params string[] allowed) =>
            new OptionDef(name, type, description, required, def, allowed);

        static OptionDef Arg(string name, string description) => new OptionDef(name, "string", description, true);

        static readonly string[] None = new string[0];
        static readonly FormatDef[] NoFormats = new FormatDef[0];

        static CommandDef Cmd(string name, string usage, string summary, IEnumerable<OptionDef> options) =>
            new CommandDef(name, usage, summary, options, NoFormats, None);

        /// <summary>Builds the definition for the given tool <paramref name="version"/>.</summary>
        public static Scn.Cli.CliDef Create(string version)
        {
            var commands = new List<CommandDef>
            {
                Cmd("list", "list [--rows] [--apps] [--row ROW] [--sets]", "Show the rows with their apps, and which rows the active set shows.", new[]
                {
                    Opt("--rows", "bool", "Rows only (no apps)."),
                    Opt("--apps", "bool", "Apps only, one line per app with its row."),
                    Opt("--row", "string", "Only this row (id, name or #n)."),
                    Opt("--sets", "bool", "List the visible-row sets and mark the active one."),
                }),
                Cmd("add-app", "add-app --path PATH [--name NAME] [--row ROW] [--index N] [--kind file|folder|shell] [--if-missing] [--dry-run]", "Add an app (file, folder or shell item) to a row.", new[]
                {
                    Opt("--path", "path", "Path stored as given (shell:::{GUID} allowed). A missing file is a warning, not an error.", required: true),
                    Opt("--row", "string", "Row that receives the app (id, name or #n). Default: the first row; a file with no row gets a new unnamed row."),
                    Opt("--name", "string", "Label under the icon.", def: "file or folder name"),
                    Opt("--kind", "enum", "Kind of the target.", def: "inferred from the path", allowed: new[] { "file", "folder", "shell" }),
                    Opt("--index", "int", "0-based position in the row.", def: "end"),
                    Opt("--if-missing", "bool", "Do nothing (exit 0, nothing written) when an entry with the same path already exists in any row."),
                    Opt("--dry-run", "bool", "Show what would change and write nothing."),
                }),
                Cmd("remove-app", "remove-app APP [--row ROW] [--dry-run]", "Remove an app reference from its row (the target file is never touched).", new[]
                {
                    Arg("<APP>", "App name or path (case-insensitive)."),
                    Opt("--row", "string", "Look only in this row."),
                    Opt("--dry-run", "bool", "Show what would change and write nothing."),
                }),
                Cmd("add-row", "add-row [--name NAME] [--index N] [--dry-run]", "Add a row (visible in every set).", new[]
                {
                    Opt("--name", "string", "Row name.", def: "none, shown as Row n"),
                    Opt("--index", "int", "0-based position.", def: "end"),
                    Opt("--dry-run", "bool", "Show what would change and write nothing."),
                }),
                Cmd("remove-row", "remove-row ROW [--confirm] [--dry-run]", "Remove a row. A row that contains apps needs --confirm.", new[]
                {
                    Arg("<ROW>", "Row id, name or #n."),
                    Opt("--confirm", "bool", "Required when the row contains apps (else exit 4)."),
                    Opt("--dry-run", "bool", "Show what would change and write nothing."),
                }),
                Cmd("use-set", "use-set NAME [--dry-run]", "Switch the visible row set (All is built in). Sets are edited in the window only.", new[]
                {
                    Arg("<NAME>", "Set name (case-insensitive)."),
                    Opt("--dry-run", "bool", "Show what would change and write nothing."),
                }),
                Cmd("launch", "launch APP [--row ROW] [--dry-run]", "Start an app exactly as a click in the window does; returns once it is started.", new[]
                {
                    Arg("<APP>", "App name or path (case-insensitive)."),
                    Opt("--row", "string", "Look only in this row."),
                    Opt("--dry-run", "bool", "Show what would start and start nothing."),
                }),
            };

            var globals = new List<OptionDef>
            {
                Opt("--config", "path", "Settings file. Missing file = defaults; invalid file = exit 6, never overwritten.", def: "%AppData%\\ScnLauncher\\settings.json"),
                Opt("--json", "bool", "Write the result as JSON on stdout (UTF-8, schemaVersion 1); errors too."),
                Opt("--quiet, -q", "bool", "No warnings on stderr (errors are still written)."),
            };

            var exits = new List<ExitCodeDef>
            {
                new ExitCodeDef(0, "success (also: --if-missing found the app already present)"),
                new ExitCodeDef(1, "runtime failure (unexpected error, start failure)"),
                new ExitCodeDef(2, "usage error (unknown option, missing value, unknown --help command, removed --agent-help)"),
                new ExitCodeDef(3, "not found (row, app)"),
                new ExitCodeDef(4, "refused (needs --confirm, or would write a file with no icons)"),
                new ExitCodeDef(6, "settings file invalid, unreadable or not writable (never overwritten)"),
                new ExitCodeDef(7, "ambiguous row or app reference (use the id, #n or the path)"),
            };

            var formats = new List<FormatDef>
            {
                new FormatDef("add-app --json (stdout, one JSON object; added is false when --if-missing found the path)", "json",
                    "{\"schemaVersion\": 1, \"command\": \"add-app\", \"tool\": \"ScnLauncher\", \"version\": \"3.10.0.0\", \"configPath\": \"C:\\\\Users\\\\me\\\\AppData\\\\Roaming\\\\ScnLauncher\\\\settings.json\", \"dryRun\": false, \"changed\": true, \"added\": true, \"alreadyPresent\": false}"),
                new FormatDef("error with --json (stdout; the message is also on stderr)", "json",
                    "{\"schemaVersion\": 1, \"error\": {\"code\": \"NotFound\", \"message\": \"Row not found: Tools\"}}"),
                new FormatDef("installer call (add the app once, to the first row of the default file)", "text",
                    "ScnLauncher.Cli.exe add-app --path \"C:\\Program Files\\MyApp\\MyApp.exe\" --name MyApp --if-missing --quiet"),
            };

            var mistakes = new List<string>
            {
                "Wrong: add-app without --path. Right: add-app --path \"C:\\x\\app.exe\" (--row is optional since 3.10).",
                "Wrong: calling add-app twice from an installer and getting two icons. Right: add --if-missing.",
                "Wrong: looking for --icon. Right: the icon comes from the file in --path; pass the exe (there is no --icon option).",
                "Wrong: editing the default file while the window is open. Right: close ScnLauncher first, or use --config on another file (the next save of the window overwrites a CLI change).",
                "Wrong: remove-row on a row with apps. Right: add --confirm.",
                "Wrong: using --agent-help (removed in 3.11, exit 2). Right: use --help all or --help json; a command name limits the output (add-app --help all, --help json add-app).",
            };

            return new Scn.Cli.CliDef("ScnLauncher.Cli", version,
                "Read and edit the ScnLauncher settings file (rows and apps) and start an app, without the window.",
                commands, globals, exits, formats, mistakes, null);
        }
    }
}
