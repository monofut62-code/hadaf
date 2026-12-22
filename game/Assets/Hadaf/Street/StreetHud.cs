using System.Collections.Generic;
using Hadaf.Localisation;
using Hadaf.Platform;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Street
{
    /// Score, clock and the haiba bar, the short calls ("Nutmeg!"), and the start, pause and result panels.
    /// Our side is always on the left of the bar, because we attack to the right; only the words change with the language.
    [RequireComponent(typeof(UIDocument))]
    public sealed class StreetHud : MonoBehaviour
    {
        public Font Regular, Bold;
        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>(); Localiser _loc;
        VisualElement _top, _fillUs, _fillThem, _knob, _panel, _barBox; Label _us, _them, _sUs, _sThem, _clock, _meter, _pop, _call, _lit;
        readonly Label[] _lines = new Label[8]; float _popAge = 9f, _popLife = 1f; string _popKey; Color _popColour; float _shown; int _flash = -1; float _flashT;
        static readonly Color Ink = new Color(0.07f, 0.06f, 0.10f, 0.82f), Paper = new Color(0.97f, 0.94f, 0.87f), Dim = new Color(0.97f, 0.94f, 0.87f, 0.65f);

        public string Locale => _loc.Table.Locale;
        void Awake()
        {
            foreach (var l in new[] { "en", "ar" }) _tables[l] = StringTable.FromJson(ConfigSource.Read($"loc/{l}.json"));
            SetLanguage(CommandLine.Current.Get("lang", PlayerPrefs.GetString("street.lang", "ar"))); Build(GetComponent<UIDocument>().rootVisualElement);
        }
        public void SetLanguage(string l) { var t = _tables.TryGetValue(l, out var f) ? f : _tables["ar"]; _loc = new Localiser(t, Numerals.Western); }
        public void ToggleLanguage() { SetLanguage(Locale == "ar" ? "en" : "ar"); PlayerPrefs.SetString("street.lang", Locale); Names(); }
        void Names() { _us.text = _loc.Get("street.us"); _them.text = _loc.Get("street.them"); _meter.text = _loc.Get("street.meter"); _lit.text = _loc.Get("street.lit"); foreach (var l in _words) l.languageDirection = Locale == "ar" ? LanguageDirection.RTL : LanguageDirection.LTR; }
        readonly List<Label> _words = new List<Label>();

        Label L(VisualElement to, int size, Color c, bool bold = false)
        {
            var l = new Label { pickingMode = PickingMode.Ignore }; l.style.fontSize = size; l.style.color = c; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.Normal;
            if (bold && Bold) l.style.unityFontDefinition = FontDefinition.FromFont(Bold); to.Add(l); _words.Add(l); return l;
        }
        static void At(VisualElement e, float? top, float? bottom, float left, float right) { var s = e.style; s.position = Position.Absolute; if (top.HasValue) s.top = top.Value; if (bottom.HasValue) s.bottom = bottom.Value; s.left = left; s.right = right; }
        static void Round(VisualElement e, float r) { e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; }

        void Build(VisualElement root)
        {
            root.Clear(); root.style.flexGrow = 1; root.pickingMode = PickingMode.Ignore; if (Regular) root.style.unityFontDefinition = FontDefinition.FromFont(Regular);
            _top = new VisualElement { pickingMode = PickingMode.Ignore }; At(_top, 18, null, 0, 0); _top.style.alignItems = Align.Center; root.Add(_top);
            var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center; row.style.backgroundColor = Ink; Round(row, 14); row.style.paddingLeft = row.style.paddingRight = 22; row.style.height = 66; _top.Add(row);
            _us = L(row, 25, Paper); _us.style.width = 190; _sUs = L(row, 46, StreetView.Us, true); _sUs.style.width = 64; _clock = L(row, 34, Paper, true); _clock.style.width = 130; _sThem = L(row, 46, new Color(1f, 0.42f, 0.42f), true); _sThem.style.width = 64; _them = L(row, 25, Paper); _them.style.width = 190;
            _barBox = new VisualElement(); _barBox.style.width = 620; _barBox.style.height = 26; _barBox.style.marginTop = 8; _barBox.style.backgroundColor = Ink; Round(_barBox, 13); _barBox.style.overflow = Overflow.Hidden; _top.Add(_barBox);
            VisualElement Fill(Color c) { var e = new VisualElement(); e.style.position = Position.Absolute; e.style.top = 4; e.style.bottom = 4; e.style.backgroundColor = c; _barBox.Add(e); return e; }
            _fillUs = Fill(StreetView.Us); _fillUs.style.left = 4; _fillThem = Fill(StreetView.Them); _fillThem.style.right = 4; _knob = Fill(Color.white); _knob.style.width = 6; _knob.style.top = 0; _knob.style.bottom = 0;
            _meter = L(_top, 22, Paper, true); _meter.style.marginTop = 6; _meter.style.backgroundColor = Ink; Round(_meter, 10); _meter.style.paddingLeft = _meter.style.paddingRight = 16; _lit = L(_top, 30, StreetView.Us, true);
            _pop = L(root, 84, Paper, true); At(_pop, 146, null, 0, 0); _call = L(root, 34, Paper, true); At(_call, null, 60, 0, 0);
            foreach (var l in new[] { _lit, _pop, _call }) { l.style.unityTextOutlineColor = new Color(0.05f, 0.04f, 0.08f); l.style.unityTextOutlineWidth = l == _pop ? 2.5f : 1.2f; }
            _panel = new VisualElement(); At(_panel, 0, 0, 0, 0); _panel.style.backgroundColor = new Color(0.05f, 0.04f, 0.09f, 0.72f); _panel.style.alignItems = Align.Center; _panel.style.justifyContent = Justify.Center; root.Add(_panel);
            for (int i = 0; i < _lines.Length; i++) { _lines[i] = L(_panel, i == 0 ? 130 : i == 1 ? 36 : i == 2 ? 34 : i == 3 ? 38 : 25, i == 0 ? StreetView.Us : i < 4 ? Paper : Dim, i < 4); _lines[i].style.marginBottom = i == 1 || i == 3 ? 40 : 10; }
            Names();
        }

        public void Pop(string key, Color c, float life = 1.1f) { _popKey = key; _popColour = c; _popAge = 0f; _popLife = life; }
        /// The bar jumps for the side that has just gained.
        public void Flash(int side) { _flash = side; _flashT = 0.35f; }

        public void Show(StreetMatch m, bool playing, float dt)
        {
            _top.style.display = playing ? DisplayStyle.Flex : DisplayStyle.None; _panel.style.display = playing ? DisplayStyle.None : DisplayStyle.Flex;
            int s = (m.ClockTicks + StreetMatch.Hz - 1) / StreetMatch.Hz; _clock.text = $"{s / 60}:{s % 60:00}"; _clock.style.color = m.Golden || s <= 60 ? new Color(1f, 0.55f, 0.35f) : Paper;
            _sUs.text = m.Score[0].ToString(); _sThem.text = m.Score[1].ToString();
            // While it is lit the bar shows the time that is left of it.
            _shown = Mathf.Lerp(_shown, m.Haiba, 1f - Mathf.Exp(-dt * 9f)); float half = 306f, us = half * (1f + _shown), them = half * (1f - _shown); bool lit = m.LitSide >= 0;
            if (lit) { float f = m.LitTicks / (float)m.T.IgniteTicks; us = m.LitSide == 0 ? 612f * f : 0f; them = m.LitSide == 1 ? 612f * f : 0f; }
            _fillUs.style.width = us; _fillThem.style.width = them; _knob.style.left = us + 1f; _knob.style.display = lit ? DisplayStyle.None : DisplayStyle.Flex;
            _flashT -= dt; float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f); Color Tint(Color c, int side) => Color.Lerp(c, Color.white, _flash == side && _flashT > 0f ? _flashT * 2.4f : m.ReadySide == side || m.LitSide == side ? pulse * 0.45f : 0f);
            _fillUs.style.backgroundColor = Tint(StreetView.Us, 0); _fillThem.style.backgroundColor = Tint(StreetView.Them, 1);
            _lit.style.display = lit && playing ? DisplayStyle.Flex : DisplayStyle.None;
            _call.style.display = playing && m.ReadySide >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (m.ReadySide >= 0) { _call.text = _loc.Get(m.ReadySide == 0 ? "street.ready.us" : "street.ready.them"); _call.style.color = m.ReadySide == 0 ? Color.Lerp(StreetView.Us, Color.white, pulse) : new Color(1f, 0.6f, 0.55f); }
            _popAge += dt; bool pop = playing && _popKey != null && _popAge < _popLife; _pop.style.display = pop ? DisplayStyle.Flex : DisplayStyle.None;
            if (!pop) return;
            bool big = _popLife >= 1.5f; _pop.style.top = !big ? 146 : _popKey == "street.pop.ignite" ? 760 : 300; _pop.style.fontSize = big ? 120 : 62; _pop.text = _loc.Get(_popKey); float grow = 1f + 0.5f * Mathf.Exp(-_popAge * 16f), fade = Mathf.Clamp01((_popLife - _popAge) / 0.25f); _pop.style.scale = new Scale(Vector3.one * grow); var c2 = _popColour; c2.a = fade; _pop.style.color = c2; _pop.style.unityTextOutlineColor = new Color(0.05f, 0.04f, 0.08f, fade);
        }

        void Lines(params string[] t) { for (int i = 0; i < _lines.Length; i++) { _lines[i].text = i < t.Length ? t[i] : ""; _lines[i].style.display = i < t.Length && t[i].Length > 0 ? DisplayStyle.Flex : DisplayStyle.None; } }
        public void Title(int level) => Lines(_loc.Get("street.title"), _loc.Get("street.motto"), _loc.Get("street.start"), _loc.Format("street.level", ("level", _loc.Get("street.level." + level))), _loc.Get("street.help.1"), _loc.Get("street.help.2"), _loc.Get("street.help.3"), _loc.Get("street.help.4"));
        public void Paused() => Lines(_loc.Get("street.paused"), "", "", "", _loc.Get("street.pause.help"), _loc.Get("street.help.1"), _loc.Get("street.help.2"), _loc.Get("street.help.3"));
        public void Result(StreetMatch m) => Lines(_loc.Get(m.Winner == 0 ? "street.win" : m.Winner == 1 ? "street.lose" : "street.draw"), Bidi.Isolate($"{m.Score[0]} - {m.Score[1]}"), _loc.Get("street.again"));
    }
}
