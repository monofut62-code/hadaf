using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hadaf.Sim.Data
{
    /// Minimal strict JSON reader for configuration files (the core cannot use engine or
    /// System.Text.Json APIs). Produces Dictionary&lt;string, object&gt;, List&lt;object&gt;, double, string, bool, null.
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            int i = 0;
            var v = Value(text, ref i);
            Ws(text, ref i);
            if (i != text.Length) throw Err(text, i, "trailing characters");
            return v;
        }

        static Exception Err(string s, int i, string msg) => new FormatException($"JSON: {msg} at {i}");

        static void Ws(string s, ref int i)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '﻿') i++;
                else break;
            }
        }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw Err(s, i, "unexpected end");
            char c = s[i];
            if (c == '{') return Obj(s, ref i);
            if (c == '[') return Arr(s, ref i);
            if (c == '"') return Str(s, ref i);
            if (Lit(s, ref i, "true")) return true;
            if (Lit(s, ref i, "false")) return false;
            if (Lit(s, ref i, "null")) return null;
            return Num(s, ref i);
        }

        static bool Lit(string s, ref int i, string lit)
        {
            if (string.CompareOrdinal(s, i, lit, 0, lit.Length) != 0) return false;
            i += lit.Length; return true;
        }

        static Dictionary<string, object> Obj(string s, ref int i)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                if (s[i] != '"') throw Err(s, i, "expected key");
                string k = Str(s, ref i);
                Ws(s, ref i);
                if (s[i++] != ':') throw Err(s, i, "expected ':'");
                d[k] = Value(s, ref i);
                Ws(s, ref i);
                char c = s[i++];
                if (c == '}') return d;
                if (c != ',') throw Err(s, i, "expected ',' or '}'");
            }
        }

        static List<object> Arr(string s, ref int i)
        {
            var l = new List<object>();
            i++; Ws(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(Value(s, ref i));
                Ws(s, ref i);
                char c = s[i++];
                if (c == ']') return l;
                if (c != ',') throw Err(s, i, "expected ',' or ']'");
            }
        }

        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (true)
            {
                if (i >= s.Length) throw Err(s, i, "unterminated string");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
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
                    case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; break;
                    default: throw Err(s, i, "bad escape");
                }
            }
        }

        static double Num(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == start) throw Err(s, i, "unexpected character");
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    /// Typed access with clear errors for missing keys.
    public static class JsonRead
    {
        public static Dictionary<string, object> Obj(object o, string key) =>
            (Dictionary<string, object>)Get(o, key);
        public static float F(object o, string key) => (float)(double)Get(o, key);
        public static int I(object o, string key) => (int)(double)Get(o, key);
        public static string S(object o, string key) => (string)Get(o, key);
        public static object Get(object o, string key)
        {
            if (o is Dictionary<string, object> d && d.TryGetValue(key, out var v)) return v;
            throw new KeyNotFoundException($"config key '{key}' missing");
        }
    }
}
