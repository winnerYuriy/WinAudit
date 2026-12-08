using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Object that knows how to write itself as JSON.</summary>
    public interface IJsonWritable
    {
        void Write(JsonWriter w);
    }

    /// <summary>Minimal JSON reader/writer without external dependencies.</summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            if (text == null) throw new FormatException("JSON: null input");
            var p = new Parser(text);
            p.SkipWs();
            var v = p.ReadValue();
            p.SkipWs();
            if (!p.End) throw new FormatException("JSON: unexpected trailing characters at " + p.Pos);
            return v;
        }

        public static string Serialize(object value, bool indented = false)
        {
            var w = new JsonWriter(indented);
            w.Value(value);
            return w.ToString();
        }

        private sealed class Parser
        {
            private readonly string _s;
            private int _i;
            public Parser(string s) { _s = s; }
            public bool End { get { return _i >= _s.Length; } }
            public int Pos { get { return _i; } }

            public void SkipWs()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\r' || _s[_i] == '\n' || _s[_i] == '﻿')) _i++;
            }

            private char Peek()
            {
                if (_i >= _s.Length) throw new FormatException("JSON: unexpected end of input");
                return _s[_i];
            }

            private void Expect(char c)
            {
                if (Peek() != c) throw new FormatException("JSON: expected '" + c + "' at " + _i);
                _i++;
            }

            public object ReadValue()
            {
                SkipWs();
                char c = Peek();
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Literal("true"); return true;
                    case 'f': Literal("false"); return false;
                    case 'n': Literal("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                        throw new FormatException("JSON: unexpected character '" + c + "' at " + _i);
                }
            }

            private void Literal(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0 || _i + word.Length > _s.Length)
                    throw new FormatException("JSON: invalid literal at " + _i);
                _i += word.Length;
            }

            private Dictionary<string, object> ReadObject()
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                Expect('{');
                SkipWs();
                if (Peek() == '}') { _i++; return d; }
                while (true)
                {
                    SkipWs();
                    var key = ReadString();
                    SkipWs();
                    Expect(':');
                    var val = ReadValue();
                    d[key] = val;
                    SkipWs();
                    char c = Peek();
                    if (c == ',') { _i++; continue; }
                    if (c == '}') { _i++; return d; }
                    throw new FormatException("JSON: expected ',' or '}' at " + _i);
                }
            }

            private List<object> ReadArray()
            {
                var l = new List<object>();
                Expect('[');
                SkipWs();
                if (Peek() == ']') { _i++; return l; }
                while (true)
                {
                    l.Add(ReadValue());
                    SkipWs();
                    char c = Peek();
                    if (c == ',') { _i++; continue; }
                    if (c == ']') { _i++; return l; }
                    throw new FormatException("JSON: expected ',' or ']' at " + _i);
                }
            }

            private string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    char c = Peek();
                    _i++;
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = Peek();
                    _i++;
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("JSON: bad \\u escape at " + _i);
                            int code;
                            if (!int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw new FormatException("JSON: bad \\u escape at " + _i);
                            sb.Append((char)code);
                            _i += 4;
                            break;
                        default: throw new FormatException("JSON: bad escape at " + _i);
                    }
                }
            }

            private object ReadNumber()
            {
                int start = _i;
                if (_s[_i] == '-') _i++;
                bool isFloat = false;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c >= '0' && c <= '9') { _i++; continue; }
                    if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') { isFloat = true; _i++; continue; }
                    break;
                }
                var tok = _s.Substring(start, _i - start);
                if (!isFloat)
                {
                    long l;
                    if (long.TryParse(tok, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out l)) return l;
                }
                double d;
                if (double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
                throw new FormatException("JSON: bad number '" + tok + "' at " + start);
            }
        }
    }

    /// <summary>Streaming JSON writer used by Json.Serialize and IJsonWritable.</summary>
    public sealed class JsonWriter
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly bool _indent;
        private int _depth;
        private readonly Stack<bool> _first = new Stack<bool>();

        public JsonWriter(bool indented = false) { _indent = indented; }

        public override string ToString() { return _sb.ToString(); }

        private void NewLine()
        {
            if (!_indent) return;
            _sb.Append('\n').Append(' ', _depth * 2);
        }

        private void Separator()
        {
            if (_first.Count == 0) return;
            bool first = _first.Pop();
            if (!first) _sb.Append(',');
            _first.Push(false);
            NewLine();
        }

        public void BeginObject() { _sb.Append('{'); _depth++; _first.Push(true); }
        public void EndObject() { Close('}'); }
        public void BeginArray() { _sb.Append('['); _depth++; _first.Push(true); }
        public void EndArray() { Close(']'); }

        private void Close(char c)
        {
            bool empty = _first.Pop();
            _depth--;
            if (!empty) NewLine();
            _sb.Append(c);
        }

        /// <summary>Writes a property name inside an object; follow with Value().</summary>
        public void Name(string name)
        {
            Separator();
            WriteString(name);
            _sb.Append(_indent ? ": " : ":");
            _pendingName = true;
        }

        private bool _pendingName;

        public void Prop(string name, object value) { Name(name); Value(value); }

        public void Value(object v)
        {
            if (_pendingName) _pendingName = false; else Separator();
            if (v == null) { _sb.Append("null"); return; }
            var js = v as IJsonWritable;
            if (js != null) { js.Write(this); return; }
            var s = v as string;
            if (s != null) { WriteString(s); return; }
            if (v is bool) { _sb.Append((bool)v ? "true" : "false"); return; }
            if (v is double) { _sb.Append(FormatDouble((double)v)); return; }
            if (v is float) { _sb.Append(FormatDouble((float)v)); return; }
            if (v is decimal) { _sb.Append(((decimal)v).ToString(CultureInfo.InvariantCulture)); return; }
            if (v is int || v is long || v is short || v is byte || v is uint || v is ulong || v is ushort || v is sbyte)
            {
                _sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return;
            }
            if (v is DateTime) { WriteString(((DateTime)v).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)); return; }
            if (v is Enum) { WriteString(v.ToString().ToLowerInvariant()); return; }
            var dict = v as IDictionary<string, object>;
            if (dict != null)
            {
                BeginObject();
                foreach (var kv in dict) { Name(kv.Key); Value(kv.Value); }
                EndObject();
                return;
            }
            var en = v as IEnumerable;
            if (en != null)
            {
                BeginArray();
                foreach (var item in en) Value(item);
                EndArray();
                return;
            }
            WriteString(Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        private static string FormatDouble(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return "null";
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        private void WriteString(string s)
        {
            _sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    case '\b': _sb.Append("\\b"); break;
                    case '\f': _sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }
    }
}
