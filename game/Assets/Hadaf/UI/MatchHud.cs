using System.Collections.Generic;
using Hadaf.Localisation;
using Hadaf.Platform;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// Minimal graybox match HUD (M2 P8): clock and period, home and away scores as separate elements
    /// (B-012), a banner for goals, restarts and full time, a pause panel, a shot-charge bar and a
    /// controls line. Every string comes from the string tables (F9 switches English/Arabic).
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchHud : MonoBehaviour
    {
        public Font Font;

        static readonly Color Panel = new Color(0.086f, 0.149f, 0.239f, 0.88f), Text = Hex(0xF2F5F8), TextDim = Hex(0xA9B4C2);
        static Color Accent = Hex(0x2BD67B), Amber = Hex(0xFFB340), Neg = Hex(0xFF5C5C);
        static float _scale = 1f; static string _digits = "auto";
        static MatchHud _live; static UiPalette _palette = UiPalette.Standard;
        (string, object)[] _keys = new (string, object)[0];

        /// Text size (1 to 1.5), palette and digits ("auto", "western", "eastern") from the settings. A HUD on the screen is built again.
        public static void SetStyle(float textScale, UiPalette colours, string digits)
        {
            bool standard = colours == UiPalette.Standard;
            Accent = colours.Accent; Amber = standard ? Hex(0xFFB340) : colours.Warn; Neg = standard ? Hex(0xFF5C5C) : colours.Neg;
            if (textScale == _scale && digits == _digits && colours == _palette) return;
            _scale = textScale; _digits = digits; _palette = colours;
            if (_live) _live.Rebuild();
        }

        void Rebuild()
        {
            if (_root == null || _loc == null) return;
            bool kicks = _kicks.style.display == DisplayStyle.Flex, shown = _root.style.display != DisplayStyle.None;
            _root.Clear();
            Build(_root);
            _root.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (kicks) _kicks.style.display = DisplayStyle.Flex;          // its rows are filled again by the next SetKicks
            if (_drillKey != null) _dash.style.display = _awayScore.style.display = _away.style.display = DisplayStyle.None;
            if (_padStepKey != null) _padPanel.style.display = DisplayStyle.Flex;
            SetLanguage(_loc.Table.Locale);
        }

        /// What the hint line calls each action's key.
        /// `press`: the power of a shot is started and ended with presses, so the lines that speak of holding have another text.
        public void SetKeys((string, object)[] names, bool press) { _keys = names; _press = press; Refresh(); }
        bool _press;

        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>();
        Localiser _loc;
        VisualElement _root, _bar, _chargeBar, _chargeFill, _pausePanel, _padPanel;
        VisualElement _kicks; readonly Label[] _kickNames = new Label[2]; readonly KickRow[] _kickRows = new KickRow[2];
        string _hintKey = "hud.controls";
        Label _padTitle, _padStep, _padProgress, _padHint;
        string _padStepKey; int _padN, _padTotal;
        Label _home, _away, _homeScore, _awayScore, _clock, _period, _banner, _pauseText, _controls, _dash;
        string _homeKey = "club.atlas_athletic", _awayKey = "club.wadi_rovers";
        string _periodKey = "hud.first_half", _bannerKey;
        int _hs, _as, _seconds, _bannerPoints;
        string _drillKey; int _ball, _balls;

        public string Locale => _loc?.Table.Locale;
        /// Hidden while a menu is over the match.
        public void SetVisible(bool on) { if (_root != null) _root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        public Label HomeScore => _homeScore;
        public Label AwayScore => _awayScore;
        public Label Clock => _clock;
        public Label Banner => _banner;

        void Awake()
        {
            foreach (var f in new[] { "en", "ar" }) _tables[f] = StringTable.FromJson(ConfigSource.Read($"loc/{f}.json"));
            var doc = GetComponent<UIDocument>();
            if (!doc.panelSettings) Debug.LogError("HADAF_HUD no PanelSettings on the UIDocument: nothing will be drawn");
            _live = this;
            Build(doc.rootVisualElement);
            SetLanguage(CommandLine.Current.Get("lang", "en"));
            if (CommandLine.Current.Has("digits")) SetNumerals(CommandLine.Current.Get("digits", "") == "eastern" ? Numerals.Eastern : Numerals.Western);   // -digits western|eastern
        }

        public void SetTeams(string homeKey, string awayKey) { _homeKey = homeKey; _awayKey = awayKey; Refresh(); }

        public void SetLanguage(string locale)
        {
            if (!_tables.TryGetValue(locale, out var t)) t = _tables["en"];
            _loc = new Localiser(t, _digits == "western" ? Numerals.Western : _digits == "eastern" ? Numerals.Eastern : Localiser.DefaultNumerals(t));
            Refresh();
        }

        public void SetNumerals(Numerals n) { if (_loc == null) return; _loc = new Localiser(_loc.Table, n); Refresh(); }

        public void ToggleLanguage() => SetLanguage(_loc != null && _loc.Table.Locale == "en" ? "ar" : "en");

        void Build(VisualElement root)
        {
            _root = root;
            root.style.flexGrow = 1;
            root.pickingMode = PickingMode.Ignore;
            if (Font) root.style.unityFontDefinition = FontDefinition.FromFont(Font);
            root.style.color = Text;

            _bar = new VisualElement();
            _bar.style.position = Position.Absolute; _bar.style.top = 24; _bar.style.left = 32;
            _bar.style.flexDirection = FlexDirection.Row; _bar.style.alignItems = Align.Center;
            _bar.style.backgroundColor = Panel;
            _bar.style.paddingLeft = 16; _bar.style.paddingRight = 16; _bar.style.paddingTop = 8; _bar.style.paddingBottom = 8;
            root.Add(_bar);
            _home = L(_bar, 24, Text); _homeScore = L(_bar, 30, Accent); _homeScore.style.marginLeft = 12; _homeScore.style.marginRight = 6;
            _dash = L(_bar, 30, TextDim); _dash.text = "–";
            _awayScore = L(_bar, 30, Amber); _awayScore.style.marginLeft = 6; _awayScore.style.marginRight = 12;
            _away = L(_bar, 24, Text);
            _clock = L(_bar, 26, Text); _clock.style.marginLeft = 28;
            _period = L(_bar, 18, TextDim); _period.style.marginLeft = 10;

            // The kicks of a shootout, under the score.
            _kicks = new VisualElement();
            _kicks.style.position = Position.Absolute; _kicks.style.top = 24f + 64f * _scale; _kicks.style.left = 32;
            _kicks.style.backgroundColor = Panel;
            _kicks.style.paddingLeft = _kicks.style.paddingRight = 16; _kicks.style.paddingTop = _kicks.style.paddingBottom = 8;
            for (int i = 0; i < 2; i++)
            {
                var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center; row.style.justifyContent = Justify.SpaceBetween;
                _kickNames[i] = L(row, 20, Text); _kickNames[i].style.marginRight = 20;
                _kickRows[i] = new KickRow(Accent, Neg, TextDim); row.Add(_kickRows[i]);
                _kicks.Add(row);
            }
            _kicks.style.display = DisplayStyle.None;
            root.Add(_kicks);

            _banner = L(root, 44, Text);
            _banner.style.position = Position.Absolute; _banner.style.top = 24f + 96f * _scale; _banner.style.left = 0; _banner.style.right = 0;
            _banner.style.unityTextAlign = TextAnchor.MiddleCenter;

            _chargeBar = new VisualElement();
            _chargeBar.style.position = Position.Absolute; _chargeBar.style.bottom = 64f * _scale * _scale; _chargeBar.style.left = new Length(40, LengthUnit.Percent);
            _chargeBar.style.width = new Length(20, LengthUnit.Percent); _chargeBar.style.height = 10; _chargeBar.style.backgroundColor = Panel;
            _chargeFill = new VisualElement(); _chargeFill.style.height = 10; _chargeFill.style.backgroundColor = Accent;
            _chargeBar.Add(_chargeFill); root.Add(_chargeBar);

            _controls = L(root, 16, TextDim);
            _controls.style.position = Position.Absolute; _controls.style.bottom = 20; _controls.style.left = 0; _controls.style.right = 0;
            _controls.style.paddingTop = _controls.style.paddingBottom = 4;
            _controls.style.unityTextAlign = TextAnchor.MiddleCenter; _controls.style.whiteSpace = WhiteSpace.Normal;

            _pausePanel = new VisualElement();
            _pausePanel.style.position = Position.Absolute; _pausePanel.style.top = 0; _pausePanel.style.bottom = 0; _pausePanel.style.left = 0; _pausePanel.style.right = 0;
            _pausePanel.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            _pausePanel.style.justifyContent = Justify.Center; _pausePanel.style.alignItems = Align.Center;
            _pauseText = L(_pausePanel, 36, Text);
            root.Add(_pausePanel);
            _pausePanel.style.display = DisplayStyle.None;

            _padPanel = new VisualElement();
            _padPanel.style.position = Position.Absolute; _padPanel.style.top = 0; _padPanel.style.bottom = 0; _padPanel.style.left = 0; _padPanel.style.right = 0;
            _padPanel.style.backgroundColor = new Color(0f, 0f, 0f, 0.7f);
            _padPanel.style.justifyContent = Justify.Center; _padPanel.style.alignItems = Align.Center;
            _padTitle = L(_padPanel, 40, Accent); _padTitle.style.marginBottom = 24;
            _padStep = L(_padPanel, 34, Text); _padStep.style.marginBottom = 16;
            _padProgress = L(_padPanel, 22, TextDim); _padProgress.style.marginBottom = 32;
            _padHint = L(_padPanel, 18, TextDim);
            root.Add(_padPanel);
            _padPanel.style.display = DisplayStyle.None;
        }

        static Label L(VisualElement parent, int size, Color c)
        {
            var l = new Label(); l.style.fontSize = Mathf.Round(size * _scale); l.style.color = c; l.pickingMode = PickingMode.Ignore;
            parent.Add(l); return l;
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public void SetScore(int home, int away) { if (home == _hs && away == _as && _homeScore.text.Length > 0) return; _hs = home; _as = away; Refresh(); }

        /// period: as Sim.Match.Period (1 and 2 the halves, 3 full time, 4 and 5 extra time, 6 shootout); seconds: game seconds since kick-off of the match.
        public void SetClock(int period, int seconds)
        {
            string key = period == 1 ? "hud.first_half" : period == 2 ? "hud.second_half" : period == 4 ? "hud.extra_first" : period == 5 ? "hud.extra_second" : period == 6 ? "hud.shootout" : "hud.full_time";
            _clock.style.display = period == 6 ? DisplayStyle.None : DisplayStyle.Flex;
            if (key == _periodKey && seconds == _seconds) return;
            _periodKey = key; _seconds = seconds; Refresh();
        }

        /// The kicks of a shootout so far (null hides them) and whose turn it is (0 home, 1 away, -1 nobody).
        public void SetKicks(IReadOnlyList<bool> home, IReadOnlyList<bool> away, int turn)
        {
            _kicks.style.display = home == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (home == null) return;
            // Five at a time: the second five, the third and so on start when both teams have filled the row.
            int from = System.Math.Max(0, (System.Math.Max(home.Count, away.Count) - 1) / 5 * 5);
            _kickRows[0].Set(home, from, turn == 0); _kickRows[1].Set(away, from, turn == 1);
            for (int i = 0; i < 2; i++) _kickNames[i].style.color = turn == i ? Text : TextDim;
        }

        /// The controls line at the bottom.
        public void SetHint(string key) { if (key == _hintKey) return; _hintKey = key; Refresh(); }

        /// Points stand behind the text when there are any (training).
        public void SetBanner(string key, int points = 0) { if (key == _bannerKey && points == _bannerPoints) return; _bannerKey = key; _bannerPoints = points; Refresh(); }

        /// Training: the drill, the points, the time left and which ball it is (balls 0: the drill runs against the clock).
        public void SetDrill(string key, int score, int ball, int balls, int seconds)
        {
            if (key == _drillKey && score == _hs && ball == _ball && balls == _balls && seconds == _seconds) return;
            _drillKey = key; _hs = score; _ball = ball; _balls = balls; _seconds = seconds;
            _dash.style.display = _awayScore.style.display = _away.style.display = DisplayStyle.None;
            Refresh();
        }

        /// Controller setup overlay: step key (null hides it), step number and step count.
        public void SetPadPrompt(string step, int n, int total)
        {
            if (step == _padStepKey && n == _padN) return;
            _padStepKey = step; _padN = n; _padTotal = total;
            _padPanel.style.display = step == null ? DisplayStyle.None : DisplayStyle.Flex;
            Refresh();
        }

        public void SetPaused(bool paused) => _pausePanel.style.display = paused ? DisplayStyle.Flex : DisplayStyle.None;

        public void SetCharge(float charge)
        {
            _chargeBar.style.display = charge < 0f ? DisplayStyle.None : DisplayStyle.Flex;
            if (charge >= 0f) _chargeFill.style.width = new Length(charge * 100f, LengthUnit.Percent);
        }

        void Refresh()
        {
            if (_loc == null || _root == null) return;
            _home.text = _loc.Get(_homeKey); _away.text = _loc.Get(_awayKey);
            _homeScore.text = Bidi.Isolate(Digits.Apply(_hs.ToString(System.Globalization.CultureInfo.InvariantCulture), _loc.Numerals));
            _awayScore.text = Bidi.Isolate(Digits.Apply(_as.ToString(System.Globalization.CultureInfo.InvariantCulture), _loc.Numerals));
            _clock.text = Bidi.Isolate(Digits.Apply($"{_seconds / 60:00}:{_seconds % 60:00}", _loc.Numerals));
            _period.text = _loc.Get(_periodKey);
            if (_drillKey != null) { _home.text = _loc.Get(_drillKey); _period.text = _balls > 0 ? _loc.Format("training.ball", ("n", _ball), ("total", _balls)) : ""; }
            _banner.text = string.IsNullOrEmpty(_bannerKey) ? "" : _loc.Get(_bannerKey) + (_bannerPoints > 0 ? "  " + Bidi.Isolate(Digits.Apply("+" + _bannerPoints, _loc.Numerals)) : "");
            _pauseText.text = _loc.Get("hud.paused");
            _controls.text = Digits.Apply(_loc.Format(_press && _loc.Table.Strings.ContainsKey(_hintKey + ".press") ? _hintKey + ".press" : _hintKey, _keys), _loc.Numerals);
            // Grey on grass is hard to read, so the line has a ground of its own; in the shootout and in training it is larger.
            bool own = _hintKey != "hud.controls";
            _controls.style.backgroundColor = Panel; _controls.style.color = own ? Text : TextDim; _controls.style.fontSize = Mathf.Round((own ? 20 : 18) * _scale); _controls.style.bottom = 0;
            _kickNames[0].text = _home.text; _kickNames[1].text = _away.text;
            _padTitle.text = _loc.Get("hud.pad.title");
            _padStep.text = _padStepKey == null ? "" : _loc.Get("hud.pad.step." + _padStepKey);
            _padProgress.text = _padStepKey == null ? "" : _loc.Format("hud.pad.progress", ("n", _padN), ("total", _padTotal));
            _padHint.text = _loc.Get("hud.pad.hint");
            RtlMirror.Apply(_root, TextDirection.Ltr);
            RtlMirror.Apply(_root, _loc.Direction);
        }
    }

    /// Five kicks of one team: a filled circle for a goal, a cross for a miss, a ring for one still to come.
    public sealed class KickRow : VisualElement
    {
        const float Size = 22f, Gap = 8f;
        IReadOnlyList<bool> _kicks; int _from, _count = -1; bool _turn;

        public KickRow(Color goal, Color miss, Color open)
        {
            pickingMode = PickingMode.Ignore;
            style.width = 5 * Size + 4 * Gap; style.height = 30f;
            generateVisualContent += m =>
            {
                if (_kicks == null) return;
                var p = m.painter2D; float r = Size * 0.5f - 2f;
                bool rtl = resolvedStyle.unityTextAlign == TextAnchor.MiddleRight || parent.resolvedStyle.flexDirection == FlexDirection.RowReverse;
                for (int i = 0; i < 5; i++)
                {
                    float x = Size * 0.5f + i * (Size + Gap);
                    var c = new Vector2(rtl ? layout.width - x : x, layout.height * 0.5f);
                    int k = _from + i;
                    p.lineWidth = 3f;
                    if (k >= _kicks.Count)
                    {
                        p.strokeColor = _turn && k == _kicks.Count ? Color.white : open;
                        p.BeginPath(); p.Arc(c, r - 1f, 0f, 360f); p.Stroke();
                    }
                    else if (_kicks[k]) { p.fillColor = goal; p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Fill(); }
                    else
                    {
                        p.strokeColor = miss; p.lineWidth = 4f; p.lineCap = LineCap.Round; float d = r * 0.7f;
                        p.BeginPath(); p.MoveTo(c + new Vector2(-d, -d)); p.LineTo(c + new Vector2(d, d)); p.Stroke();
                        p.BeginPath(); p.MoveTo(c + new Vector2(d, -d)); p.LineTo(c + new Vector2(-d, d)); p.Stroke();
                    }
                }
            };
        }

        public void Set(IReadOnlyList<bool> kicks, int from, bool turn)
        {
            if (kicks.Count == _count && from == _from && turn == _turn) return;
            _kicks = kicks; _count = kicks.Count; _from = from; _turn = turn;
            MarkDirtyRepaint();
        }
    }
}
