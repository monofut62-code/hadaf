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
        VisualElement _top, _fillUs, _fillThem, _knob, _panel, _barBox; Label _teach, _us, _them, _sUs, _sThem, _clock, _meter, _pop, _call, _lit;
        float _popAge = 9f, _popLife = 1f; string _popKey, _popText; int _next = -1; Color _popColour; float _shown; int _flash = -1; float _flashT;
        // Lime white on cobalt, ochre for what counts, green for what is new or done: the colours of old Tunisian tiles.
        static readonly Color Ink = new Color(0.030f, 0.095f, 0.235f, 0.88f), Paper = new Color(0.97f, 0.95f, 0.90f), Dim = new Color(0.97f, 0.95f, 0.90f, 0.74f), Cobalt = new Color(0.045f, 0.165f, 0.405f, 0.95f), Leaf = new Color(0.36f, 0.80f, 0.55f), Clay = new Color(0.80f, 0.33f, 0.18f);

        /// What to press for an action, on the pad or the keyboard, whichever is in the player's hands.
        public System.Func<string, string> Press = a => a;
        public string Locale => _loc.Table.Locale;
        void Awake()
        {
            foreach (var l in new[] { "en", "ar" }) _tables[l] = StringTable.FromJson(ConfigSource.Read($"loc/{l}.json"));
            SetLanguage(CommandLine.Current.Get("lang", PlayerPrefs.GetString("street.lang", "ar"))); Build(GetComponent<UIDocument>().rootVisualElement);
        }
        public void SetLanguage(string l) { var t = _tables.TryGetValue(l, out var f) ? f : _tables["ar"]; _loc = new Localiser(t, Numerals.Western); }
        public void ToggleLanguage() { SetLanguage(Locale == "ar" ? "en" : "ar"); PlayerPrefs.SetString("street.lang", Locale); Names(); }
        /// Who we play, and the colour of his side of the bar.
        public void Rival(string key, Color c) { _themKey = key; _themColour = c; if (_sThem == null) return; /* not built yet: Build does it */ _sThem.style.color = Color.Lerp(c, Color.white, 0.3f); Names(); } string _themKey = "street.them"; Color _themColour = StreetView.Them;
        /// Two people against each other: they stand over the score by number, and what is said is said to both.
        public bool Versus { get => _versus; set { _versus = value; if (_us != null) Names(); } } bool _versus;
        /// What to press to light a side's haiba, when two play.
        public System.Func<int, string> Light;
        public string Player(int n) => _loc.Format("street.two.player", ("n", n));
        void Names() { _next = -1; _us.text = _versus ? Player(1) : _loc.Get("street.us"); _them.text = _versus ? Player(2) : _loc.Get(_themKey); _meter.text = _loc.Get("street.meter"); _lit.text = _loc.Get("street.lit"); foreach (var l in _words) l.languageDirection = Locale == "ar" ? LanguageDirection.RTL : LanguageDirection.LTR; }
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
            _mine = L(root, 28, Paper, true); _mine.style.position = Position.Absolute; _mine.style.left = 34; _mine.style.bottom = 30; _mine.style.backgroundColor = Ink; Round(_mine, 10); _mine.style.paddingLeft = _mine.style.paddingRight = 18; _mine.style.paddingTop = _mine.style.paddingBottom = 6; _mine.style.display = DisplayStyle.None; _mineKey = null;
            _task = L(root, 28, StreetView.Us, true); _task.style.position = Position.Absolute; _task.style.right = 34; _task.style.bottom = 30; _task.style.backgroundColor = Ink; Round(_task, 10); _task.style.paddingLeft = _task.style.paddingRight = 18; _task.style.paddingTop = _task.style.paddingBottom = 6; _task.style.display = DisplayStyle.None; _taskText = null;
            var low = new VisualElement { pickingMode = PickingMode.Ignore }; At(low, null, 130, 0, 0); low.style.alignItems = Align.Center; root.Add(low);
            _said = new VisualElement { pickingMode = PickingMode.Ignore }; _said.style.backgroundColor = Ink; Round(_said, 16); _said.style.paddingLeft = _said.style.paddingRight = 40; _said.style.paddingTop = 12; _said.style.paddingBottom = 18; _said.style.maxWidth = 1300; _said.style.minWidth = 520; _said.style.display = DisplayStyle.None; low.Add(_said);
            _sayer = L(_said, 28, StreetView.Us, true); _saying = L(_said, 38, Paper); _sayKeys = L(root, 24, Dim); At(_sayKeys, null, 34, 0, 0); _sayKeys.style.display = DisplayStyle.None;
            var under = new VisualElement { pickingMode = PickingMode.Ignore }; At(under, null, 120, 0, 0); under.style.alignItems = Align.Center; root.Add(under);
            _teach = L(under, 34, Paper, true); _teach.style.backgroundColor = Ink; Round(_teach, 14); _teach.style.paddingLeft = _teach.style.paddingRight = 30; _teach.style.paddingTop = _teach.style.paddingBottom = 12; _teach.style.maxWidth = 1300; _teach.style.display = DisplayStyle.None;
            _dark = new VisualElement { pickingMode = PickingMode.Ignore }; At(_dark, 0, 0, 0, 0); _dark.style.backgroundColor = Color.black; root.Add(_dark); Dip(0f);
            _panel = new VisualElement(); At(_panel, 0, 0, 0, 0);
            _shade = new VisualElement { pickingMode = PickingMode.Ignore }; At(_shade, 0, 0, 0, 0); _shade.generateVisualContent += Sheet; _panel.Add(_shade);
            _keys = L(_panel, 22, Dim); At(_keys, null, 34, 110, 110); _version = L(_panel, 22, Dim); At(_version, null, 34, 110, 110); _panel.style.alignItems = Align.Center; _panel.style.justifyContent = Justify.Center; root.Add(_panel);
            _head = L(_panel, 120, Paper, true); _mark = new VisualElement { pickingMode = PickingMode.Ignore }; _mark.style.width = 210; _mark.style.height = 12; _mark.style.marginTop = 2; _mark.style.marginBottom = 16; _mark.generateVisualContent += Mark; _panel.Add(_mark); _sub = L(_panel, 34, Paper); _sub.style.marginBottom = 26; _sub.style.maxWidth = 1250; _list = new VisualElement(); _list.style.alignItems = Align.Center; _panel.Add(_list);
            for (int i = 0; i < Rows; i++)
            {
                var r = new VisualElement(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.justifyContent = Justify.Center; Round(r, 12); r.style.marginBottom = 7; int at = i; r.generateVisualContent += c => Slab(c, at); _list.Add(r); _row[i] = r;
                for (int c = 0; c < 3; c++) { var l = L(r, 30, Paper); Round(l, 9); l.style.height = 46; _cell[i, c] = l; }
            }
            _foot = L(_panel, 24, Dim); _foot.style.marginTop = 22; _foot.style.maxWidth = 1500;
            foreach (bool top in new[] { true, false }) { var b = new VisualElement { pickingMode = PickingMode.Ignore }; At(b, top ? 0 : (float?)null, top ? (float?)null : 0, 0, 0); b.style.height = 0; b.style.backgroundColor = Color.black; root.Add(b); _bars[top ? 0 : 1] = b; }
            _again = L(root, 40, StreetView.Us, true); At(_again, 26, null, 60, 60); _again.style.unityTextAlign = TextAnchor.MiddleLeft;
            Rival(_themKey, _themColour);
        }

        /// The line of the first match, or null; `well`: it has just been done.
        string _teachKey, _teachText;
        public void Teach(string key, bool well)
        {
            // Asked anew a few times a second: he may take up the pad or change the language in the middle of it.
            if (key != _teachKey || Time.frameCount % 15 == 0) { _teachKey = key; _teachText = key == null ? null : _loc.Format(key, Named("pass", "shoot", "skill", "sprint", "ignite")); } string s = _teachText;
            _teach.style.display = s == null || _popAge < _popLife && _popLife >= 1.5f ? DisplayStyle.None : DisplayStyle.Flex; if (s == null) return; if (_teach.text != s) _teach.text = s; _teach.style.color = well ? new Color(0.55f, 1f, 0.6f) : Paper;
        }
        /// A line of our own in the same place: who plays with what.
        public void Say(string line) { _teachKey = null; _teachText = line; _teach.style.display = line == null ? DisplayStyle.None : DisplayStyle.Flex; if (line == null) return; if (_teach.text != line) _teach.text = line; _teach.style.color = Paper; }
        /// "Player 2: keyboard", in his colour.
        public string Who(int n, string with, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{(n == 1 ? "\u25BC" : "\u25BC\u25BC")} {Player(n)}</color>  {Bidi.Isolate(with)}";
        /// One tie of the cup: "The Sea 3 - 1 The Market", each figure beside its own side in both ways of writing.
        public string Tie(string a, int ga, string b, int gb) => ga < 0 ? a + "  -  " + b : $"{a}  {Bidi.Isolate(ga.ToString())} - {Bidi.Isolate(gb.ToString())}  {b}";
        public string Fill(string key, string name) => _loc.Format(key, ("name", Bidi.Isolate(name)));
        public string Prizes(int stars, int cups) => _loc.Format("street.cup.prizes", ("stars", stars), ("cups", cups));
        /// A sentence with somebody's name in it.
        public string Named(string key, string name) => _loc.Format(key, ("name", Bidi.Isolate(_loc.Get(name))));
        public void Pop(string key, Color c, float life = 1.1f, string name = null) { _popKey = key; _popText = name == null ? _loc.Get(key) : Named(key, name); _popColour = c; _popAge = 0f; _popLife = life; }
        /// The bar jumps for the side that has just gained.
        /// He asked to light it too early: say so for a moment.
        public void NotYet(int side = 0) { _early = 1.3f; _earlySide = side; Flash(side); } float _early; int _earlySide;
        public void Flash(int side) { _flash = side; _flashT = 0.35f; }

        VisualElement _said; Label _sayer, _saying, _sayKeys; float _saidLeft;
        /// Somebody of the story speaks: his name in his side's colour and the line under it (null: nobody). Stays until the next one, or `seconds`.
        public void Speak(string name, string key, Color c, float seconds = 0f)
        {
            _saidLeft = seconds; _said.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex; if (key == null) return;
            _sayer.style.display = name == null ? DisplayStyle.None : DisplayStyle.Flex; if (name != null) _sayer.text = _loc.Get(name); _sayer.style.color = Color.Lerp(c, Color.white, 0.25f); _saying.text = _loc.Get(key); bool small = seconds > 0f; _saying.style.fontSize = small ? 26 : 38; _sayer.style.fontSize = small ? 20 : 28; _said.style.minWidth = small ? 0 : 520; _said.style.paddingTop = small ? 4 : 12; _said.style.paddingBottom = small ? 7 : 18; _said.style.marginBottom = small ? -100 : 0;
        }
        /// A scene of the story: between black bars, no page over it.
        public bool Scene;
        public bool Said => _said.style.display == DisplayStyle.Flex;
        Label _task; string _taskText;
        /// In the other corner: the day's challenge and how far he is with it. Null: nothing.
        public void Task(string text, bool well) { _task.style.color = well ? new Color(0.55f, 1f, 0.6f) : StreetView.Us; if (text == _taskText) return; _taskText = text; _task.style.display = text == null ? DisplayStyle.None : DisplayStyle.Flex; if (text != null) _task.text = text; }
        /// The challenge in words.
        public string Task(StreetDaily d) => _loc.Format("street.day.task." + (int)d.Task, ("need", d.Need), ("seconds", d.Seconds));
        public string Days(int streak, int days) => _loc.Format("street.day.run", ("streak", streak), ("days", days));
        Label _mine; string _mineKey;
        /// In the corner: the man he holds, and what that man is good at. Null: nothing.
        public void Mine(string name, string kind) { string k = name == null ? null : name + kind + Locale; if (k == _mineKey) return; _mineKey = k; _mine.style.display = k == null ? DisplayStyle.None : DisplayStyle.Flex; if (k != null) _mine.text = Man(name, kind); }
        public string Man(string name, string kind) => _loc.Get(name) + " \u2022 " + _loc.Get(kind);

        int _secs = -1, _goalsUs = -1, _goalsThem = -1;
        public void Show(StreetMatch m, bool playing, float dt, bool replay = false)
        {
            _sayKeys.style.display = Scene ? DisplayStyle.Flex : DisplayStyle.None; if (Scene) { _sayKeys.BringToFront(); _sayKeys.text = _loc.Format("street.scene.keys", Named(new[] { "pass", "skill" })); }
            if (_slab >= 0 && _slabAge < 0.2f) { _slabAge += dt; _row[_slab].MarkDirtyRepaint(); }
            // Between black bars: seen again.
            if (_saidLeft > 0f && ((_saidLeft -= dt) <= 0f || !playing)) Speak(null, null, Paper); _bar = Mathf.MoveTowards(_bar, replay || Scene ? 1f : 0f, dt * 5f); foreach (var b in _bars) b.style.height = 104f * Mathf.SmoothStep(0f, 1f, _bar); _again.style.display = replay ? DisplayStyle.Flex : DisplayStyle.None; if (replay) _again.text = _loc.Get("street.replay");
            _top.style.display = playing ? DisplayStyle.Flex : DisplayStyle.None; Move(!(playing || replay || Scene), dt);
            int s = (m.ClockTicks + StreetMatch.Hz - 1) / StreetMatch.Hz; if (s != _secs) { _secs = s; _clock.text = $"{s / 60}:{s % 60:00}"; } _clock.style.color = m.Golden || s <= m.T.LastSeconds ? new Color(1f, 0.55f, 0.35f) : Paper;
            if (m.Score[0] != _goalsUs) { _goalsUs = m.Score[0]; _sUs.text = _goalsUs.ToString(); } if (m.Score[1] != _goalsThem) { _goalsThem = m.Score[1]; _sThem.text = _goalsThem.ToString(); }   // a new text only when it changes
            // In a match that grows, how long till our next man.
            int next = m.NextIn(0); next = next < 0 ? -1 : (next + StreetMatch.Hz - 1) / StreetMatch.Hz; if (next != _next) { _next = next; _meter.text = next < 0 ? _loc.Get("street.meter") : _loc.Format("street.next", ("seconds", next)); }
            // While it is lit the bar shows the time that is left of it.
            _shown = Mathf.Lerp(_shown, m.Haiba, 1f - Mathf.Exp(-dt * 9f)); float half = 306f, us = half * (1f + _shown), them = half * (1f - _shown); bool lit = m.LitSide >= 0;
            if (lit) { float f = m.LitTicks / (float)m.T.IgniteTicks; us = m.LitSide == 0 ? 612f * f : 0f; them = m.LitSide == 1 ? 612f * f : 0f; }
            _fillUs.style.width = us; _fillThem.style.width = them; _knob.style.left = us + 1f; _knob.style.display = lit ? DisplayStyle.None : DisplayStyle.Flex;
            _flashT -= dt; float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f); Color Tint(Color c, int side) => Color.Lerp(c, Color.white, _flash == side && _flashT > 0f ? _flashT * 2.4f : m.ReadySide == side || m.LitSide == side ? pulse * 0.45f : 0f);
            _fillUs.style.backgroundColor = Tint(StreetView.Us, 0); _fillThem.style.backgroundColor = Tint(_themColour, 1);
            _lit.style.display = lit && playing ? DisplayStyle.Flex : DisplayStyle.None;
            _early -= dt; bool early = _early > 0f && m.ReadySide != _earlySide && m.LitSide < 0; _call.style.display = playing && (m.ReadySide >= 0 || early) ? DisplayStyle.Flex : DisplayStyle.None;
            if (early) { _call.text = _loc.Get("street.ready.not"); _call.style.color = _earlySide == 1 ? Color.Lerp(_themColour, Color.white, 0.35f) : StreetView.Us; }
            else if (m.ReadySide >= 0 && _versus) { _call.text = _loc.Format("street.two.ready", ("n", m.ReadySide + 1), ("ignite", Bidi.Isolate(Light(m.ReadySide)))); _call.style.color = Color.Lerp(m.ReadySide == 0 ? StreetView.Us : Color.Lerp(_themColour, Color.white, 0.35f), Color.white, pulse); }
            else if (m.ReadySide >= 0) { _call.text = m.ReadySide == 0 ? _loc.Format("street.ready.us", ("ignite", Bidi.Isolate(Light != null ? Light(0) : Press("ignite")))) : _loc.Get("street.ready.them"); _call.style.color = m.ReadySide == 0 ? Color.Lerp(StreetView.Us, Color.white, pulse) : new Color(1f, 0.6f, 0.55f); }
            _popAge += dt; bool pop = playing && _popKey != null && _popAge < _popLife; _pop.style.display = pop ? DisplayStyle.Flex : DisplayStyle.None;
            if (!pop) return;
            bool big = _popLife >= 1.5f; _pop.style.top = !big ? 146 : _popKey == "street.pop.golden" ? 300 : 800; _pop.style.fontSize = big ? 120 : 62; _pop.text = _popText; float grow = 1f + 0.5f * Mathf.Exp(-_popAge * 16f), fade = Mathf.Clamp01((_popLife - _popAge) / 0.25f); _pop.style.scale = new Scale(Vector3.one * grow); var c2 = _popColour; c2.a = fade; _pop.style.color = c2; _pop.style.unityTextOutlineColor = new Color(0.05f, 0.04f, 0.08f, fade);
        }

        // ------------------------------------------------------------------ panels
        const int Rows = 14; readonly VisualElement[] _row = new VisualElement[Rows], _bars = new VisualElement[2]; readonly Label[,] _cell = new Label[Rows, 3]; Label _head, _sub, _foot, _again; VisualElement _list; float _bar;
        static readonly Color On = new Color(0.97f, 0.95f, 0.90f, 1f), Dark = new Color(0.035f, 0.12f, 0.31f, 1f), Off = new Color(1f, 1f, 1f, 0.07f);
        public string Text(string key) => _loc.Get(key);
        public string Help() => string.Join("\n", _loc.Format("street.help.1", Named("pass", "shoot", "lob", "sprint")), _loc.Format("street.help.2", Named("skill", "switch", "ignite")), _loc.Format("street.help.4", Named("skill")), _loc.Get("street.help.3"));
        (string, object)[] Named(params string[] a) { var r = new (string, object)[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = (a[i], Bidi.Isolate(Press(a[i]))); return r; }

        /// A list of rows with one lit; a row with a value shows it between arrows, to be changed left and right; one that starts with = is only shown.
        public void Menu(string head, string sub, string foot, int lit, params (string label, string value)[] rows) => List(false, head, sub, foot, lit, rows);
        /// The same as a page of its own: down one side, the side the language starts from, and the roof stays in sight beside it.
        public void Page(string head, string sub, string foot, int lit, params (string label, string value)[] rows) => List(true, head, sub, foot, lit, rows);
        void List(bool side, string head, string sub, string foot, int lit, (string label, string value)[] rows)
        {
            if (!Turned(side)) return; Frame(head, 120, sub, foot, rows.Length, side); float all = side ? 600 : 580, wide = 290; foreach (var r in rows) if (r.value != null && r.value.Length > 18) wide = 400; if (side) { _keys.text = _loc.Format("street.menu.keys", Named(new[] { "pass", "skill" })); _version.text = Bidi.Isolate("v" + Application.version); }
            for (int i = 0; i < rows.Length; i++)
            {
                bool v = rows[i].value != null, on = i == lit; _row[i].style.width = side ? 640 : 620; _out[i] = side && on ? 16f : 0f; Cell(i, 0, rows[i].label, v ? all - wide : all, on ? Dark : Paper, Color.clear); Cell(i, 1, !v ? null : rows[i].value.StartsWith("=") ? rows[i].value.Substring(1) : "\u2039  " + rows[i].value + "  \u203a", wide, on ? Dark : StreetView.Us, Color.clear); Cell(i, 2, null, 0, Paper, Color.clear);
            }
            Lit(lit);
        }

        /// The first page: what one plays in large letters, one under the other; from row `small` on, the rest beside one another below.
        /// A value after = is only shown, after + too, as something new.
        public void Home(string head, string sub, string foot, int lit, int small, params (string label, string value)[] rows)
        {
            if (!Turned(true)) return; string key = string.Join("|", rows) + head + sub + foot + lit; if (_home && key == _homeKey) return; _homeKey = key; _toHome = true; Page(head, sub, foot, lit, rows); _toHome = false; _home = true; _head.style.fontSize = 168; _list.style.flexDirection = _rtl ? FlexDirection.RowReverse : FlexDirection.Row; _list.style.flexWrap = Wrap.Wrap; _list.style.width = 664;
            for (int i = 0; i < rows.Length; i++)
            {
                bool big = i < small, on = i == lit; string v = rows[i].value; _row[i].style.width = big ? 640 : 205; _row[i].style.height = big ? 66 : 52; _row[i].style.marginBottom = 2; _row[i].style.marginTop = i >= small ? 18 : 0; _row[i].style.marginRight = _rtl || big ? 0 : 8; _row[i].style.marginLeft = _rtl && !big ? 8 : 0;
                Cell(i, 0, rows[i].label, !big ? 180 : v == null ? 610 : 440, on ? Dark : big ? Paper : Dim, Color.clear); _cell[i, 0].style.fontSize = big ? on ? 42 : 38 : 26; _cell[i, 0].style.height = big ? 62 : 46; if (Bold && big) _cell[i, 0].style.unityFontDefinition = FontDefinition.FromFont(Bold);
                if (v != null) { bool fresh = v.StartsWith("+"); Cell(i, 1, v.Substring(1), 150, on ? Dark : fresh ? Leaf : StreetView.Us, Color.clear); _cell[i, 1].style.fontSize = 28; }
            }
        }

        // ------------------------------------------------------------------ what the pages are painted on
        VisualElement _mark; bool _home, _toHome; string _homeKey; int _slab = -1; float _slabAge; const float Lean = 110f;
        void Lit(int lit) { if (lit == _slab) return; if (_slab >= 0 && _slab < Rows) _row[_slab].MarkDirtyRepaint(); _slab = lit; _slabAge = 0f; if (lit >= 0 && lit < Rows) _row[lit].MarkDirtyRepaint(); }

        static void Shape(Painter2D p, Color c, params Vector2[] at) { p.fillColor = c; p.BeginPath(); p.MoveTo(at[0]); for (int i = 1; i < at.Length; i++) p.LineTo(at[i]); p.ClosePath(); p.Fill(); }

        /// A leaning sheet of cobalt with a band of tiles down its edge; in the middle of the screen it has no band.
        void Sheet(MeshGenerationContext c)
        {
            var p = c.painter2D; float w = _shade.contentRect.width, h = _shade.contentRect.height; if (w < 10f || h < 10f) return; Vector2 V(float x, float y) => new Vector2(_side && _rtl ? w - x : x, y);
            if (!_side) { float half = 690f, mid = w * 0.5f, lean = Lean * 0.5f; Shape(p, new Color(0.02f, 0.05f, 0.13f, 0.45f), V(0, 0), V(w, 0), V(w, h), V(0, h)); Shape(p, Cobalt, V(mid - half + lean, 0), V(mid + half + lean, 0), V(mid + half - lean, h), V(mid - half - lean, h)); foreach (float s in new[] { -1f, 1f }) Shape(p, StreetView.Us, V(mid + s * half + lean - 4, 0), V(mid + s * half + lean + 4, 0), V(mid + s * half - lean + 4, h), V(mid + s * half - lean - 4, h)); return; }
            float top = 900f, low = top - Lean; const float Band = 58f; Shape(p, Cobalt, V(0, 0), V(top, 0), V(low, h), V(0, h)); Shape(p, Paper, V(top, 0), V(top + Band, 0), V(low + Band, h), V(low, h));
            Shape(p, StreetView.Us, V(top + Band, 0), V(top + Band + 7, 0), V(low + Band + 7, h), V(low + Band, h)); int n = Mathf.CeilToInt(h / Band); float step = h / n;
            // Eight-pointed stars: two squares, one turned.
            for (int i = 0; i < n; i++)
            {
                float y = (i + 0.5f) * step, x = Mathf.Lerp(top, low, y / h) + Band * 0.5f, r = Band * 0.43f; Color k = i % 2 == 0 ? new Color(0.06f, 0.24f, 0.58f) : new Color(0.10f, 0.45f, 0.30f);
                foreach (float turn in new[] { 0f, 45f }) { var q = new Vector2[4]; for (int j = 0; j < 4; j++) { float a = (turn + j * 90f) * Mathf.Deg2Rad; q[j] = V(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); } Shape(p, k, q); }
                var d = new Vector2[4]; for (int j = 0; j < 4; j++) { float a = (45f + j * 90f) * Mathf.Deg2Rad; d[j] = V(x + Mathf.Cos(a) * r * 0.42f, y + Mathf.Sin(a) * r * 0.42f); } Shape(p, i % 2 == 0 ? StreetView.Us : Paper, d);
            }
        }

        /// Three strokes under a heading.
        void Mark(MeshGenerationContext c)
        {
            var p = c.painter2D; float w = _mark.contentRect.width, h = _mark.contentRect.height, x = 0f; foreach (var (wide, k) in new[] { (110f, StreetView.Us), (52f, Leaf), (26f, Clay) }) { float a = x, b = x + wide; Vector2 V(float u, float y) => new Vector2(_side && _rtl ? w - u : u, y); Shape(p, k, V(a + 7, 0), V(b + 7, 0), V(b, h), V(a, h)); x = b + 7f; }
        }

        /// Under the chosen row: a leaning slab of lime that runs out from the side one reads from, with an ochre end.
        void Slab(MeshGenerationContext c, int row)
        {
            if (row != _slab) return; var r = _row[row].contentRect; float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(_slabAge / 0.14f), 3f), w = r.width * Mathf.Lerp(0.55f, 1f, k), h = r.height, s = h * 0.20f; bool back = _rtl; Vector2 V(float x, float y) => new Vector2(back ? r.width - x : x, y);
            Shape(c.painter2D, On, V(s, 0), V(w + s, 0), V(w - s, h), V(-s, h)); Shape(c.painter2D, StreetView.Us, V(s - 12, 0), V(s, 0), V(-s, h), V(-s - 12, h));
        }

        /// The buttons: what it does, the key, the pad's button. `col`: 0 the key, 1 the pad.
        public void Controls(StreetControls c, int lit, int col)
        {
            if (!Turned(false)) return; int ways = StreetControls.Ways.Length, n = ways + StreetControls.Actions.Length; Frame(_loc.Get("street.controls"), 64, c.Pad == null ? "" : Bidi.Isolate(c.PadProduct),
                _loc.Get(c.Asking == null ? "street.controls.hint" : !c.AskingPad ? "street.controls.press.key" : c.Asking == "up" || c.Asking == "right" ? "street.controls.press." + c.Asking : "street.controls.press.pad"), n + 2);
            // the names over their columns
            if (_heads == null) { _heads = new VisualElement(); _heads.style.justifyContent = Justify.Center; for (int i = 0; i < 3; i++) { var l = new Label(); l.style.width = i == 0 ? 330 : 250; l.style.fontSize = 24; l.style.color = StreetView.Us; l.style.marginLeft = l.style.marginRight = 6; l.style.unityTextAlign = TextAnchor.MiddleCenter; _heads.Add(l); _words.Add(l); } _list.Insert(_list.IndexOf(_row[0]), _heads); }
            _heads.style.display = DisplayStyle.Flex; _heads.style.flexDirection = _row[0].style.flexDirection; var dir = Locale == "ar" ? LanguageDirection.RTL : LanguageDirection.LTR; for (int i = 0; i < 3; i++) { var l = (Label)_heads[i]; l.languageDirection = dir; l.text = i == 0 ? "" : _loc.Get(i == 1 ? "street.controls.key" : c.Pad == null ? "street.controls.nopad" : "street.controls.pad"); }
            _foot.style.color = c.Asking != null ? StreetView.Us : Dim; _foot.style.fontSize = c.Asking != null ? 36 : 24;
            for (int i = 0; i < n + 2; i++)
            {
                _row[i].style.width = 900; _out[i] = 0f; bool on = i == lit;
                if (i >= n) { Cell(i, 0, _loc.Get(i == n ? "street.menu.defaults" : "street.menu.back"), 860, on ? Dark : Paper, Color.clear); Cell(i, 1, null, 0, Paper, Color.clear); Cell(i, 2, null, 0, Paper, Color.clear); continue; }
                string a = i < ways ? StreetControls.Ways[i] : StreetControls.Actions[i - ways], pad = c.Pad == null ? "-" : i < ways ? _loc.Get("street.controls.stick") : Bidi.Isolate(c.PadName(a)); bool ask = on && c.Asking != null;
                Cell(i, 0, _loc.Get("street.act." + a), 330, on ? StreetView.Us : Paper, Color.clear); Cell(i, 1, ask && !c.AskingPad ? "..." : Bidi.Isolate(c.KeyName(a)), 250, on && col == 0 ? Dark : Paper, on && col == 0 ? On : Off); Cell(i, 2, ask && c.AskingPad ? "..." : pad, 250, on && col == 1 ? Dark : c.Pad == null ? Dim : Paper, on && col == 1 ? On : Off);
            }
            Lit(lit >= n ? lit : -1);
        }

        // ------------------------------------------------------------------ from one page to the next
        // The old lines leave, the new ones come in one after the other; the sheet stays where it is, or runs in from its edge when there was none.
        // Only the picture waits: what is pressed counts at once.
        const float Leave = 0.09f, Enter = 0.24f, Step = 0.02f, Run = 0.30f, Shut = 0.18f;
        int _place = -1, _want = -1; float _way = 1f, _left, _in = 9f, _sheet; bool _leaving, _swap, _open; readonly float[] _out = new float[Rows], _at = new float[Rows];
        /// Which page is wanted; `deeper`: further in, else back. To be told before the page is drawn.
        public void Turn(int place, bool deeper) { if (place == _want) return; _want = place; _way = deeper ? 1f : -1f; }
        bool Turned(bool side)
        {
            if (_place != _want && _open && _sheet > 0f && _left < 1f) { _leaving = true; _swap = side != _side; return false; }
            if (_place != _want) { _place = _want; _left = 0f; _in = 0f; _homeKey = null; if (_swap) _sheet = 0f; }
            _leaving = _swap = false; return true;
        }
        static float Ease(float k) { k = 1f - Mathf.Clamp01(k); return 1f - k * k * k; }
        void Move(bool open, float dt)
        {
            _open = open; if (open && _place != _want && !_leaving && _sheet <= 0f) { _panel.style.display = DisplayStyle.None; return; }   // nothing drawn for it yet
            bool still = _sheet == (open ? 1f : 0f) && !_leaving && _left == 0f && _in > 1f; if (!open && _sheet > 0f) still = false;
            _sheet = Mathf.MoveTowards(_sheet, open ? 1f : 0f, dt / (open ? Run : Shut)); _left = Mathf.MoveTowards(_left, _leaving ? 1f : 0f, dt / Leave); _in += dt;
            _panel.style.display = open || _sheet > 0f ? DisplayStyle.Flex : DisplayStyle.None; if (_sheet <= 0f && !open) { _place = -1; _left = 0f; _leaving = _swap = false; }
            float sign = _rtl ? -1f : 1f;
            for (int i = 0; i < Rows; i++) { bool moves = Mathf.Abs(_at[i] - _out[i]) > 0.05f; if (moves) _at[i] = Mathf.Lerp(_at[i], _out[i], 1f - Mathf.Exp(-dt * 24f)); else if (_at[i] != _out[i]) { _at[i] = _out[i]; moves = true; } if (moves || !still) Put(_row[i], 2 + i, _at[i], sign); }
            if (still) return;
            Put(_head, 0, 0f, sign); Put(_mark, 1, 0f, sign); Put(_sub, 1, 0f, sign); Put(_foot, 8, 0f, sign); if (_heads != null) Put(_heads, 1, 0f, sign);
            float s = Ease(_sheet); _shade.style.translate = new Translate(_side ? (s - 1f) * 1010f * sign : 0f, 0f); _shade.style.opacity = (_side ? 1f : s) * (_swap ? 1f - _left : 1f); _keys.style.opacity = _version.style.opacity = s * (_swap ? 1f - _left : 1f);
        }
        void Put(VisualElement e, int turn, float rest, float sign) { float k = Ease((_in - turn * Step) / Enter); e.style.opacity = k * (1f - _left) * Ease(_sheet); e.style.translate = new Translate(sign * (rest + _way * (38f * (1f - k) - 22f * _left)), 0f); }

        VisualElement _heads;
        VisualElement _shade, _dark; Label _keys, _version; bool _side, _rtl; int _laid = -1;
        /// Between two seats of the camera, under the page.
        public void Dip(float dark) { _dark.style.opacity = Mathf.Clamp01(dark); _dark.style.display = dark > 0f ? DisplayStyle.Flex : DisplayStyle.None; }

        void Lay(bool side)
        {
            _rtl = Locale == "ar"; int now = !side ? 0 : _rtl ? 1 : 2; if (now == _laid) return; _laid = now; _side = side; var edge = !side ? Align.Center : _rtl ? Align.FlexEnd : Align.FlexStart; var text = !side ? TextAnchor.MiddleCenter : _rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _panel.style.alignItems = edge; _panel.style.paddingLeft = _panel.style.paddingRight = side ? 110 : 0; _shade.MarkDirtyRepaint(); _mark.MarkDirtyRepaint(); if (_slab >= 0) _row[_slab].MarkDirtyRepaint(); _keys.style.display = _version.style.display = side ? DisplayStyle.Flex : DisplayStyle.None;
            _head.style.unityTextAlign = _sub.style.unityTextAlign = _foot.style.unityTextAlign = text; _sub.style.maxWidth = side ? 640 : 1250; _foot.style.maxWidth = side ? 640 : 1500; _sub.style.fontSize = side ? 28 : 34;
            _keys.style.unityTextAlign = text; _version.style.unityTextAlign = _rtl ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight; for (int i = 0; i < Rows; i++) { _cell[i, 0].style.unityTextAlign = text; _row[i].style.justifyContent = side ? Justify.FlexStart : Justify.Center; _cell[i, 0].style.paddingLeft = _cell[i, 0].style.paddingRight = side ? 16 : 0; }
        }

        void Frame(string head, int size, string sub, string foot, int rows, bool side = false)
        {
            Lay(side);
            if (_heads != null) _heads.style.display = DisplayStyle.None;
            if (_home && !_toHome) { _home = false; _list.style.flexDirection = FlexDirection.Column; _list.style.flexWrap = Wrap.NoWrap; _list.style.width = StyleKeyword.Auto; for (int i = 0; i < Rows; i++) { _row[i].style.marginBottom = 7; _row[i].style.marginTop = _row[i].style.marginLeft = _row[i].style.marginRight = 0; for (int c = 0; c < 2; c++) { _cell[i, c].style.fontSize = 30; _cell[i, c].style.height = 46; } if (Regular) _cell[i, 0].style.unityFontDefinition = FontDefinition.FromFont(Regular); } }
            _head.text = head; _head.style.fontSize = size; _sub.text = sub ?? ""; _sub.style.marginBottom = rows > 8 ? 12 : 26; _foot.text = foot ?? ""; _foot.style.color = Dim; _foot.style.fontSize = 24;
            for (int i = 0; i < Rows; i++) { _row[i].style.display = i < rows ? DisplayStyle.Flex : DisplayStyle.None; _row[i].style.flexDirection = Locale == "ar" ? FlexDirection.RowReverse : FlexDirection.Row; _row[i].style.height = rows > 8 ? 48 : 58; }
        }
        void Cell(int i, int c, string text, float width, Color ink, Color paper) { var l = _cell[i, c]; l.style.display = text == null ? DisplayStyle.None : DisplayStyle.Flex; if (text == null) return; l.text = text; l.style.width = width; l.style.color = ink; l.style.backgroundColor = paper; l.style.marginLeft = l.style.marginRight = 6; }

        /// The row and box under a point of the screen (from the top left), or false.
        public bool Under(Vector2 at, out int row, out int col)
        {
            row = col = -1; if (!_open || _leaving || _panel.resolvedStyle.display == DisplayStyle.None) return false; var p = RuntimePanelUtils.ScreenToPanel(_panel.panel, at);
            for (int i = 0; i < Rows; i++) if (_row[i].resolvedStyle.display != DisplayStyle.None && _row[i].worldBound.Contains(p)) { row = i; for (int c = 1; c < 3; c++) if (_cell[i, c].resolvedStyle.display != DisplayStyle.None && _cell[i, c].worldBound.Contains(p)) col = c - 1; return true; }
            return false;
        }

        public string Outcome(StreetMatch m) => _versus && m.Winner < 2 ? _loc.Format("street.two.win", ("n", m.Winner + 1)) : _loc.Get(m.Winner == 0 ? "street.win" : m.Winner == 1 ? "street.lose" : "street.draw");
        public string Final(StreetMatch m) => "<size=62>" + Score(m) + "</size>";
        public string Score(StreetMatch m) => Bidi.Isolate($"{m.Score[0]} - {m.Score[1]}");
        /// How many come to the next match, and how many more or fewer that is.
        public string Fans(int us, int moreUs, int them, int moreThem)
        {
            string By(int n) => Bidi.Isolate(n > 0 ? "+" + n : n.ToString()); return _loc.Format("street.fans", ("us", us), ("by_us", By(moreUs)), ("them", them), ("by_them", By(moreThem)));
        }
        public string Stats(StreetMatch m)
        {
            int N(int side, StreetEventType a, StreetEventType b) { int n = 0; foreach (var e in m.Events) if (e.Side == side && (e.Type == a || e.Type == b)) n++; return n; }
            const StreetEventType S = StreetEventType.Shot, B = StreetEventType.Beaten, G = StreetEventType.Nutmeg; return _loc.Format("street.stats", ("shots_us", N(0, S, S)), ("shots_them", N(1, S, S)), ("beat_us", N(0, B, G)), ("beat_them", N(1, B, G)), ("megs_us", N(0, G, G)), ("megs_them", N(1, G, G)));
        }
    }
}
