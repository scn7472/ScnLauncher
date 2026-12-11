using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScnLauncher.Cli
{
    /// <summary>
    /// Renders a <see cref="CliDef"/> for <c>--agent-help</c> (ProjectTemplates standard): English, ASCII only, LF line ends, no colour,
    /// fixed sections NAME, PURPOSE, USAGE, COMMANDS, OPTIONS, EXIT CODES, FORMATS, COMMON MISTAKES. The text does not depend on the
    /// culture or on --lang.
    /// </summary>
    public static class AgentHelpRenderer
    {
        /// <summary>The fixed section names, in order.</summary>
        public static readonly string[] Sections = { "NAME", "PURPOSE", "USAGE", "COMMANDS", "OPTIONS", "EXIT CODES", "FORMATS", "COMMON MISTAKES" };

        /// <summary>
        /// Renders the whole summary, or only the detail of <paramref name="topic"/> when it names a command (an unknown topic gives the whole summary).
        /// </summary>
        public static string Render(CliDef def, string version, string? topic = null)
        {
            var cmd = def.Find(topic);
            var sb = new StringBuilder();
            Line(sb, Pad("NAME") + def.Exe + " " + version);
            Line(sb, Pad("PURPOSE") + def.Purpose);
            if (cmd == null)
            {
                Line(sb, Pad("USAGE") + def.Exe + " [--config FILE] [--json] [--quiet] <command> [options]");
                Line(sb, Pad("") + def.Exe + " --agent-help [command]");
                Line(sb, "COMMANDS");
                foreach (var c in def.Commands) Line(sb, "  " + c.Name + " - " + c.Summary);
                Line(sb, "OPTIONS");
                Line(sb, "  Global (every command):");
                foreach (var o in def.GlobalOptions) Line(sb, "  " + Describe(o));
                foreach (var c in def.Commands)
                {
                    Line(sb, "  " + c.Name + (ArgText(c).Length > 0 ? " " + ArgText(c) : "") + ":");
                    foreach (var o in c.Options) Line(sb, "  " + Describe(o));
                }
            }
            else
            {
                Line(sb, Pad("USAGE") + def.Exe + " " + cmd.Name + (ArgText(cmd).Length > 0 ? " " + ArgText(cmd) : "") + " [options]");
                Line(sb, "COMMANDS");
                Line(sb, "  " + cmd.Name + " - " + cmd.Summary);
                foreach (var n in cmd.Notes) Line(sb, "  " + n);
                Line(sb, "OPTIONS");
                foreach (var a in cmd.Arguments) Line(sb, "  " + a.Name + " - " + a.Description);
                foreach (var o in cmd.Options) Line(sb, "  " + Describe(o));
                Line(sb, "  Global: " + string.Join(", ", def.GlobalOptions.ConvertAll(o => o.Name)));
            }
            Line(sb, "EXIT CODES");
            foreach (var e in def.ExitCodes) Line(sb, "  " + e.Code.ToString(CultureInfo.InvariantCulture) + " " + e.Meaning);
            Line(sb, "FORMATS");
            foreach (var f in def.Formats)
            {
                Line(sb, "  " + f.Title + ":");
                foreach (var l in f.Example.Replace("\r\n", "\n").Split('\n')) Line(sb, "      " + l);
            }
            Line(sb, "COMMON MISTAKES");
            foreach (var m in def.Mistakes) Line(sb, "  - " + m);
            return sb.ToString();
        }

        static string Pad(string s) => s.PadRight(10);

        static void Line(StringBuilder sb, string text) => sb.Append(text).Append('\n');

        static string ArgText(CommandDef c)
        {
            var parts = new List<string>();
            foreach (var a in c.Arguments) parts.Add("<" + a.Name + ">");
            return string.Join(" ", parts);
        }

        /// <summary>One option line: <c>--name &lt;type&gt; [required|default: X] [allowed: a|b] - meaning</c>.</summary>
        static string Describe(OptionDef o)
        {
            var sb = new StringBuilder("  " + o.Name);
            if (o.Alias.Length > 0) sb.Append(", ").Append(o.Alias);
            if (o.Type != "bool") sb.Append(" <").Append(o.Type).Append('>');
            if (o.Required) sb.Append(" [required]");
            else if (o.Default.Length > 0) sb.Append(" [default: ").Append(o.Default).Append(']');
            if (o.Allowed.Length > 0) sb.Append(" [allowed: ").Append(o.Allowed).Append(']');
            sb.Append(" - ").Append(o.Description);
            return sb.ToString();
        }
    }
}