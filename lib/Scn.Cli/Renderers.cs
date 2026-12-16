using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Scn.Cli
{
    internal static class HelpCommon
    {
        public static string Inv(int n) => n.ToString(CultureInfo.InvariantCulture);

        public static string OptionLine(OptionDef o)
        {
            var s = o.Name + (o.IsPositional || o.Type == "bool" ? string.Empty : " <" + o.Type + ">");
            if (o.IsPositional) s += " " + o.Type;
            s += o.Required ? " [required]" : string.Empty;
            if (o.Default != null) s += " [default: " + o.Default + "]";
            if (o.Allowed.Count > 0) s += " [allowed: " + string.Join("|", o.Allowed) + "]";
            if (o.Audience == Audience.Dev) s += " (dev)";
            return s + " - " + o.Description;
        }

        public static bool IsUser(OptionDef o) => o.Audience == Audience.User;
        public static bool IsUser(CommandDef c) => c.Audience == Audience.User;

        /// <summary>JSON name of an option or positional: "--format" -> "format", "&lt;path&gt;" -> "path".</summary>
        public static string JsonName(OptionDef o)
        {
            var n = o.Name.Trim();
            if (n.StartsWith("<", StringComparison.Ordinal)) n = n.Trim('<', '>', '[', ']');
            n = n.TrimStart('-');
            var sp = n.IndexOfAny(new[] { ',', '|', '=' });
            if (sp > 0) n = n.Substring(0, sp);
            n = n.Replace(' ', '-');
            return n;
        }
    }

    /// <summary><c>--help</c>: short human text, user audience only. Keeps the header and credit line of the earlier help.</summary>
    public static class HelpRenderer
    {
        public static string Render(CliDef cli) => Render(cli, null);

        /// <summary>Short help limited to one command when <paramref name="topic"/> is given.</summary>
        public static string Render(CliDef cli, CommandDef? topic)
        {
            var l = new List<string>
            {
                cli.Exe + " " + cli.Version + " - " + cli.Purpose,
                "Developed by S. CROCHON with Grok. Copyright (c) 2026 Stephane CROCHON, MIT license.",
                string.Empty, "Usage:"
            };
            if (topic == null) foreach (var c in cli.Commands.Where(HelpCommon.IsUser)) l.Add("  " + cli.Exe + " " + c.Usage);
            else l.Add("  " + cli.Exe + " " + topic.Usage);
            l.Add(string.Empty); l.Add("Global options:");
            foreach (var o in cli.GlobalOptions.Where(HelpCommon.IsUser)) l.Add("  " + HelpCommon.OptionLine(o));
            foreach (var c in topic == null ? cli.Commands.Where(HelpCommon.IsUser) : new[] { topic })
            {
                var opts = c.Options.Where(HelpCommon.IsUser).ToList();
                l.Add(string.Empty); l.Add(c.Name + " - " + c.Summary);
                foreach (var o in opts) l.Add("  " + HelpCommon.OptionLine(o));
            }
            l.Add(string.Empty); l.Add("Exit codes:");
            foreach (var e in cli.ExitCodes) l.Add("  " + HelpCommon.Inv(e.Code) + " " + e.Meaning);
            l.Add(string.Empty); l.Add("Full reference: " + cli.Exe + " --help all");
            return string.Join("\n", l) + "\n";
        }
    }

    /// <summary><c>--help all</c>: full plain-text reference, user and dev items, UTF-8 kept, LF line endings, no colour.</summary>
    public static class AllHelpRenderer
    {
        public static string Render(CliDef cli, string? topic = null)
        {
            var cmd = string.IsNullOrWhiteSpace(topic) ? null : cli.Find(topic!);
            var l = new List<string>();
            l.Add("NAME      " + cli.Exe + " " + cli.Version);
            l.Add("PURPOSE   " + cli.Purpose);
            l.Add("USAGE     " + (cmd == null ? cli.Exe + " <command> [options]" : cli.Exe + " " + cmd.Usage));
            if (cmd == null) foreach (var c in cli.Commands) l.Add("          " + cli.Exe + " " + c.Usage);
            l.Add("COMMANDS");
            foreach (var c in cmd == null ? cli.Commands : new[] { cmd }) l.Add("  " + c.Name + (c.Audience == Audience.Dev ? " (dev)" : "") + " - " + c.Summary);
            l.Add("OPTIONS");
            l.Add("  global:");
            foreach (var o in cli.GlobalOptions) l.Add("    " + HelpCommon.OptionLine(o));
            foreach (var c in cmd == null ? cli.Commands : new[] { cmd })
            {
                l.Add("  " + c.Name + ":");
                foreach (var o in c.Options) l.Add("    " + HelpCommon.OptionLine(o));
            }
            l.Add("EXIT CODES");
            foreach (var e in cli.ExitCodes) l.Add("  " + HelpCommon.Inv(e.Code) + " " + e.Meaning);
            l.Add("FORMATS");
            if (cli.FormatsNote != null) l.Add("  " + cli.FormatsNote);
            foreach (var f in cmd == null ? cli.Formats.Concat(cli.Commands.SelectMany(c => c.Formats)) : cmd.Formats)
            {
                l.Add("  " + f.Title + ":");
                foreach (var line in f.Example.Replace("\r\n", "\n").Split('\n')) l.Add("      " + line);
            }
            l.Add("COMMON MISTAKES");
            foreach (var m in (cmd == null ? cli.Mistakes : cmd.Mistakes.Concat(cli.Mistakes))) l.Add("  - " + m);
            l.Add("");
            l.Add("Machine-readable description (JSON, stdout): " + cli.Exe + " --help json");
            return string.Join("\n", l) + "\n";
        }
    }
}
