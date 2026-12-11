using System;
using System.Collections.Generic;
using System.CommandLine;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ScnLauncher.Models;
using ScnLauncher.Services;

namespace ScnLauncher.Cli
{
    /// <summary>
    /// ScnLauncher.Cli (3.4): list, add-app, remove-app, add-row, remove-row, use-set, launch.
    /// stdout = result only (text or --json); stderr = warnings and errors. Uses the GUI's settings code
    /// (ScnLauncher.Core) and the same --config rules (<see cref="StartupOptions.TryExtract"/>).
    /// </summary>
    public sealed class CliApp
    {
        readonly TextWriter _out;
        readonly TextWriter _err;
        string? _configPath;
        bool _wroteBackup;

        /// <summary>Default settings file when --config is absent (tests point it to a temp file).</summary>
        public string DefaultConfigPath { get; set; } = SettingsStore.DefaultPath;

        /// <summary>Starts a process for launch (tests replace it; the default is <see cref="AppLauncher.Start"/>).</summary>
        public Func<string, AppKind, Process?> Starter { get; set; } = AppLauncher.Start;

        /// <summary>True when a ScnLauncher GUI process is running (warning before writing the default file).</summary>
        public Func<bool> GuiRunning { get; set; } = () =>
        {
            try { return Process.GetProcessesByName("ScnLauncher").Length > 0; }
            catch { return false; }
        };

        /// <summary>Creates the app on the given writers.</summary>
        public CliApp(TextWriter stdout, TextWriter stderr)
        {
            _out = stdout;
            _err = stderr;
        }

        /// <summary>Tool version (assembly informational version without the build metadata).</summary>
        public static string Version
        {
            get
            {
                var v = typeof(CliApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? typeof(CliApp).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";
                var plus = v.IndexOf('+');
                return plus >= 0 ? v.Substring(0, plus) : v;
            }
        }

        // ------------------------------------------------------------------ options

        // --config is taken out of the arguments by StartupOptions.TryExtract (one implementation with the GUI);
        // this option only documents it in the help.
        readonly Option<string?> _config = new Option<string?>("--config")
        {
            Description = "Settings file (default %AppData%\\ScnLauncher\\settings.json). Same rules as ScnLauncher.exe --config: "
                + "--config PATH or --config=PATH, relative to the current folder; a missing file means defaults; an invalid file is an error (exit 6) and is never overwritten.",
            HelpName = "FILE",
            Recursive = true,
        };
        readonly Option<bool> _json = new Option<bool>("--json") { Description = "Write the result as JSON (UTF-8, schemaVersion 1).", Recursive = true };
        readonly Option<bool> _quiet = new Option<bool>("--quiet", "-q") { Description = "No warnings on stderr (errors are still written).", Recursive = true };
        // 3.10 (BL-035): handled in Run() before anything else; declared so that --help and the drift test see it.
        readonly Option<bool> _agentHelp = new Option<bool>("--agent-help") { Description = "Print a compact English summary for AI agents and scripts (optionally followed by a command name) and exit 0. Reads and writes nothing.", Recursive = true };

        Option<bool> DryRun() => new Option<bool>("--dry-run") { Description = "Show what would change (or start) and write nothing." };
        Option<string?> RowOpt(string description, bool required = false) =>
            new Option<string?>("--row") { Description = description, HelpName = "ROW", Required = required };

        /// <summary>Builds the command tree (also used by the tests for the help text).</summary>
        internal RootCommand BuildRoot()
        {
            var root = new RootCommand(
                "ScnLauncher command line: list, add and remove apps and rows, switch the visible row set, launch an app.\n"
                + "ROW = row id (GUID), row name (case-insensitive) or #n (1-based position). APP = app name or path (case-insensitive), narrowed with --row.\n"
                + "A running ScnLauncher window does not see these changes and its next save overwrites them: close it first, or use --config on another file.\n"
                + "Exit codes: 0 OK, 1 error or start failure, 2 usage, 3 not found, 4 refused, 6 config file invalid/unreadable/not writable, 7 ambiguous reference.\n"
                + "This console exe is English only. The ScnLauncher window follows the Windows display language; ScnLauncher.exe --lang <code> forces one.");
            root.Add(_config);
            root.Add(_json);
            root.Add(_quiet);
            root.Add(_agentHelp);

            var list = new Command("list", "Show the rows with their apps, and which rows the active set shows.");
            var lRows = new Option<bool>("--rows") { Description = "Rows only (no apps)." };
            var lApps = new Option<bool>("--apps") { Description = "Apps only, one line per app with its row." };
            var lRow = RowOpt("Only this row.");
            var lSets = new Option<bool>("--sets") { Description = "List the visible-row sets and mark the active one." };
            list.Add(lRows); list.Add(lApps); list.Add(lRow); list.Add(lSets);
            list.SetAction(pr => Guard(pr, () => List(pr, pr.GetValue(lRows), pr.GetValue(lApps), pr.GetValue(lRow), pr.GetValue(lSets))));
            root.Add(list);

            var addApp = new Command("add-app", "Add an app (file, folder or shell item) to a row.");
            var aRow = RowOpt("Row that receives the app (default: the first row; a file with no row gets a new unnamed row).");
            var aPath = new Option<string>("--path") { Description = "Path stored as given (shell:::{GUID} allowed). A missing file is a warning, not an error.", HelpName = "PATH", Required = true };
            var aName = new Option<string?>("--name") { Description = "Label (default: file or folder name).", HelpName = "NAME" };
            var aKind = new Option<string?>("--kind") { Description = "file, folder or shell (default: inferred from the path, as the GUI does).", HelpName = "file|folder|shell" };
            var aIndex = new Option<int?>("--index") { Description = "0-based position in the row (default: end).", HelpName = "N" };
            var aIfMissing = new Option<bool>("--if-missing") { Description = "Do nothing (exit 0, nothing written) when an entry with the same path already exists in any row." };
            var aDry = DryRun();
            foreach (var o in new Option[] { aRow, aPath, aName, aKind, aIndex, aIfMissing, aDry }) addApp.Add(o);
            addApp.SetAction(pr => Guard(pr, () => AddApp(pr, pr.GetValue(aRow), pr.GetValue(aPath)!, pr.GetValue(aName), pr.GetValue(aKind), pr.GetValue(aIndex), pr.GetValue(aIfMissing), pr.GetValue(aDry))));
            root.Add(addApp);

            var removeApp = new Command("remove-app", "Remove an app reference from its row (the target file is never touched).");
            var rApp = new Argument<string>("APP") { Description = "App name or path." };
            var rRow = RowOpt("Look only in this row.");
            var rDry = DryRun();
            removeApp.Add(rApp); removeApp.Add(rRow); removeApp.Add(rDry);
            removeApp.SetAction(pr => Guard(pr, () => RemoveApp(pr, pr.GetValue(rApp)!, pr.GetValue(rRow), pr.GetValue(rDry))));
            root.Add(removeApp);

            var addRow = new Command("add-row", "Add a row (visible in every set).");
            var nName = new Option<string?>("--name") { Description = "Row name (default: none, shown as \"Row n\").", HelpName = "NAME" };
            var nIndex = new Option<int?>("--index") { Description = "0-based position (default: end).", HelpName = "N" };
            var nDry = DryRun();
            addRow.Add(nName); addRow.Add(nIndex); addRow.Add(nDry);
            addRow.SetAction(pr => Guard(pr, () => AddRow(pr, pr.GetValue(nName), pr.GetValue(nIndex), pr.GetValue(nDry))));
            root.Add(addRow);

            var removeRow = new Command("remove-row", "Remove a row. A row that contains apps needs --confirm.");
            var xRow = new Argument<string>("ROW") { Description = "Row id, name or #n." };
            var xConfirm = new Option<bool>("--confirm") { Description = "Required when the row contains apps (else exit 4)." };
            var xDry = DryRun();
            removeRow.Add(xRow); removeRow.Add(xConfirm); removeRow.Add(xDry);
            removeRow.SetAction(pr => Guard(pr, () => RemoveRow(pr, pr.GetValue(xRow)!, pr.GetValue(xConfirm), pr.GetValue(xDry))));
            root.Add(removeRow);

            var useSet = new Command("use-set", "Switch the visible row set (\"All\" is built in). Sets are edited in the GUI only.");
            var sName = new Argument<string>("NAME") { Description = "Set name (case-insensitive)." };
            var sDry = DryRun();
            useSet.Add(sName); useSet.Add(sDry);
            useSet.SetAction(pr => Guard(pr, () => UseSet(pr, pr.GetValue(sName)!, pr.GetValue(sDry))));
            root.Add(useSet);

            var launch = new Command("launch", "Start an app exactly as a click in the window does; returns once it is started.");
            var gApp = new Argument<string>("APP") { Description = "App name or path." };
            var gRow = RowOpt("Look only in this row.");
            var gDry = DryRun();
            launch.Add(gApp); launch.Add(gRow); launch.Add(gDry);
            launch.SetAction(pr => Guard(pr, () => Launch(pr, pr.GetValue(gApp)!, pr.GetValue(gRow), pr.GetValue(gDry))));
            root.Add(launch);
            return root;
        }

        // ------------------------------------------------------------------ run

        sealed class CliFailure : Exception
        {
            public CliFailure(int code, string message, IEnumerable<string>? candidates = null) : base(message)
            {
                Code = code;
                Candidates = candidates?.ToList();
            }
            public int Code { get; }
            public List<string>? Candidates { get; }
        }

        /// <summary>Parses and runs <paramref name="args"/>; returns the exit code.</summary>
        public int Run(string[] args)
        {
            args ??= Array.Empty<string>();
            // 3.10 (BL-035): --agent-help is answered first, before --config is extracted, any file is read or anything is written.
            var help = Array.FindIndex(args, a => string.Equals(a, "--agent-help", StringComparison.OrdinalIgnoreCase));
            if (help >= 0)
            {
                string? topic = null;
                for (int i = help + 1; i < args.Length; i++) if (!args[i].StartsWith("-", StringComparison.Ordinal)) { topic = args[i]; break; }
                _out.Write(AgentHelpRenderer.Render(LauncherCliDef.Create(), Version, topic));
                return ExitCodes.Ok;
            }
            var wantsJson = args.Any(a => string.Equals(a, "--json", StringComparison.OrdinalIgnoreCase));
            if (!StartupOptions.TryExtract(args, out var options, out var rest, out var configError))
                return Fail(wantsJson, ExitCodes.Usage, configError);
            _configPath = options.ConfigPath;
            var pr = BuildRoot().Parse(rest);
            if (pr.Errors.Count > 0)
            {
                var msg = string.Join(Environment.NewLine, pr.Errors.Select(e => e.Message));
                if (wantsJson) _out.WriteLine(Json.Error(ExitCodes.Usage, msg));
                _err.WriteLine(msg);
                _err.WriteLine("Use -h for help.");
                return ExitCodes.Usage;
            }
            return pr.Invoke(new InvocationConfiguration { Output = _out, Error = _err, EnableDefaultExceptionHandler = false, ProcessTerminationTimeout = null });
        }

        int Guard(ParseResult pr, Func<int> body)
        {
            try { return body(); }
            catch (CliFailure f) { return Fail(pr.GetValue(_json), f.Code, f.Message, f.Candidates); }
            catch (Exception ex) { return Fail(pr.GetValue(_json), ExitCodes.Error, ex.Message); }
        }

        int Fail(bool json, int code, string message, IEnumerable<string>? candidates = null)
        {
            if (json) _out.WriteLine(Json.Error(code, message, candidates));
            _err.WriteLine("Error: " + message);
            if (candidates != null) foreach (var c in candidates) _err.WriteLine("  " + c);
            return code;
        }

        void Warn(ParseResult pr, string text)
        {
            if (!pr.GetValue(_quiet)) _err.WriteLine("Warning: " + text);
        }

        // ------------------------------------------------------------------ settings

        SettingsStore Store() => new SettingsStore(_configPath ?? DefaultConfigPath);

        AppSettings Load(SettingsStore store)
        {
            if (store.TryLoadReadOnly(out var s, out var error) != SettingsLoadResult.Ok)
                throw new CliFailure(ExitCodes.Config, "Settings file invalid or unreadable: " + store.ActivePath + " (" + error + ")");
            return s;
        }

        /// <summary>Same safety as the GUI: never an empty file; one rolling .bak before the first write; atomic replace.</summary>
        void Save(ParseResult pr, SettingsStore store, AppSettings s)
        {
            if (!SettingsStore.HasIcons(s))
                throw new CliFailure(ExitCodes.Refused, "Refusing to write a settings file with no icons: " + store.ActivePath);
            if (_configPath == null && GuiRunning())
                Warn(pr, "ScnLauncher is running: it does not see this change and its next save overwrites it. Close it and start it again.");
            try
            {
                if (!_wroteBackup && File.Exists(store.ActivePath))
                {
                    File.Copy(store.ActivePath, store.ActivePath + ".bak", true);
                    _wroteBackup = true;
                }
                store.WriteAtomic(s);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                throw new CliFailure(ExitCodes.Config, "Settings file not writable: " + store.ActivePath + " (" + ex.Message + ")");
            }
        }

        int RowIndex(AppSettings s, string reference)
        {
            switch (SettingsEditor.FindRow(s, reference, out var index, out var candidates))
            {
                case RefStatus.Found: return index;
                case RefStatus.Ambiguous:
                    throw new CliFailure(ExitCodes.Ambiguous, "Row reference '" + reference + "' matches " + candidates.Count.ToString(CultureInfo.InvariantCulture) + " rows; use the id or #n.",
                        candidates.Select(i => "#" + (i + 1).ToString(CultureInfo.InvariantCulture) + " " + SettingsEditor.RowLabel(s.Groups[i], i + 1) + " (" + s.Groups[i].Id + ")"));
                default: throw new CliFailure(ExitCodes.NotFound, "Row not found: " + reference);
            }
        }

        AppRef AppOf(AppSettings s, string reference, string? row)
        {
            int? rowIndex = string.IsNullOrWhiteSpace(row) ? (int?)null : RowIndex(s, row!);
            switch (SettingsEditor.FindApp(s, reference, rowIndex, out var found, out var candidates))
            {
                case RefStatus.Found: return found!;
                case RefStatus.Ambiguous:
                    throw new CliFailure(ExitCodes.Ambiguous, "App reference '" + reference + "' matches " + candidates.Count.ToString(CultureInfo.InvariantCulture) + " apps; narrow it with --row or use the path.",
                        candidates.Select(c => "#" + c.RowPosition.ToString(CultureInfo.InvariantCulture) + " " + SettingsEditor.RowLabel(c.Row, c.RowPosition) + ": " + SettingsEditor.DisplayName(c.App) + " = " + c.App.Path));
                default: throw new CliFailure(ExitCodes.NotFound, "App not found: " + reference + (rowIndex.HasValue ? " (in row " + row + ")" : ""));
            }
        }

        static AppKind? ParseKind(string? kind)
        {
            if (string.IsNullOrWhiteSpace(kind)) return null;
            switch (kind!.Trim().ToLowerInvariant())
            {
                case "file": return AppKind.File;
                case "folder": return AppKind.Folder;
                case "shell": return AppKind.Shell;
                default: throw new CliFailure(ExitCodes.Usage, "--kind must be file, folder or shell.");
            }
        }

        // ------------------------------------------------------------------ JSON helpers

        Json Header(string command, string configPath)
        {
            return new Json().StartObject().Prop("schemaVersion", 1).Prop("command", command).Prop("tool", "ScnLauncher")
                .Prop("version", Version).Prop("configPath", configPath);
        }

        static void AppJson(Json j, AppDto a, int index)
        {
            var kind = AppKinds.Resolve(a.Kind, a.Path);
            j.StartObject().Prop("name", SettingsEditor.DisplayName(a)).Prop("path", a.Path).Prop("kind", kind.ToString())
                .Prop("index", index).Prop("missing", SettingsEditor.IsMissing(a.Path, kind)).EndObject();
        }

        static void RowJson(Json j, GroupDto g, int position, bool visible, bool withApps)
        {
            j.StartObject().Prop("id", g.Id).Prop("name", SettingsEditor.RowLabel(g, position)).Prop("position", position).Prop("visible", visible)
                .Prop("appCount", g.Apps.Count);
            if (withApps)
            {
                j.Name("apps").StartArray();
                for (int i = 0; i < g.Apps.Count; i++) AppJson(j, g.Apps[i], i);
                j.EndArray();
            }
            j.EndObject();
        }

        // ------------------------------------------------------------------ commands

        int List(ParseResult pr, bool rowsOnly, bool appsOnly, string? row, bool sets)
        {
            if (rowsOnly && appsOnly) throw new CliFailure(ExitCodes.Usage, "--rows and --apps cannot be used together.");
            var store = Store();
            var s = Load(store);
            var hidden = SettingsEditor.HiddenInActiveSet(s);
            var active = SettingsEditor.ActiveSetName(s);
            var only = string.IsNullOrWhiteSpace(row) ? (int?)null : RowIndex(s, row!);
            var indexes = Enumerable.Range(0, s.Groups.Count).Where(i => only == null || i == only.Value).ToList();
            if (pr.GetValue(_json))
            {
                var j = Header("list", store.ActivePath).Prop("activeSet", active);
                if (appsOnly)
                {
                    j.Name("apps").StartArray();
                    foreach (var i in indexes)
                        for (int a = 0; a < s.Groups[i].Apps.Count; a++)
                        {
                            var app = s.Groups[i].Apps[a];
                            var kind = AppKinds.Resolve(app.Kind, app.Path);
                            j.StartObject().Prop("row", SettingsEditor.RowLabel(s.Groups[i], i + 1)).Prop("rowId", s.Groups[i].Id).Prop("rowPosition", i + 1)
                                .Prop("name", SettingsEditor.DisplayName(app)).Prop("path", app.Path).Prop("kind", kind.ToString()).Prop("index", a)
                                .Prop("missing", SettingsEditor.IsMissing(app.Path, kind)).EndObject();
                        }
                    j.EndArray();
                }
                else
                {
                    j.Name("rows").StartArray();
                    foreach (var i in indexes) RowJson(j, s.Groups[i], i + 1, !hidden.Contains(s.Groups[i].Id ?? ""), !rowsOnly);
                    j.EndArray();
                }
                j.Name("sets").StartArray();
                j.StartObject().Prop("name", SettingsEditor.AllSetName).Prop("builtIn", true).Prop("active", active == SettingsEditor.AllSetName && !(s.Profiles?.Exists(p => p.Name == active) ?? false)).EndObject();
                foreach (var p in s.Profiles ?? new List<ProfileDto>())
                {
                    j.StartObject().Prop("name", p.Name).Prop("active", string.Equals(p.Name, active, StringComparison.OrdinalIgnoreCase)).Name("hiddenRowIds").StartArray();
                    foreach (var id in p.HiddenRowIds) j.Value(id);
                    j.EndArray().EndObject();
                }
                j.EndArray().EndObject();
                _out.WriteLine(j.ToString());
                return ExitCodes.Ok;
            }

            var c = CultureInfo.CurrentCulture;
            if (sets)
            {
                _out.WriteLine((active == SettingsEditor.AllSetName ? "* " : "  ") + SettingsEditor.AllSetName + " (built-in, all rows)");
                foreach (var p in s.Profiles ?? new List<ProfileDto>())
                    _out.WriteLine((string.Equals(p.Name, active, StringComparison.OrdinalIgnoreCase) ? "* " : "  ") + p.Name
                        + string.Format(c, " (hides {0:N0} row(s))", p.HiddenRowIds.Count));
                return ExitCodes.Ok;
            }
            if (appsOnly)
            {
                foreach (var i in indexes)
                    foreach (var app in s.Groups[i].Apps)
                        _out.WriteLine(SettingsEditor.RowLabel(s.Groups[i], i + 1) + "\t" + SettingsEditor.DisplayName(app) + "\t" + app.Path + "\t" + AppKinds.Resolve(app.Kind, app.Path));
                return ExitCodes.Ok;
            }
            foreach (var i in indexes)
            {
                var g = s.Groups[i];
                _out.WriteLine(string.Format(c, "#{0} {1}{2}  [{3:N0} app(s)]  id={4}", i + 1, SettingsEditor.RowLabel(g, i + 1),
                    hidden.Contains(g.Id ?? "") ? "  (hidden in " + active + ")" : "", g.Apps.Count, g.Id));
                if (rowsOnly) continue;
                foreach (var app in g.Apps)
                {
                    var kind = AppKinds.Resolve(app.Kind, app.Path);
                    _out.WriteLine("    " + SettingsEditor.DisplayName(app) + "\t" + app.Path + "\t" + kind + (SettingsEditor.IsMissing(app.Path, kind) ? "\t(missing)" : ""));
                }
            }
            if (!pr.GetValue(_quiet)) _err.WriteLine("Active set: " + active + "; file: " + store.ActivePath);
            return ExitCodes.Ok;
        }

        int Done(ParseResult pr, string command, SettingsStore store, bool dryRun, string text, Action<Json> details)
        {
            if (pr.GetValue(_json))
            {
                var j = Header(command, store.ActivePath).Prop("dryRun", dryRun).Prop("changed", !dryRun);
                details(j);
                _out.WriteLine(j.EndObject().ToString());
            }
            else _out.WriteLine((dryRun ? "Dry run, nothing written: would " : "") + text);
            return ExitCodes.Ok;
        }

        int AddApp(ParseResult pr, string? row, string path, string? name, string? kind, int? index, bool ifMissing, bool dryRun)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new CliFailure(ExitCodes.Usage, "--path is empty.");
            var k = ParseKind(kind);
            var store = Store();
            var s = Load(store);
            var cleanPath = path.Trim().Trim('"');
            // 3.10 (BL-036): --if-missing looks at every row, before a row is chosen or created; a hit writes nothing.
            if (ifMissing)
            {
                var found = SettingsEditor.FindAppByPath(s, cleanPath);
                if (found != null)
                {
                    var fname = SettingsEditor.DisplayName(found.App);
                    var fpos = found.RowPosition.ToString(CultureInfo.InvariantCulture);
                    var flabel = SettingsEditor.RowLabel(found.Row, found.RowPosition);
                    if (pr.GetValue(_json))
                    {
                        var j = Header("add-app", store.ActivePath).Prop("dryRun", dryRun).Prop("changed", false).Prop("added", false).Prop("alreadyPresent", true);
                        j.Name("row"); RowJson(j, found.Row, found.RowPosition, true, false);
                        j.Name("app"); AppJson(j, found.App, found.Index);
                        _out.WriteLine(j.EndObject().ToString());
                    }
                    else _out.WriteLine("add-app: already present '" + fname + "' in row #" + fpos + " " + flabel + ", nothing written");
                    return ExitCodes.Ok;
                }
            }
            // No --row: the first row; a file with no row at all gets one new unnamed row (BL-036).
            int ri;
            if (string.IsNullOrWhiteSpace(row))
            {
                if (s.Groups.Count == 0) SettingsEditor.AddRow(s, null, null);
                ri = 0;
            }
            else ri = RowIndex(s, row!);
            var g = s.Groups[ri];
            if (index.HasValue && (index.Value < 0 || index.Value > g.Apps.Count))
                throw new CliFailure(ExitCodes.Usage, string.Format(CultureInfo.InvariantCulture, "--index must be between 0 and {0}.", g.Apps.Count));
            var dto = SettingsEditor.AddApp(g, cleanPath, name, k, index);
            var at = g.Apps.IndexOf(dto);
            var resolved = AppKinds.Resolve(dto.Kind, dto.Path);
            if (SettingsEditor.IsMissing(dto.Path, resolved)) Warn(pr, "target not found (kept, as the GUI does): " + dto.Path);
            if (!dryRun) Save(pr, store, s);
            return Done(pr, "add-app", store, dryRun,
                "add-app: added '" + dto.Name + "' (" + resolved + ") to row #" + (ri + 1).ToString(CultureInfo.InvariantCulture) + " " + SettingsEditor.RowLabel(g, ri + 1) + " at index " + at.ToString(CultureInfo.InvariantCulture),
                j => { j.Prop("added", true).Prop("alreadyPresent", false); j.Name("row"); RowJson(j, g, ri + 1, true, false); j.Name("app"); AppJson(j, dto, at); });
        }

        int RemoveApp(ParseResult pr, string app, string? row, bool dryRun)
        {
            var store = Store();
            var s = Load(store);
            var r = AppOf(s, app, row);
            var dto = r.App;
            r.Row.Apps.RemoveAt(r.Index);
            if (!dryRun) Save(pr, store, s);
            return Done(pr, "remove-app", store, dryRun,
                "remove-app: removed '" + SettingsEditor.DisplayName(dto) + "' (" + dto.Path + ") from row #" + r.RowPosition.ToString(CultureInfo.InvariantCulture) + " " + SettingsEditor.RowLabel(r.Row, r.RowPosition),
                j => { j.Name("row"); RowJson(j, r.Row, r.RowPosition, true, false); j.Name("app"); AppJson(j, dto, r.Index); });
        }

        int AddRow(ParseResult pr, string? name, int? index, bool dryRun)
        {
            var store = Store();
            var s = Load(store);
            if (index.HasValue && (index.Value < 0 || index.Value > s.Groups.Count))
                throw new CliFailure(ExitCodes.Usage, string.Format(CultureInfo.InvariantCulture, "--index must be between 0 and {0}.", s.Groups.Count));
            var g = SettingsEditor.AddRow(s, name, index);
            var pos = s.Groups.IndexOf(g) + 1;
            if (!dryRun) Save(pr, store, s);
            return Done(pr, "add-row", store, dryRun,
                "add-row: added row #" + pos.ToString(CultureInfo.InvariantCulture) + " " + SettingsEditor.RowLabel(g, pos) + " (id " + g.Id + ")",
                j => { j.Name("row"); RowJson(j, g, pos, true, false); });
        }

        int RemoveRow(ParseResult pr, string row, bool confirm, bool dryRun)
        {
            var store = Store();
            var s = Load(store);
            var ri = RowIndex(s, row);
            var g = s.Groups[ri];
            if (g.Apps.Count > 0 && !confirm && !dryRun)
                throw new CliFailure(ExitCodes.Refused, string.Format(CultureInfo.InvariantCulture,
                    "Row #{0} {1} contains {2} app(s): add --confirm to remove it.", ri + 1, SettingsEditor.RowLabel(g, ri + 1), g.Apps.Count));
            SettingsEditor.RemoveRow(s, ri);
            if (!dryRun) Save(pr, store, s);
            return Done(pr, "remove-row", store, dryRun,
                "remove-row: removed row #" + (ri + 1).ToString(CultureInfo.InvariantCulture) + " " + SettingsEditor.RowLabel(g, ri + 1)
                + string.Format(CultureInfo.CurrentCulture, " ({0:N0} app(s))", g.Apps.Count),
                j => { j.Name("row"); RowJson(j, g, ri + 1, true, true); });
        }

        int UseSet(ParseResult pr, string name, bool dryRun)
        {
            var store = Store();
            var s = Load(store);
            if (!SettingsEditor.UseSet(s, name)) throw new CliFailure(ExitCodes.NotFound, "Set not found: " + name);
            var active = SettingsEditor.ActiveSetName(s);
            if (!dryRun) Save(pr, store, s);
            return Done(pr, "use-set", store, dryRun, "use-set: active set is now " + active, j => j.Prop("activeSet", active));
        }

        int Launch(ParseResult pr, string app, string? row, bool dryRun)
        {
            var store = Store();
            var s = Load(store);
            var r = AppOf(s, app, row);
            var a = r.App;
            var kind = AppKinds.Resolve(a.Kind, a.Path);
            var name = SettingsEditor.DisplayName(a);
            var info = AppLauncher.StartInfo(a.Path, kind);
            if (dryRun)
            {
                if (pr.GetValue(_json))
                    _out.WriteLine(Header("launch", store.ActivePath).Prop("dryRun", true).Prop("started", false).Prop("name", name).Prop("path", a.Path)
                        .Prop("kind", kind.ToString()).Prop("fileName", info.FileName).Prop("arguments", info.Arguments).EndObject().ToString());
                else _out.WriteLine("Dry run, nothing started: would start " + info.FileName + (info.Arguments.Length > 0 ? " " + info.Arguments : ""));
                return ExitCodes.Ok;
            }
            int? pid = null;
            try
            {
                using (var p = Starter(a.Path, kind))
                {
                    try { if (p != null) pid = p.Id; }
                    catch (InvalidOperationException) { }
                }
            }
            catch (Exception ex) when (!(ex is CliFailure))
            {
                throw new CliFailure(ExitCodes.Error, "Could not start '" + name + "' (" + a.Path + "): " + ex.Message);
            }
            if (pr.GetValue(_json))
            {
                var j = Header("launch", store.ActivePath).Prop("dryRun", false).Prop("started", true).Prop("name", name).Prop("path", a.Path).Prop("kind", kind.ToString());
                if (pid.HasValue) j.Prop("pid", pid.Value);
                _out.WriteLine(j.EndObject().ToString());
            }
            else _out.WriteLine("Started " + name + (pid.HasValue ? " (pid " + pid.Value.ToString(CultureInfo.InvariantCulture) + ")" : ""));
            return ExitCodes.Ok;
        }
    }
}
