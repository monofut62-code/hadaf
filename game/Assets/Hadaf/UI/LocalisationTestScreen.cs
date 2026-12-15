using System.Collections;
using System.Collections.Generic;
using System.IO;
using Hadaf.Localisation;
using Hadaf.Platform;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// One screen built entirely from string tables (Localisation Guide §7, M1 criterion 7).
    /// It exercises: RTL mirroring of rows and alignment, Arabic shaping, a Latin name inside an
    /// Arabic sentence (isolates), seasons/rounds/scores/decimals in both numeral styles.
    /// Colours and sizes follow the UI/UX Design System §1 tokens.
    /// Command line: -locshots <dir> writes en.png, ar.png, ar_eastern.png and quits.
    [RequireComponent(typeof(UIDocument))]
    public sealed class LocalisationTestScreen : MonoBehaviour
    {
        public Font Font, Bold;

        static readonly Color Bg = Hex(0x0F1B2D), Panel = Hex(0x16263D), Accent = Hex(0x2BD67B), Text = Hex(0xF2F5F8), TextDim = Hex(0xA9B4C2);

        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>();
        Localiser _loc;
        VisualElement _root;
        Label _manager, _budget, _title, _subtitle, _next, _league, _score;
        Button _kickoff, _career, _settings, _lang, _digits;

        public VisualElement Root => _root;
        public Localiser Localiser => _loc;
        public Label LeagueLabel => _league;
        public Label ScoreLabel => _score;
        public VisualElement TopBar { get; private set; }
        public VisualElement ButtonRow { get; private set; }

        void Start()
        {
            if (CommandLine.Current.Has("uishots"))          // the design-system check sheet uses the same test player
            {
                var g = gameObject.AddComponent<UiGallery>(); g.Regular = Font; g.Bold = Bold;
                enabled = false; return;
            }
            foreach (var f in new[] { "en", "ar" }) _tables[f] = StringTable.FromJson(ConfigSource.Read($"loc/{f}.json"));
            var doc = GetComponent<UIDocument>();
            if (!doc.panelSettings) Debug.LogError("HADAF_LOC no PanelSettings on the UIDocument: nothing will be drawn");
            Build(doc.rootVisualElement);
            Show("en", Numerals.Western);
            var cl = CommandLine.Current;
            if (cl.Has("locshots")) StartCoroutine(Shots(cl.Get("locshots", ".")));
        }

        /// Builds the tree under a given root (also used by EditMode tests without rendering).
        public void Build(VisualElement root, IDictionary<string, StringTable> tables = null)
        {
            if (tables != null) foreach (var kv in tables) _tables[kv.Key] = kv.Value;
            _root = root;
            root.style.flexGrow = 1;
            root.style.backgroundColor = Bg;
            root.style.paddingLeft = 64; root.style.paddingRight = 64; root.style.paddingTop = 48;
            if (Font) root.style.unityFontDefinition = FontDefinition.FromFont(Font);
            root.style.color = Text;

            TopBar = Row(root, 0);
            TopBar.style.backgroundColor = Panel;
            TopBar.style.paddingLeft = 24; TopBar.style.paddingRight = 24; TopBar.style.paddingTop = 12; TopBar.style.paddingBottom = 12;
            TopBar.style.marginBottom = 48;
            _manager = Lbl(TopBar, 22, TextDim);
            var spacer = new VisualElement(); spacer.style.flexGrow = 1; TopBar.Add(spacer);
            _budget = Lbl(TopBar, 22, TextDim);

            _title = Lbl(root, 64, Text);
            _subtitle = Lbl(root, 28, TextDim);
            _subtitle.style.marginBottom = 40;
            _next = Lbl(root, 28, Text);
            _league = Lbl(root, 28, Text);
            _score = Lbl(root, 40, Accent);
            _score.style.marginBottom = 40;

            ButtonRow = Row(root, 32);
            _kickoff = Btn(ButtonRow, 420, true);
            _career = Btn(ButtonRow, 300, false);
            _settings = Btn(ButtonRow, 300, false);

            var toggles = Row(root, 0);
            _lang = Btn(toggles, 300, false);
            _digits = Btn(toggles, 520, false);
            _lang.clicked += () => Show(_loc.Table.Locale == "ar" ? "en" : "ar", _loc.Table.Locale == "ar" ? Numerals.Western : Numerals.Eastern);
            _digits.clicked += () => Show(_loc.Table.Locale, _loc.Numerals == Numerals.Eastern ? Numerals.Western : Numerals.Eastern);
        }

        public void Show(string locale, Numerals numerals)
        {
            _loc = new Localiser(_tables[locale], numerals);
            RtlMirror.Apply(_root, TextDirection.Ltr);                    // back to the authored LTR layout (exact inverse)
            Refresh();
            RtlMirror.Apply(_root, _loc.Direction);
        }

        void Refresh()
        {
            _manager.text = _loc.Format("menu.manager", ("name", _loc.Get("person.sami_haddad")));
            _budget.text = _loc.Format("menu.budget", ("amount", 12.5));
            _title.text = _loc.Get("app.title");
            _subtitle.text = _loc.Get("menu.subtitle");
            _next.text = _loc.Format("menu.next_match", ("home", _loc.Get("club.atlas_athletic")), ("away", _loc.Get("club.wadi_rovers")));
            // Deliberately the Latin league name in both languages: the mixed-direction case (risk R13).
            _league.text = _loc.Format("menu.league_round", ("league", "Crescent League"), ("season", "2026/27"), ("round", 12));
            _score.text = _loc.Format("hud.score", ("score", RawScore(2, 1)));
            _kickoff.text = _loc.Get("menu.kickoff");
            _career.text = _loc.Get("menu.career");
            _settings.text = _loc.Get("menu.settings");
            _lang.text = _loc.Get("settings.language.toggle");
            _digits.text = _loc.Get("settings.numerals") + ": " + _loc.Get(_loc.Numerals == Numerals.Eastern ? "settings.numerals.eastern" : "settings.numerals.western");
        }

        static string RawScore(int h, int a) => h + "–" + a;

        IEnumerator Shots(string dir)
        {
            Directory.CreateDirectory(dir);
            var report = new System.Text.StringBuilder();
            foreach (var (loc, num, file) in new[] { ("en", Numerals.Western, "en.png"), ("ar", Numerals.Western, "ar.png"), ("ar", Numerals.Eastern, "ar_eastern.png") })
            {
                Show(loc, num);
                for (int i = 0; i < 10; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, file));
                report.AppendLine(LayoutReport(file));
                for (int i = 0; i < 5; i++) yield return null;
            }
            File.WriteAllText(Path.Combine(dir, "layout-report.txt"), report.ToString());
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        /// Resolved on-screen layout after rendering: independent evidence of the mirroring in each shot.
        string LayoutReport(string shot)
        {
            string R(VisualElement e) { var b = e.worldBound; return $"x={b.xMin:0}..{b.xMax:0} y={b.yMin:0}"; }
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[{shot}] locale={_loc.Table.Locale} numerals={_loc.Numerals} panel={_root.panel != null} languageDirection={_root.languageDirection} root={_root.worldBound.width:0}x{_root.worldBound.height:0}");
            sb.AppendLine($"  manager {R(_manager)} | budget {R(_budget)}");
            sb.AppendLine($"  kickoff {R(_kickoff)} | career {R(_career)} | settings {R(_settings)}");
            sb.AppendLine($"  league align={_league.resolvedStyle.unityTextAlign} text=\"{Escape(_league.text)}\"");
            sb.AppendLine($"  score text=\"{Escape(_score.text)}\"");
            return sb.ToString();
        }

        static string Escape(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in s) sb.Append(c == '⁨' ? "<FSI>" : c == '⁩' ? "<PDI>" : c.ToString());
            return sb.ToString();
        }

        static VisualElement Row(VisualElement parent, float marginBottom)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.marginBottom = marginBottom;
            parent.Add(r); return r;
        }

        static Label Lbl(VisualElement parent, int size, Color c)
        {
            var l = new Label(); l.style.fontSize = size; l.style.color = c; l.style.marginBottom = 12;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            parent.Add(l); return l;
        }

        static Button Btn(VisualElement parent, float width, bool primary)
        {
            var b = new Button();
            b.style.width = width; b.style.height = 80; b.style.fontSize = 28;
            b.style.marginLeft = 0; b.style.marginRight = 18;
            b.style.backgroundColor = primary ? Accent : Panel;
            b.style.color = primary ? Bg : Text;
            b.style.borderLeftWidth = 0; b.style.borderRightWidth = 0; b.style.borderTopWidth = 0; b.style.borderBottomWidth = 0;
            b.style.borderTopLeftRadius = 6; b.style.borderTopRightRadius = 6; b.style.borderBottomLeftRadius = 6; b.style.borderBottomRightRadius = 6;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            parent.Add(b); return b;
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
