using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LegitEnough.Sim
{
    /// <summary>A save file that can't be read: bad JSON, a missing part, or a newer format.</summary>
    public sealed class SaveFormatException : Exception
    {
        /// <summary>The message means something to a player (a newer save, the wrong edition); otherwise it's technical.</summary>
        public readonly bool ForPlayers;

        public SaveFormatException(string message, bool forPlayers = false) : base(message) { ForPlayers = forPlayers; }
        public SaveFormatException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// A small streaming JSON writer for save files. The Sim has no engine references and Unity's
    /// JsonUtility can't do dictionaries, so saves are written by hand. Every number is written in
    /// the invariant culture; floats use 9 significant digits ("G9"), which round-trips exactly.
    /// </summary>
    public sealed class JsonWriter
    {
        readonly StringBuilder _sb = new StringBuilder(64 * 1024);
        // One entry per open object/array: has it got a member yet (a comma goes before the next)?
        readonly List<bool> _open = new List<bool>();
        bool _afterKey;

        public override string ToString() => _sb.ToString();

        void BeforeValue()
        {
            if (_afterKey)
            {
                _afterKey = false;
                return;
            }
            int n = _open.Count;
            if (n == 0) return;
            if (_open[n - 1]) _sb.Append(',');
            _open[n - 1] = true;
        }

        public JsonWriter BeginObject()
        {
            BeforeValue();
            _sb.Append('{');
            _open.Add(false);
            return this;
        }

        public JsonWriter EndObject()
        {
            _open.RemoveAt(_open.Count - 1);
            _sb.Append('}');
            return this;
        }

        public JsonWriter BeginArray()
        {
            BeforeValue();
            _sb.Append('[');
            _open.Add(false);
            return this;
        }

        public JsonWriter EndArray()
        {
            _open.RemoveAt(_open.Count - 1);
            _sb.Append(']');
            return this;
        }

        /// <summary>Starts an object member; the next value written is its value.</summary>
        public JsonWriter Key(string name)
        {
            int n = _open.Count;
            if (n > 0)
            {
                if (_open[n - 1]) _sb.Append(',');
                _open[n - 1] = true;
            }
            WriteString(name);
            _sb.Append(':');
            _afterKey = true;
            return this;
        }

        public JsonWriter Null()
        {
            BeforeValue();
            _sb.Append("null");
            return this;
        }

        public JsonWriter Value(string s)
        {
            BeforeValue();
            if (s == null) _sb.Append("null");
            else WriteString(s);
            return this;
        }

        public JsonWriter Value(bool b)
        {
            BeforeValue();
            _sb.Append(b ? "true" : "false");
            return this;
        }

        public JsonWriter Value(int i)
        {
            BeforeValue();
            _sb.Append(i.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Value(long i)
        {
            BeforeValue();
            _sb.Append(i.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        /// <summary>64-bit unsigned values (seeds, RNG state) go out as strings: JSON tools read numbers as doubles.</summary>
        public JsonWriter Value(ulong u)
        {
            BeforeValue();
            _sb.Append('"').Append(u.ToString(CultureInfo.InvariantCulture)).Append('"');
            return this;
        }

        public JsonWriter Value(float f)
        {
            BeforeValue();
            if (float.IsNaN(f) || float.IsInfinity(f)) WriteString(f.ToString("R", CultureInfo.InvariantCulture));
            else _sb.Append(f.ToString("G9", CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Value(double d)
        {
            BeforeValue();
            if (double.IsNaN(d) || double.IsInfinity(d)) WriteString(d.ToString("R", CultureInfo.InvariantCulture));
            else _sb.Append(d.ToString("G17", CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Value(int? i) => i.HasValue ? Value(i.Value) : Null();

        public JsonWriter Enum<T>(T e) where T : struct, System.Enum => Value(e.ToString());

        public JsonWriter Enum<T>(T? e) where T : struct, System.Enum => e.HasValue ? Value(e.Value.ToString()) : Null();

        public JsonWriter Time(GameTime t)
        {
            BeginArray();
            Value(t.Day);
            Value(t.Minute);
            return EndArray();
        }

        // Property shorthands.
        public JsonWriter Prop(string k, string v) => Key(k).Value(v);
        public JsonWriter Prop(string k, bool v) => Key(k).Value(v);
        public JsonWriter Prop(string k, int v) => Key(k).Value(v);
        public JsonWriter Prop(string k, int? v) => Key(k).Value(v);
        public JsonWriter Prop(string k, ulong v) => Key(k).Value(v);
        public JsonWriter Prop(string k, float v) => Key(k).Value(v);
        public JsonWriter Prop(string k, GameTime v) => Key(k).Time(v);
        public JsonWriter PropEnum<T>(string k, T v) where T : struct, System.Enum => Key(k).Enum(v);
        public JsonWriter PropEnum<T>(string k, T? v) where T : struct, System.Enum => Key(k).Enum(v);

        void WriteString(string s)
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
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }
    }

    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>
    /// A parsed JSON value. Numbers keep their source text and are parsed to the type the reader
    /// asks for, so 64-bit integers and floats come back exactly as written.
    /// Lookups on a missing member return defaults: older saves without a newer field still load.
    /// </summary>
    public sealed class JsonNode
    {
        public JsonKind Kind;
        public string Text;
        public bool Bool;
        public List<JsonNode> Items;
        public Dictionary<string, JsonNode> Members;

        public bool IsNull => Kind == JsonKind.Null;
        public int Count => Items?.Count ?? 0;

        public JsonNode this[string key] => Members != null && Members.TryGetValue(key, out var n) ? n : null;
        public JsonNode this[int index] => Items != null && index >= 0 && index < Items.Count ? Items[index] : null;

        public bool Has(string key) => Members != null && Members.ContainsKey(key);

        /// <summary>The array's items (empty for null, missing or non-arrays).</summary>
        public IEnumerable<JsonNode> Each() => Items ?? (IEnumerable<JsonNode>)Array.Empty<JsonNode>();

        // ---- this node as a value

        public string AsString(string def = null) => Kind == JsonKind.String || Kind == JsonKind.Number ? Text : def;

        public bool AsBool(bool def = false) => Kind == JsonKind.Bool ? Bool : def;

        public int AsInt(int def = 0) =>
            (Kind == JsonKind.Number || Kind == JsonKind.String) && int.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;

        public ulong AsULong(ulong def = 0) =>
            (Kind == JsonKind.Number || Kind == JsonKind.String) && ulong.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;

        public float AsFloat(float def = 0f) =>
            (Kind == JsonKind.Number || Kind == JsonKind.String) && float.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;

        public double AsDouble(double def = 0.0) =>
            (Kind == JsonKind.Number || Kind == JsonKind.String) && double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;

        public int? AsIntOrNull() => Kind == JsonKind.Null ? (int?)null : AsInt();

        public T AsEnum<T>(T def) where T : struct, System.Enum =>
            Kind == JsonKind.String && System.Enum.TryParse<T>(Text, false, out var v) ? v : def;

        public T? AsEnumOrNull<T>() where T : struct, System.Enum =>
            Kind == JsonKind.String && System.Enum.TryParse<T>(Text, false, out var v) ? v : (T?)null;

        public GameTime AsTime(GameTime def = default) =>
            Kind == JsonKind.Array && Count >= 2 ? new GameTime(Items[0].AsInt(), Items[1].AsFloat()) : def;

        // ---- members by key

        public string Str(string key, string def = null) => this[key]?.AsString(def) ?? def;
        public bool Flag(string key, bool def = false) => this[key]?.AsBool(def) ?? def;
        public int Int(string key, int def = 0) => this[key]?.AsInt(def) ?? def;
        public int? IntOrNull(string key) => this[key] == null ? null : this[key].AsIntOrNull();
        public ulong ULong(string key, ulong def = 0) => this[key]?.AsULong(def) ?? def;
        public float Float(string key, float def = 0f) => this[key]?.AsFloat(def) ?? def;
        public T Enum<T>(string key, T def) where T : struct, System.Enum => this[key] != null ? this[key].AsEnum(def) : def;
        public T? EnumOrNull<T>(string key) where T : struct, System.Enum => this[key]?.AsEnumOrNull<T>();
        public GameTime Time(string key, GameTime def = default) => this[key] != null ? this[key].AsTime(def) : def;
        public GameTime? TimeOrNull(string key) => this[key] == null || this[key].IsNull ? (GameTime?)null : this[key].AsTime();
        public IEnumerable<JsonNode> Each(string key) => this[key]?.Each() ?? Array.Empty<JsonNode>();

        /// <summary>A member that must be there.</summary>
        public JsonNode Need(string key) =>
            this[key] ?? throw new SaveFormatException($"The save is missing \"{key}\".");

        // ------------------------------------------------------------------ parser

        public static JsonNode Parse(string text)
        {
            if (text == null) throw new SaveFormatException("The save is empty.");
            var p = new Parser(text);
            p.SkipWs();
            var node = p.ReadValue(0);
            p.SkipWs();
            if (!p.End) throw p.Fail("unexpected text after the end");
            return node;
        }

        sealed class Parser
        {
            readonly string _s;
            int _i;

            public Parser(string s)
            {
                _s = s;
                // A byte-order mark some editors add.
                if (_s.Length > 0 && _s[0] == '﻿') _i = 1;
            }

            public bool End => _i >= _s.Length;

            public SaveFormatException Fail(string what) => new SaveFormatException($"Bad save data at character {_i}: {what}.");

            public void SkipWs()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r')) _i++;
            }

            public JsonNode ReadValue(int depth)
            {
                if (depth > 64) throw Fail("nested too deep");
                if (End) throw Fail("unexpected end");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return new JsonNode { Kind = JsonKind.String, Text = ReadString() };
                    case 't': Expect("true"); return new JsonNode { Kind = JsonKind.Bool, Bool = true };
                    case 'f': Expect("false"); return new JsonNode { Kind = JsonKind.Bool, Bool = false };
                    case 'n': Expect("null"); return new JsonNode { Kind = JsonKind.Null };
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                        throw Fail($"unexpected '{c}'");
                }
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Fail("expected " + word);
                _i += word.Length;
            }

            JsonNode ReadNumber()
            {
                int start = _i;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') _i++;
                    else break;
                }
                return new JsonNode { Kind = JsonKind.Number, Text = _s.Substring(start, _i - start) };
            }

            string ReadString()
            {
                _i++; // opening quote
                StringBuilder sb = null;
                int runStart = _i;
                while (true)
                {
                    if (End) throw Fail("unterminated string");
                    char c = _s[_i];
                    if (c == '"')
                    {
                        string tail = _s.Substring(runStart, _i - runStart);
                        _i++;
                        return sb == null ? tail : sb.Append(tail).ToString();
                    }
                    if (c != '\\')
                    {
                        _i++;
                        continue;
                    }
                    sb ??= new StringBuilder();
                    sb.Append(_s, runStart, _i - runStart);
                    _i++;
                    if (End) throw Fail("unterminated escape");
                    char e = _s[_i++];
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
                            if (_i + 4 > _s.Length) throw Fail("short \\u escape");
                            if (!int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw Fail("bad \\u escape");
                            sb.Append((char)code);
                            _i += 4;
                            break;
                        default: throw Fail($"bad escape \\{e}");
                    }
                    runStart = _i;
                }
            }

            JsonNode ReadArray(int depth)
            {
                _i++;
                var node = new JsonNode { Kind = JsonKind.Array, Items = new List<JsonNode>() };
                SkipWs();
                if (!End && _s[_i] == ']')
                {
                    _i++;
                    return node;
                }
                while (true)
                {
                    SkipWs();
                    node.Items.Add(ReadValue(depth + 1));
                    SkipWs();
                    if (End) throw Fail("unterminated array");
                    char c = _s[_i++];
                    if (c == ']') return node;
                    if (c != ',') throw Fail("expected , or ]");
                }
            }

            JsonNode ReadObject(int depth)
            {
                _i++;
                var node = new JsonNode { Kind = JsonKind.Object, Members = new Dictionary<string, JsonNode>() };
                SkipWs();
                if (!End && _s[_i] == '}')
                {
                    _i++;
                    return node;
                }
                while (true)
                {
                    SkipWs();
                    if (End || _s[_i] != '"') throw Fail("expected a member name");
                    string key = ReadString();
                    SkipWs();
                    if (End || _s[_i] != ':') throw Fail("expected :");
                    _i++;
                    SkipWs();
                    node.Members[key] = ReadValue(depth + 1);
                    SkipWs();
                    if (End) throw Fail("unterminated object");
                    char c = _s[_i++];
                    if (c == '}') return node;
                    if (c != ',') throw Fail("expected , or }");
                }
            }
        }
    }
}
