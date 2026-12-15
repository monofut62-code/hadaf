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

        static readonly Color Panel = new Color(0.086f, 0.149f, 0.239f, 0.88f), Accent = Hex(0x2BD67B), Amber = Hex(0xFFB340), Text = Hex(0xF2F5F8), TextDim = Hex(0xA9B4C2);

        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>();
        Localiser _loc;
        VisualElement _root, _bar, _chargeBar, _chargeFill, _pausePanel, _padPanel;
        Label _padTitle, _padStep, _padProgress, _padHint;
        string _padStepKey; int _padN, _padTotal;
        Label _home, _away, _homeScore, _awayScore, _clock, _period, _banner, _pauseText, _controls;
        string _homeKey = "club.atlas_athletic", _awayKey = "club.wadi_rovers";
        string _periodKey = "hud.first_half", _bannerKey;
        int _hs, _as, _seconds;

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
            Build(doc.rootVisualElement);
            SetLanguage(CommandLine.Current.Get("lang", "en"));
            if (CommandLine.Current.Has("digits")) SetNumerals(CommandLine.Current.Get("digits", "") == "eastern" ? Numerals.Eastern : Numerals.Western);   // -digits western|eastern
        }

        public void SetTeams(string homeKey, string awayKey) { _homeKey = homeKey; _awayKey = awayKey; Refresh(); }

        public void SetLanguage(string locale)
        {
            if (!_tables.TryGetValue(locale, out var t)) t = _tables["en"];
            _loc = new Localiser(t, Localiser.DefaultNumerals(t));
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
            var dash = L(_bar, 30, TextDim); dash.text = "–";
            _awayScore = L(_bar, 30, Amber); _awayScore.style.marginLeft = 6; _awayScore.style.marginRight = 12;
            _away = L(_bar, 24, Text);
            _clock = L(_bar, 26, Text); _clock.style.marginLeft = 28;
            _period = L(_bar, 18, TextDim); _period.style.marginLeft = 10;

            _banner = L(root, 44, Text);
            _banner.style.position = Position.Absolute; _banner.style.top = 120; _banner.style.left = 0; _banner.style.right = 0;
            _banner.style.unityTextAlign = TextAnchor.MiddleCenter;

            _chargeBar = new VisualElement();
            _chargeBar.style.position = Position.Absolute; _chargeBar.style.bottom = 64; _chargeBar.style.left = new Length(40, LengthUnit.Percent);
            _chargeBar.style.width = new Length(20, LengthUnit.Percent); _chargeBar.style.height = 10; _chargeBar.style.backgroundColor = Panel;
            _chargeFill = new VisualElement(); _chargeFill.style.height = 10; _chargeFill.style.backgroundColor = Accent;
            _chargeBar.Add(_chargeFill); root.Add(_chargeBar);

            _controls = L(root, 16, TextDim);
            _controls.style.position = Position.Absolute; _controls.style.bottom = 20; _controls.style.left = 0; _controls.style.right = 0;
            _controls.style.unityTextAlign = TextAnchor.MiddleCenter;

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
            var l = new Label(); l.style.fontSize = size; l.style.color = c; l.pickingMode = PickingMode.Ignore;
            parent.Add(l); return l;
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public void SetScore(int home, int away) { if (home == _hs && away == _as && _homeScore.text.Length > 0) return; _hs = home; _as = away; Refresh(); }

        /// period: as Sim.Match.Period (1 and 2 the halves, 3 full time, 4 and 5 extra time); seconds: game seconds since kick-off of the match.
        public void SetClock(int period, int seconds)
        {
            string key = period == 1 ? "hud.first_half" : period == 2 ? "hud.second_half" : period == 4 ? "hud.extra_first" : period == 5 ? "hud.extra_second" : "hud.full_time";
            if (key == _periodKey && seconds == _seconds) return;
            _periodKey = key; _seconds = seconds; Refresh();
        }

        public void SetBanner(string key) { if (key == _bannerKey) return; _bannerKey = key; Refresh(); }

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
            _banner.text = string.IsNullOrEmpty(_bannerKey) ? "" : _loc.Get(_bannerKey);
            _pauseText.text = _loc.Get("hud.paused");
            _controls.text = _loc.Get("hud.controls");
            _padTitle.text = _loc.Get("hud.pad.title");
            _padStep.text = _padStepKey == null ? "" : _loc.Get("hud.pad.step." + _padStepKey);
            _padProgress.text = _padStepKey == null ? "" : _loc.Format("hud.pad.progress", ("n", _padN), ("total", _padTotal));
            _padHint.text = _loc.Get("hud.pad.hint");
            RtlMirror.Apply(_root, TextDirection.Ltr);
            RtlMirror.Apply(_root, _loc.Direction);
        }
    }
}
