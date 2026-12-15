using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Hadaf.Sim.Data;

namespace Hadaf.Persistence
{
    /// Which control does what, by name: one control for every action, no control for two. Giving an action a control
    /// that is in use swaps the two, so nothing is ever left without one.
    public sealed class Bindings
    {
        readonly Dictionary<string, string> _of = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly (string action, string control)[] _defaults;
        public Bindings(params (string action, string control)[] defaults) { _defaults = defaults; Reset(); }

        public IEnumerable<string> Actions => _defaults.Select(d => d.action);
        public string this[string action] => _of[action];
        public void Reset() { foreach (var (a, c) in _defaults) _of[a] = c; }
        public bool IsDefault => _defaults.All(d => _of[d.action] == d.control);

        public void Set(string action, string control)
        {
            if (!_of.TryGetValue(action, out string old)) return;
            foreach (var a in Actions) if (a != action && _of[a] == control) _of[a] = old;
            _of[action] = control;
        }

        internal void Write(StringBuilder sb) => sb.Append('{').Append(string.Join(",", _defaults.Select(d => "\"" + d.action + "\":\"" + _of[d.action] + "\""))).Append('}');

        /// Takes a saved set only as a whole: every action once and no control twice. Else the original one stays.
        internal void Read(object o)
        {
            if (!(o is Dictionary<string, object> d)) return;
            var got = Actions.Select(a => d.TryGetValue(a, out var v) ? v as string : null).ToList();
            if (got.Any(string.IsNullOrEmpty) || got.Distinct().Count() != got.Count || got.Any(g => !g.All(char.IsLetterOrDigit))) return;
            int i = 0; foreach (var a in Actions.ToList()) _of[a] = got[i++];
        }
    }

    /// Every setting of the game and its file format. Values outside their range, and parts that are missing, read as the original value.
    public sealed class GameSettings
    {
        public const string Format = "hadaf.settings"; public const int Version = 1;

        // Graphics. Width 0: the screen's own resolution.
        public string Quality = "medium"; public int RenderScale = 100; public int Width, Height; public bool Windowed;
        // Audio, 0 to 100
        public int Master = 100, Crowd = 100, Effects = 100;
        // Accessibility
        public int TextPercent = 100; public bool ColourBlind, ReduceMotion;
        /// One press starts and another ends what otherwise needs a button held: the sprint, the power of a shot.
        public bool SprintToggle, ShotToggle;
        // Language: "" is the system's; digits "auto", "western" or "eastern"
        public string Language = "", Digits = "auto";

        public static readonly string[] Qualities = { "low", "medium", "high" }, DigitStyles = { "auto", "western", "eastern" }, Languages = { "en", "ar" };
        public static readonly int[] RenderScales = { 50, 60, 75, 85, 100 }, TextPercents = { 100, 110, 125, 150 };
        public static int PresetScale(string quality) => quality == "low" ? 75 : 100;

        /// Control names are those of the Input System's Key and GamepadButton.
        public readonly Bindings Keys = new Bindings(("up", "W"), ("down", "S"), ("left", "A"), ("right", "D"), ("sprint", "LeftShift"), ("pass", "J"), ("lob", "K"),
            ("through", "L"), ("shoot", "Space"), ("tackle", "H"), ("slide", "N"), ("swap", "Q"), ("camera", "C"));
        public readonly Bindings Pad = new Bindings(("pass", "South"), ("shoot", "West"), ("lob", "East"), ("through", "North"), ("sprint", "RightTrigger"), ("swap", "LeftShoulder"),
            ("camera", "RightStick"), ("pause", "Start"));

        public string ToJson()
        {
            var sb = new StringBuilder("{");
            void N(string k, int v) => sb.Append('"').Append(k).Append("\":").Append(v.ToString(CultureInfo.InvariantCulture)).Append(',');
            void B(string k, bool v) => sb.Append('"').Append(k).Append("\":").Append(v ? "true" : "false").Append(',');
            void S(string k, string v) => sb.Append('"').Append(k).Append("\":\"").Append(v).Append("\",");
            S("quality", Quality); N("renderScale", RenderScale); N("width", Width); N("height", Height); B("windowed", Windowed);
            N("master", Master); N("crowd", Crowd); N("effects", Effects);
            N("text", TextPercent); B("colourBlind", ColourBlind); B("reduceMotion", ReduceMotion); B("sprintToggle", SprintToggle); B("shotToggle", ShotToggle);
            S("language", Language); S("digits", Digits);
            sb.Append("\"keys\":"); Keys.Write(sb); sb.Append(",\"pad\":"); Pad.Write(sb);
            return sb.Append('}').ToString();
        }

        public static GameSettings FromJson(string json)
        {
            var s = new GameSettings();
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return s;
            int N(string k, int was, int lo, int hi) => d.TryGetValue(k, out var v) && v is double x && x >= lo && x <= hi ? (int)x : was;
            bool B(string k) => d.TryGetValue(k, out var v) && v is bool b && b;
            string S(string k, string was, string[] of) => d.TryGetValue(k, out var v) && v is string t && of.Contains(t) ? t : was;
            s.Quality = S("quality", s.Quality, Qualities); s.RenderScale = N("renderScale", PresetScale(s.Quality), RenderScales[0], 100);
            s.Width = N("width", 0, 640, 16384); s.Height = N("height", 0, 360, 16384); if (s.Width == 0 || s.Height == 0) s.Width = s.Height = 0;
            s.Windowed = B("windowed");
            s.Master = N("master", 100, 0, 100); s.Crowd = N("crowd", 100, 0, 100); s.Effects = N("effects", 100, 0, 100);
            s.TextPercent = N("text", 100, 100, 150); s.ColourBlind = B("colourBlind"); s.ReduceMotion = B("reduceMotion"); s.SprintToggle = B("sprintToggle"); s.ShotToggle = B("shotToggle");
            s.Language = S("language", "", Languages); s.Digits = S("digits", "auto", DigitStyles);
            s.Keys.Read(d.TryGetValue("keys", out var k2) ? k2 : null); s.Pad.Read(d.TryGetValue("pad", out var p2) ? p2 : null);
            return s;
        }

        public void Save(string path) => SaveFile.Write(path, Format, Version, ToJson());

        /// Never fails: without a usable file these are the original settings, and `error` says what was wrong with it.
        public static GameSettings Load(string path, out string error)
        {
            var f = SaveFile.Read(path, Format);
            error = f.Error;
            if (f.Body == null) return new GameSettings();
            try { return FromJson(f.Body); } catch (Exception e) { error = e.Message; return new GameSettings(); }
        }
    }
}
