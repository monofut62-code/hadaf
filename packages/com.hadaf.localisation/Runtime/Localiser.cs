using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Hadaf.Sim.Data;

namespace Hadaf.Localisation
{
    public enum TextDirection : byte { Ltr, Rtl }
    public enum Numerals : byte { Western, Eastern }

    /// One language's strings, loaded from data/loc/<locale>.json (Localisation Guide §1).
    public sealed class StringTable
    {
        public readonly string Locale;
        public readonly TextDirection Direction;
        public readonly IReadOnlyDictionary<string, string> Strings;

        StringTable(string locale, TextDirection dir, Dictionary<string, string> strings) { Locale = locale; Direction = dir; Strings = strings; }

        public static StringTable FromJson(string json)
        {
            var root = MiniJson.Parse(json);
            string locale = JsonRead.S(root, "locale");
            string dir = JsonRead.S(root, "direction");
            if (dir != "ltr" && dir != "rtl") throw new FormatException($"direction must be 'ltr' or 'rtl', was '{dir}'");
            var strings = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in JsonRead.Obj(root, "strings")) strings[kv.Key] = (string)kv.Value;
            return new StringTable(locale, dir == "rtl" ? TextDirection.Rtl : TextDirection.Ltr, strings);
        }

        static readonly Regex PlaceholderRx = new Regex(@"\{([a-z_]+)\}", RegexOptions.CultureInvariant);

        /// Placeholder names used in a text, e.g. "{home} vs {away}" -> home, away.
        public static SortedSet<string> Placeholders(string text)
        {
            var set = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Match m in PlaceholderRx.Matches(text)) set.Add(m.Groups[1].Value);
            return set;
        }

        internal static string Replace(string text, Func<string, string> value) =>
            PlaceholderRx.Replace(text, m => value(m.Groups[1].Value) ?? m.Value);
    }

    /// Unicode bidirectional isolates (Localisation Guide §2).
    public static class Bidi
    {
        public const char FirstStrongIsolate = '⁨', PopDirectionalIsolate = '⁩';
        public static string Isolate(string s) => FirstStrongIsolate + s + PopDirectionalIsolate;
    }

    /// Numeral style (Localisation Guide §3). Data and saves always use Western digits.
    public static class Digits
    {
        public static string Apply(string s, Numerals style)
        {
            if (style == Numerals.Western || string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(c >= '0' && c <= '9' ? (char)('٠' + (c - '0')) : c);
            return sb.ToString();
        }
    }

    /// Looks up and formats strings for one language and numeral setting.
    public sealed class Localiser
    {
        public readonly StringTable Table;
        public Numerals Numerals;

        public Localiser(StringTable table, Numerals numerals) { Table = table; Numerals = numerals; }

        /// Default per Localisation Guide §3: Eastern digits for RTL (Arabic), Western otherwise.
        public static Numerals DefaultNumerals(StringTable t) => t.Direction == TextDirection.Rtl ? Numerals.Eastern : Numerals.Western;

        public TextDirection Direction => Table.Direction;

        /// The text for a key; a missing key shows as ⟦key⟧ so it is visible, never a crash.
        public string Get(string key) => Table.Strings.TryGetValue(key, out var s) && s.Length > 0 ? s : "⟦" + key + "⟧";

        /// Fills named placeholders. Each value is converted to the numeral setting and wrapped
        /// in an isolate, so a Latin name or a number cannot reorder the sentence around it.
        public string Format(string key, params (string name, object value)[] args)
        {
            string text = Get(key);
            return StringTable.Replace(text, name =>
            {
                foreach (var (n, v) in args)
                    if (n == name) return Bidi.Isolate(Digits.Apply(ToInvariant(v), Numerals));
                return null;                                    // unknown placeholder stays visible
            });
        }

        /// A score as one isolated unit, home first: "2–1" (Localisation Guide §2).
        public string Score(int home, int away) => Bidi.Isolate(Digits.Apply(home.ToString(CultureInfo.InvariantCulture) + "–" + away.ToString(CultureInfo.InvariantCulture), Numerals));

        static string ToInvariant(object v) => v switch
        {
            null => "",
            string s => s,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => v.ToString(),
        };
    }
}
