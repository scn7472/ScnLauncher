using System;
using System.IO;

namespace Scn.Cli
{
    /// <summary>
    /// Answers the help options before anything else runs (no file or config access):
    /// <c>--help</c> / <c>-h</c> short help, <c>--help all</c> full reference, <c>--help json</c> JSON, each optionally limited to one command
    /// (the command before <c>--help</c>, or the token after <c>all</c> / <c>json</c>); <c>--agent-help</c> is refused with a hint (exit 2).
    /// </summary>
    public static class HelpCli
    {
        public const string AgentHelpRemoved = "--agent-help was removed; use --help all or --help json";

        /// <summary>Returns true when the arguments asked for help (or for the removed option); <paramref name="exitCode"/> is then the exit code to return.</summary>
        public static bool TryHandle(string[] args, CliDef def, TextWriter stdout, TextWriter stderr, out int exitCode)
        {
            exitCode = 0;
            if (args == null) return false;
            if (Array.IndexOf(args, "--agent-help") >= 0)
            {
                stderr.Write(AgentHelpRemoved + "\n");
                exitCode = 2;
                return true;
            }
            int at = -1;
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "--help" || args[i] == "-h") { at = i; break; }
            if (at < 0) return false;

            string? mode = null;
            int next = at + 1;
            if (args[at] == "--help" && next < args.Length && (args[next] == "all" || args[next] == "json")) { mode = args[next]; next++; }

            // command: the token after all/json, else the token before --help
            string? topic = null;
            if (mode != null && next < args.Length && !args[next].StartsWith("-", StringComparison.Ordinal)) topic = args[next];
            else if (at > 0 && def.Find(args[at - 1]) != null) topic = args[at - 1];

            CommandDef? cmd = null;
            if (topic != null)
            {
                cmd = def.Find(topic);
                if (cmd == null)
                {
                    stderr.Write("Unknown command '" + topic + "' for --help" + (mode == null ? "" : " " + mode) + ". Commands: " + string.Join(", ", System.Linq.Enumerable.Select(def.Commands, c => c.Name)) + "\n");
                    exitCode = 2;
                    return true;
                }
            }
            if (mode == "json") stdout.Write(JsonHelpRenderer.Render(def, cmd?.Name));
            else if (mode == "all") stdout.Write(AllHelpRenderer.Render(def, cmd?.Name));
            else stdout.Write(HelpRenderer.Render(def, cmd));
            exitCode = 0;
            return true;
        }
    }
}
