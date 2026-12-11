namespace ScnLauncher.Cli
{
    /// <summary>
    /// 3.10 (BL-035): the single definition of the ScnLauncher.Cli command line. <c>--agent-help</c> prints it; the drift test
    /// compares it with the parser built in <c>CliApp.BuildRoot()</c>. Keep this text English, ASCII only.
    /// </summary>
    public static class LauncherCliDef
    {
        static OptionDef Opt(string name, string type, string description, string alias = "", bool required = false, string def = "", string allowed = "") =>
            new OptionDef { Name = name, Type = type, Description = description, Alias = alias, Required = required, Default = def, Allowed = allowed };

        /// <summary>Builds the definition.</summary>
        public static CliDef Create()
        {
            var d = new CliDef
            {
                Exe = "ScnLauncher.Cli",
                Purpose = "Read and edit the ScnLauncher settings file (rows and apps) and start an app, without the window.",
            };

            d.GlobalOptions.Add(Opt("--config", "path", "Settings file. Missing file = defaults; invalid file = exit 6, never overwritten.", def: "%AppData%\\ScnLauncher\\settings.json"));
            d.GlobalOptions.Add(Opt("--json", "bool", "Write the result as JSON on stdout (UTF-8, schemaVersion 1); errors too."));
            d.GlobalOptions.Add(Opt("--quiet", "bool", "No warnings on stderr (errors are still written).", alias: "-q"));
            d.GlobalOptions.Add(Opt("--agent-help", "bool", "Print this summary and exit 0 (optionally followed by a command name). Nothing is read or written."));

            var list = new CommandDef { Name = "list", Summary = "Show the rows with their apps, and which rows the active set shows." };
            list.Options.Add(Opt("--rows", "bool", "Rows only (no apps)."));
            list.Options.Add(Opt("--apps", "bool", "Apps only, one line per app with its row."));
            list.Options.Add(Opt("--row", "string", "Only this row (id, name or #n)."));
            list.Options.Add(Opt("--sets", "bool", "List the visible-row sets and mark the active one."));
            d.Commands.Add(list);

            var add = new CommandDef { Name = "add-app", Summary = "Add an app (file, folder or shell item) to a row." };
            add.Options.Add(Opt("--row", "string", "Row that receives the app (id, name or #n). Default: the first row; a file with no row gets a new unnamed row."));
            add.Options.Add(Opt("--path", "path", "Path stored as given (shell:::{GUID} allowed). A missing file is a warning, not an error.", required: true));
            add.Options.Add(Opt("--name", "string", "Label under the icon.", def: "file or folder name"));
            add.Options.Add(Opt("--kind", "enum", "Kind of the target.", def: "inferred from the path", allowed: "file|folder|shell"));
            add.Options.Add(Opt("--index", "int", "0-based position in the row.", def: "end"));
            add.Options.Add(Opt("--if-missing", "bool", "Do nothing (exit 0, nothing written) when an entry with the same path already exists in any row."));
            add.Options.Add(Opt("--dry-run", "bool", "Show what would change and write nothing."));
            add.Notes.Add("There is no --icon option: the tile icon is read from the target file, so pass the app exe as --path to get its own icon.");
            add.Notes.Add("Path comparison for --if-missing ignores case, surrounding quotes and spaces, and compares full paths.");
            d.Commands.Add(add);

            var remove = new CommandDef { Name = "remove-app", Summary = "Remove an app reference from its row (the target file is never touched)." };
            remove.Arguments.Add(new ArgumentDef { Name = "APP", Description = "App name or path (case-insensitive)." });
            remove.Options.Add(Opt("--row", "string", "Look only in this row."));
            remove.Options.Add(Opt("--dry-run", "bool", "Show what would change and write nothing."));
            d.Commands.Add(remove);

            var addRow = new CommandDef { Name = "add-row", Summary = "Add a row (visible in every set)." };
            addRow.Options.Add(Opt("--name", "string", "Row name.", def: "none, shown as Row n"));
            addRow.Options.Add(Opt("--index", "int", "0-based position.", def: "end"));
            addRow.Options.Add(Opt("--dry-run", "bool", "Show what would change and write nothing."));
            d.Commands.Add(addRow);

            var removeRow = new CommandDef { Name = "remove-row", Summary = "Remove a row. A row that contains apps needs --confirm." };
            removeRow.Arguments.Add(new ArgumentDef { Name = "ROW", Description = "Row id, name or #n." });
            removeRow.Options.Add(Opt("--confirm", "bool", "Required when the row contains apps (else exit 4)."));
            removeRow.Options.Add(Opt("--dry-run", "bool", "Show what would change and write nothing."));
            d.Commands.Add(removeRow);

            var useSet = new CommandDef { Name = "use-set", Summary = "Switch the visible row set (All is built in). Sets are edited in the window only." };
            useSet.Arguments.Add(new ArgumentDef { Name = "NAME", Description = "Set name (case-insensitive)." });
            useSet.Options.Add(Opt("--dry-run", "bool", "Show what would change and write nothing."));
            d.Commands.Add(useSet);

            var launch = new CommandDef { Name = "launch", Summary = "Start an app exactly as a click in the window does; returns once it is started." };
            launch.Arguments.Add(new ArgumentDef { Name = "APP", Description = "App name or path (case-insensitive)." });
            launch.Options.Add(Opt("--row", "string", "Look only in this row."));
            launch.Options.Add(Opt("--dry-run", "bool", "Show what would start and start nothing."));
            d.Commands.Add(launch);

            d.ExitCodes.Add(new ExitCodeDef { Code = 0, Meaning = "success (also: --if-missing found the app already present)" });
            d.ExitCodes.Add(new ExitCodeDef { Code = 1, Meaning = "runtime failure (unexpected error, start failure)" });
            d.ExitCodes.Add(new ExitCodeDef { Code = 2, Meaning = "usage error (unknown option, missing value)" });
            d.ExitCodes.Add(new ExitCodeDef { Code = 3, Meaning = "not found (row, app)" });
            d.ExitCodes.Add(new ExitCodeDef { Code = 4, Meaning = "refused (needs --confirm, or would write a file with no icons)" });
            d.ExitCodes.Add(new ExitCodeDef { Code = 6, Meaning = "settings file invalid, unreadable or not writable (never overwritten)" });
            d.ExitCodes.Add(new ExitCodeDef { Code = 7, Meaning = "ambiguous row or app reference (use the id, #n or the path)" });

            d.Formats.Add(new FormatDef
            {
                Title = "add-app --json (stdout, one JSON object; added is false when --if-missing found the path)",
                IsJson = true,
                Example = "{\"schemaVersion\": 1, \"command\": \"add-app\", \"tool\": \"ScnLauncher\", \"version\": \"3.10.0.0\", \"configPath\": \"C:\\\\Users\\\\me\\\\AppData\\\\Roaming\\\\ScnLauncher\\\\settings.json\", \"dryRun\": false, \"changed\": true, \"added\": true, \"alreadyPresent\": false}",
            });
            d.Formats.Add(new FormatDef
            {
                Title = "error with --json (stdout; the message is also on stderr)",
                IsJson = true,
                Example = "{\"schemaVersion\": 1, \"error\": {\"code\": \"NotFound\", \"message\": \"Row not found: Tools\"}}",
            });
            d.Formats.Add(new FormatDef
            {
                Title = "installer call (add the app once, to the first row of the default file)",
                Example = "ScnLauncher.Cli.exe add-app --path \"C:\\Program Files\\MyApp\\MyApp.exe\" --name MyApp --if-missing --quiet",
            });

            d.Mistakes.Add("Wrong: add-app without --path. Right: add-app --path \"C:\\x\\app.exe\" (--row is optional since 3.10).");
            d.Mistakes.Add("Wrong: calling add-app twice from an installer and getting two icons. Right: add --if-missing.");
            d.Mistakes.Add("Wrong: looking for --icon. Right: the icon comes from the file in --path; pass the exe.");
            d.Mistakes.Add("Wrong: editing the default file while the window is open. Right: close ScnLauncher first, or use --config on another file (the next save of the window overwrites a CLI change).");
            d.Mistakes.Add("Wrong: remove-row on a row with apps. Right: add --confirm.");
            return d;
        }
    }
}