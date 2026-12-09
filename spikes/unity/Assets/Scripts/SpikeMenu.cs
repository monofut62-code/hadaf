using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spike
{
    /// Spike menu in UI Toolkit: Arabic / English, RTL mirroring, mixed-direction text, digits setting.
    /// Uses the same strings.csv as the Godot spike. Arg: -shots <dir> saves en/ar/ar_eastern PNGs and quits.
    /// Unity-specific features (advanced text generator, language direction) are set by reflection
    /// so the spike reports whether this Unity version has them instead of failing to compile.
    public class SpikeMenu : MonoBehaviour
    {
        readonly Dictionary<string, Dictionary<string, string>> table = new Dictionary<string, Dictionary<string, string>>();
        readonly Dictionary<string, TextElement> labels = new Dictionary<string, TextElement>();
        string locale = "en";
        bool eastern;
        VisualElement root, topBar, buttonRow, toggleRow;
        public static string Report = "";

        void Start()
        {
            LoadCsv(Resources.Load<TextAsset>("strings").text);
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Resources.Load<PanelSettings>("SpikePanelSettings");
            root = doc.rootVisualElement;
            root.style.flexGrow = 1;
            root.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f);
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = 64;
            var font = Resources.Load<Font>("IBMPlexSansArabic-Regular");
            root.style.unityFontDefinition = FontDefinition.FromFont(font);
            root.style.color = Color.white;
            Report += "advancedText=" + TrySetEnum(root.style, "unityTextGenerator", "Advanced") + "; ";

            topBar = Row(); root.Add(topBar);
            labels["PROFILE"] = Lbl(topBar, 24);
            var spacer = new VisualElement(); spacer.style.flexGrow = 1; topBar.Add(spacer);
            labels["BUDGET"] = Lbl(topBar, 24);
            foreach (var (k, size) in new[] { ("TITLE", 64), ("SUBTITLE", 26), ("NEXT_MATCH", 30), ("MIXED", 30), ("SCORE", 30) })
                labels[k] = Lbl(root, size);
            buttonRow = Row(); root.Add(buttonRow);
            foreach (var k in new[] { "KICKOFF", "CAREER", "SETTINGS" })
            {
                var b = new Button(); b.style.width = k == "KICKOFF" ? 420 : 300; b.style.height = 90; b.style.fontSize = 30;
                b.style.marginRight = 18; buttonRow.Add(b); labels[k] = b;
            }
            toggleRow = Row(); root.Add(toggleRow);
            var lang = new Button(() => SetLocale(locale == "ar" ? "en" : "ar")); lang.style.fontSize = 30; toggleRow.Add(lang); labels["LANG_TOGGLE"] = lang;
            var dig = new Button(() => { eastern = !eastern; Refresh(); }); dig.style.fontSize = 30; toggleRow.Add(dig); labels["DIGITS_TOGGLE"] = dig;
            SetLocale("en");
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-shots") StartCoroutine(Shots(a[i + 1]));
        }

        static VisualElement Row() { var r = new VisualElement(); r.style.flexDirection = FlexDirection.Row; r.style.marginBottom = 22; return r; }
        static Label Lbl(VisualElement parent, int size) { var l = new Label(); l.style.fontSize = size; l.style.marginBottom = 18; parent.Add(l); return l; }

        static string TrySetEnum(object target, string prop, string value)
        {
            var p = target.GetType().GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
            if (p == null) return "property-missing";
            try
            {
                var ptype = p.PropertyType;
                Type enumType = ptype.IsEnum ? ptype : ptype.GetGenericArguments().Length > 0 ? ptype.GetGenericArguments()[0] : null;
                if (enumType == null || !enumType.IsEnum) return "not-enum:" + ptype.Name;
                object ev = Enum.Parse(enumType, value);
                object v = ptype.IsEnum ? ev : Activator.CreateInstance(ptype, ev);
                p.SetValue(target, v);
                return "set";
            }
            catch (Exception e) { return "error:" + e.GetType().Name; }
        }

        void SetLocale(string loc)
        {
            locale = loc;
            bool rtl = loc == "ar";
            // Layout mirroring: UI Toolkit has no automatic RTL layout; mirror rows by hand.
            var dir = rtl ? FlexDirection.RowReverse : FlexDirection.Row;
            topBar.style.flexDirection = dir; buttonRow.style.flexDirection = dir; toggleRow.style.flexDirection = dir;
            foreach (var kv in labels)
            {
                if (kv.Value is Label) kv.Value.style.unityTextAlign = rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                Report += kv.Key == "TITLE" ? "languageDirection=" + TrySetEnum(kv.Value, "languageDirection", rtl ? "RTL" : "LTR") + "; " : "";
                TrySetEnum(kv.Value, "languageDirection", rtl ? "RTL" : "LTR");
            }
            Refresh();
        }

        string Tr(string k) => table.TryGetValue(k, out var row) && row.TryGetValue(locale, out var v) ? v : k;

        string Digits(string s)
        {
            if (!eastern) return s;
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(c >= '0' && c <= '9' ? (char)(0x0660 + c - '0') : c);
            return sb.ToString();
        }

        void Refresh()
        {
            foreach (var kv in labels)
            {
                string s = Tr(kv.Key).Replace("{home}", Tr("CLUB_HOME")).Replace("{away}", Tr("CLUB_AWAY"))
                    .Replace("{season}", "2026/27").Replace("{round}", "12").Replace("{amount}", "12.5").Replace("{a}", "2").Replace("{b}", "1");
                kv.Value.text = Digits(s);
            }
        }

        void LoadCsv(string text)
        {
            var lines = text.Replace("\r", "").Split('\n');
            var head = lines[0].Split(',');
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                var row = new Dictionary<string, string>();
                for (int c = 1; c < head.Length && c < cols.Length; c++) row[head[c]] = cols[c];
                table[cols[0]] = row;
            }
        }

        IEnumerator Shots(string dir)
        {
            foreach (var (loc, east, file) in new[] { ("en", false, "en.png"), ("ar", false, "ar.png"), ("ar", true, "ar_eastern.png") })
            {
                eastern = east; SetLocale(loc);
                for (int i = 0; i < 5; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, file));
                for (int i = 0; i < 5; i++) yield return null;
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "menu-report.txt"), Report);
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }
    }
}
