using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Scn.Cli
{
    /// <summary><c>--help json</c>: the CLI description as JSON (MCP-style), indented, LF, pure ASCII: every non-ASCII character is written as \uXXXX.</summary>
    public static class JsonHelpRenderer
    {
        public const string SchemaVersion = "1.0";

        public static string Render(CliDef cli, string? topic = null)
        {
            var cmd = string.IsNullOrWhiteSpace(topic) ? null : cli.Find(topic!);
            var sb = new StringBuilder();
            sb.Append("{\n");
            Prop(sb, 1, "schemaVersion", SchemaVersion, true);
            Prop(sb, 1, "app", cli.Exe, true);
            Prop(sb, 1, "version", cli.Version, true);
            Prop(sb, 1, "description", cli.Purpose, true);

            sb.Append("  \"commands\": [");
            var cmds = (cmd == null ? cli.Commands : new[] { cmd }).ToList();
            if (cmds.Count > 0) sb.Append('\n');
            for (int i = 0; i < cmds.Count; i++)
            {
                WriteCommand(sb, cmds[i]);
                sb.Append(i + 1 < cmds.Count ? ",\n" : "\n");
            }
            sb.Append(cmds.Count > 0 ? "  ],\n" : "],\n");

            sb.Append("  \"globalOptions\": ");
            WriteSchema(sb, cli.GlobalOptions, 1);
            sb.Append(",\n");

            WriteExitCodes(sb, 1, cli.ExitCodes, true);
            var formats = (cmd == null ? cli.Formats.Concat(cli.Commands.SelectMany(c => c.Formats)) : cmd.Formats).ToList();
            WriteFormats(sb, 1, formats, true);
            var mistakes = (cmd == null ? cli.Mistakes : cmd.Mistakes.Concat(cli.Mistakes)).ToList();
            sb.Append("  \"mistakes\": ");
            WriteStrings(sb, mistakes, 1);
            sb.Append('\n');
            sb.Append("}\n");
            return sb.ToString();
        }

        static string Ind(int n) => new string(' ', n * 2);

        static void WriteCommand(StringBuilder sb, CommandDef c)
        {
            sb.Append("    {\n");
            Prop(sb, 3, "name", c.Name, true);
            Prop(sb, 3, "description", c.Summary, true);
            Prop(sb, 3, "usage", c.Usage, true);
            Prop(sb, 3, "audience", c.Audience == Audience.Dev ? "dev" : "user", true);
            sb.Append("      \"inputSchema\": ");
            WriteSchema(sb, c.Options, 3);
            bool more = c.Formats.Count > 0 || c.Mistakes.Count > 0;
            sb.Append(more ? ",\n" : "\n");
            if (c.Formats.Count > 0) WriteFormats(sb, 3, c.Formats, c.Mistakes.Count > 0);
            if (c.Mistakes.Count > 0)
            {
                sb.Append("      \"mistakes\": ");
                WriteStrings(sb, c.Mistakes, 3);
                sb.Append('\n');
            }
            sb.Append("    }");
        }

        static void WriteSchema(StringBuilder sb, IReadOnlyList<OptionDef> options, int level)
        {
            string pad = Ind(level), p1 = Ind(level + 1), p2 = Ind(level + 2);
            sb.Append("{\n");
            sb.Append(p1).Append("\"type\": \"object\",\n");
            sb.Append(p1).Append("\"properties\": {");
            var opts = options.ToList();
            if (opts.Count > 0) sb.Append('\n');
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < opts.Count; i++)
            {
                var o = opts[i];
                var name = HelpCommon.JsonName(o);
                var baseName = name; int k = 2;
                while (!used.Add(name)) name = baseName + "_" + k++;
                sb.Append(p2).Append(Str(name)).Append(": {");
                var parts = new List<string>();
                parts.Add("\"type\": " + Str(JsonType(o)));
                if (o.IsPositional) parts.Add("\"x-positional\": true");
                if (o.Allowed.Count > 0) parts.Add("\"enum\": [" + string.Join(", ", o.Allowed.Select(Str)) + "]");
                if (o.Default != null) parts.Add("\"default\": " + DefaultJson(o));
                parts.Add("\"description\": " + Str(o.Description));
                parts.Add("\"x-audience\": " + Str(o.Audience == Audience.Dev ? "dev" : "user"));
                sb.Append(string.Join(", ", parts)).Append('}');
                sb.Append(i + 1 < opts.Count ? ",\n" : "\n");
            }
            sb.Append(opts.Count > 0 ? p1 + "}" : "}");
            var req = opts.Where(o => o.Required).Select(o => Str(HelpCommon.JsonName(o))).ToList();
            if (req.Count > 0) sb.Append(",\n").Append(p1).Append("\"required\": [").Append(string.Join(", ", req)).Append(']');
            sb.Append('\n').Append(pad).Append('}');
        }

        static string JsonType(OptionDef o)
        {
            switch (o.Type)
            {
                case "bool": return "boolean";
                case "int": return "integer";
                default: return "string";
            }
        }

        static string DefaultJson(OptionDef o)
        {
            var d = o.Default!;
            if (o.Type == "bool" && (d == "true" || d == "false")) return d;
            if (o.Type == "int" && long.TryParse(d, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)) return n.ToString(CultureInfo.InvariantCulture);
            return Str(d);
        }

        static void WriteExitCodes(StringBuilder sb, int level, IReadOnlyList<ExitCodeDef> codes, bool comma)
        {
            string pad = Ind(level), p1 = Ind(level + 1);
            sb.Append(pad).Append("\"exitCodes\": [");
            if (codes.Count > 0) sb.Append('\n');
            for (int i = 0; i < codes.Count; i++)
            {
                sb.Append(p1).Append("{ \"code\": ").Append(HelpCommon.Inv(codes[i].Code)).Append(", \"meaning\": ").Append(Str(codes[i].Meaning)).Append('}');
                sb.Append(i + 1 < codes.Count ? ",\n" : "\n");
            }
            sb.Append(codes.Count > 0 ? pad + "]" : "]").Append(comma ? ",\n" : "\n");
        }

        static void WriteFormats(StringBuilder sb, int level, IReadOnlyList<FormatDef> formats, bool comma)
        {
            string pad = Ind(level), p1 = Ind(level + 1);
            sb.Append(pad).Append("\"formats\": [");
            if (formats.Count > 0) sb.Append('\n');
            for (int i = 0; i < formats.Count; i++)
            {
                sb.Append(p1).Append("{ \"title\": ").Append(Str(formats[i].Title)).Append(", \"kind\": ").Append(Str(formats[i].Kind)).Append(", \"example\": ").Append(Str(formats[i].Example)).Append('}');
                sb.Append(i + 1 < formats.Count ? ",\n" : "\n");
            }
            sb.Append(formats.Count > 0 ? pad + "]" : "]").Append(comma ? ",\n" : "\n");
        }

        static void WriteStrings(StringBuilder sb, IReadOnlyList<string> items, int level)
        {
            string pad = Ind(level), p1 = Ind(level + 1);
            sb.Append('[');
            if (items.Count > 0) sb.Append('\n');
            for (int i = 0; i < items.Count; i++)
            {
                sb.Append(p1).Append(Str(items[i]));
                sb.Append(i + 1 < items.Count ? ",\n" : "\n");
            }
            sb.Append(items.Count > 0 ? pad + "]" : "]");
        }

        static void Prop(StringBuilder sb, int level, string name, string value, bool comma)
        {
            sb.Append(Ind(level)).Append(Str(name)).Append(": ").Append(Str(value)).Append(comma ? ",\n" : "\n");
        }

        /// <summary>JSON string literal, pure ASCII.</summary>
        public static string Str(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c > 0x7e) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
