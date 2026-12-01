using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScnLauncher.Cli
{
    /// <summary>
    /// Minimal indented JSON writer (net48 has no System.Text.Json; no extra DLL). Culture-free: numbers use
    /// the invariant culture, strings are escaped per RFC 8259 (non-ASCII kept as UTF-8).
    /// </summary>
    internal sealed class Json
    {
        readonly StringBuilder _sb = new StringBuilder();
        readonly Stack<bool> _first = new Stack<bool>();
        bool _afterName;

        void Indent() => _sb.Append('\n').Append(' ', _first.Count * 2);

        void BeforeValue()
        {
            if (_afterName) { _afterName = false; return; }
            if (_first.Count == 0) return;
            if (!_first.Peek()) _sb.Append(',');
            _first.Pop();
            _first.Push(false);
            Indent();
        }

        public Json Name(string name)
        {
            BeforeValue();
            Str(name);
            _sb.Append(": ");
            _afterName = true;
            return this;
        }

        public Json StartObject() { BeforeValue(); _sb.Append('{'); _first.Push(true); return this; }
        public Json EndObject() { var empty = _first.Pop(); if (!empty) Indent(); _sb.Append('}'); return this; }
        public Json StartArray() { BeforeValue(); _sb.Append('['); _first.Push(true); return this; }
        public Json EndArray() { var empty = _first.Pop(); if (!empty) Indent(); _sb.Append(']'); return this; }
        public Json Value(string? s) { BeforeValue(); if (s == null) _sb.Append("null"); else Str(s); return this; }
        public Json Value(bool b) { BeforeValue(); _sb.Append(b ? "true" : "false"); return this; }
        public Json Value(long n) { BeforeValue(); _sb.Append(n.ToString(CultureInfo.InvariantCulture)); return this; }
        public Json Value(double d) { BeforeValue(); _sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return this; }
        public Json Prop(string name, string? s) => Name(name).Value(s);
        public Json Prop(string name, bool b) => Name(name).Value(b);
        public Json Prop(string name, long n) => Name(name).Value(n);

        void Str(string s)
        {
            _sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }

        public override string ToString() => _sb.ToString();

        /// <summary>{ "schemaVersion":1, "error": { "code", "message" } }.</summary>
        public static string Error(int exitCode, string message, IEnumerable<string>? candidates = null)
        {
            var j = new Json().StartObject().Prop("schemaVersion", 1).Name("error").StartObject()
                .Prop("code", ExitCodes.Name(exitCode)).Prop("message", message);
            if (candidates != null)
            {
                j.Name("candidates").StartArray();
                foreach (var c in candidates) j.Value(c);
                j.EndArray();
            }
            return j.EndObject().EndObject().ToString();
        }
    }
}
