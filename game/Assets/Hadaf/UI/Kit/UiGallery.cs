using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hadaf.Localisation;
using Hadaf.Platform;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// Every component of the design system on one screen. Not part of the game: it is the check sheet for the
    /// components. Runs in the localisation test player: -uishots <dir> writes one picture per case and audit.txt.
    /// -uisize WxH draws into a texture of that size, for sizes larger than the monitor (Windows limits the window).
    public sealed class UiGallery : MonoBehaviour
    {
        public Font Regular, Bold;
        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>();
        readonly FocusNav _nav = new FocusNav();
        UiContext _ctx;
        VisualElement _root;
        RenderTexture _target;
        int _tab;

        void Start()
        {
            foreach (var f in new[] { "en", "ar" }) _tables[f] = StringTable.FromJson(ConfigSource.Read($"loc/{f}.json"));
            var doc = GetComponent<UIDocument>();
            var size = CommandLine.Current.Get("uisize", "").Split('x');
            if (size.Length == 2)
            {
                _target = new RenderTexture(int.Parse(size[0]), int.Parse(size[1]), 24);
                doc.panelSettings.targetTexture = _target;
            }
            _root = doc.rootVisualElement;
            StartCoroutine(Shots(CommandLine.Current.Get("uishots", ".")));
        }

        UiContext Context(string locale) => new UiContext { Loc = new Localiser(_tables[locale], Localiser.DefaultNumerals(_tables[locale])), Regular = Regular, Bold = Bold };

        void Show(UiContext ctx)
        {
            _ctx = ctx;
            _nav.Clear();
            ctx.Build(_root, r => Screen(ctx, r, _nav, _tab, i => { _tab = i; Show(ctx); }));
        }

        /// Also used by the EditMode tests, without a panel.
        public static void Screen(UiContext ctx, VisualElement root, FocusNav nav, int tab, Action<int> onTab)
        {
            var L = ctx.Loc;
            root.style.paddingLeft = root.style.paddingRight = 64f; root.style.paddingTop = 40f; root.style.paddingBottom = 24f;
            ctx.TextKey(root, "menu.settings", UiContext.Headline, ctx.Colours.Text, true).style.marginBottom = 12f;
            var tabs = new TabBar(ctx, root, new[] { "settings.tab.graphics", "settings.tab.audio", "settings.tab.controls" }, tab, onTab);

            var body = UiContext.Box(root, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.alignItems = Align.Stretch;

            var tiles = UiContext.Box(body, FlexDirection.Column);
            tiles.style.width = 640f; tiles.style.marginRight = 48f;
            var kick = new UiTile(ctx, tiles, "menu.kickoff", L.Format("menu.next_match", ("home", L.Get("club.atlas_athletic")), ("away", L.Get("club.wadi_rovers"))), null, true);
            kick.style.height = 280f; kick.style.marginBottom = 24f;
            var pair = UiContext.Box(tiles, FlexDirection.Row, 24f);
            pair.style.alignItems = Align.Stretch;
            var t1 = new UiTile(ctx, pair, "menu.tournament", L.Get("menu.tournament.sub"), null);
            t1.style.flexGrow = 1; t1.style.flexBasis = 0; t1.style.marginRight = 24f; t1.style.minHeight = 170f;
            var t2 = new UiTile(ctx, pair, "menu.career", L.Get("ui.later"), null);
            t2.style.flexGrow = 1; t2.style.flexBasis = 0; t2.style.minHeight = 170f;
            t2.SetEnabledState(false);
            var change = UiContext.Box(tiles, FlexDirection.Row);
            new UiGlyph(ctx, change, GlyphShape.Up, 24f); ctx.Text(change, Bidi.Isolate(Digits.Apply("+3", L.Numerals)), UiContext.LabelSize, ctx.Colours.Accent, true).style.marginRight = 24f;
            new UiGlyph(ctx, change, GlyphShape.Down, 24f); ctx.Text(change, Bidi.Isolate(Digits.Apply("-2", L.Numerals)), UiContext.LabelSize, ctx.Colours.Neg, true).style.marginRight = 24f;
            ctx.TextKey(change, "ui.sample.warning", UiContext.LabelSize, ctx.Colours.Warn);

            var rows = UiContext.Box(body, FlexDirection.Column);
            rows.style.flexGrow = 1; rows.style.flexBasis = 0;
            new UiOption(ctx, rows, "settings.preset", new[] { L.Get("settings.low"), L.Get("settings.medium"), L.Get("settings.high") }, 1, null);
            new UiSlider(ctx, rows, "settings.volume.master", 80, null);
            new UiSlider(ctx, rows, "settings.volume.crowd", 35, null);
            new UiToggle(ctx, rows, "settings.reduce_motion", true, null);
            new UiToggle(ctx, rows, "settings.hold_sprint", false, null);
            var buttons = UiContext.Box(rows, FlexDirection.Row);
            buttons.style.marginTop = 12f; buttons.style.justifyContent = Justify.FlexEnd;
            new UiButton(ctx, buttons, "ui.reset", () => Ask(ctx, nav, root)).style.marginRight = 24f;
            new UiButton(ctx, buttons, "ui.apply", null, true);

            new UiHintBar(ctx, root, true, true);
            nav.Push(root, kick, null, tabs);
        }

        public static UiDialog Ask(UiContext ctx, FocusNav nav, VisualElement root) =>
            new UiDialog(ctx, nav, root, "ui.reset.title", "ui.reset.body", "ui.reset", null);

        IEnumerator Shots(string dir)
        {
            Directory.CreateDirectory(dir);
            var report = new StringBuilder();
            int total = 0;
            var cases = new (string file, string locale, Action<UiContext> set, NavCommand[] keys, bool dialog)[]
            {
                ("en", "en", null, new NavCommand[0], false),
                ("ar", "ar", null, new NavCommand[0], false),
                ("en_focus_row_pad", "en", c => c.Input = InputKind.Pad, new[] { NavCommand.Right, NavCommand.Down, NavCommand.Right }, false),
                ("ar_focus_row_pad", "ar", c => c.Input = InputKind.Pad, new[] { NavCommand.Left, NavCommand.Down, NavCommand.Left }, false),
                ("en_text150", "en", c => c.TextScale = 1.5f, new NavCommand[0], false),
                ("ar_text150", "ar", c => c.TextScale = 1.5f, new NavCommand[0], false),
                ("en_colourblind", "en", c => c.Colours = UiPalette.ColourBlind, new[] { NavCommand.NextTab }, false),
                ("ar_dialog", "ar", null, new NavCommand[0], true),
                ("en_dialog_text150", "en", c => c.TextScale = 1.5f, new NavCommand[0], true),
            };
            foreach (var k in cases)
            {
                _tab = 0;
                var ctx = Context(k.locale); k.set?.Invoke(ctx);
                Show(ctx);
                yield return Frames(5);                                  // navigation needs the layout
                foreach (var key in k.keys) { _nav.Send(key); yield return Frames(3); }
                if (k.dialog) Ask(ctx, _nav, _root);
                yield return new WaitForSecondsRealtime(0.3f);            // the focus transition ends
                var faults = UiAudit.Check(_root);
                total += faults.Count;
                report.AppendLine($"[{k.file}] focus={_nav.Focused?.GetType().Name ?? "none"} faults={faults.Count}");
                foreach (var f in faults) report.AppendLine("  " + f);
                yield return new WaitForEndOfFrame();
                Save(Path.Combine(dir, k.file + ".png"));
                yield return Frames(4);
            }
            if (_target == null)                                          // pointer events need the real window
                foreach (var locale in new[] { "en", "ar" })
                {
                    _tab = 0; Show(Context(locale));
                    yield return Frames(5);
                    var faults = new List<string>();
                    yield return Pointer(faults);
                    total += faults.Count;
                    report.AppendLine($"[pointer_{locale}] faults={faults.Count}");
                    foreach (var f in faults) report.AppendLine("  " + f);
                }
            int w = _target ? _target.width : UnityEngine.Screen.width, h = _target ? _target.height : UnityEngine.Screen.height;
            report.AppendLine($"size={w}x{h} total_faults={total}");
            File.WriteAllText(Path.Combine(dir, "audit.txt"), report.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit(total == 0 ? 0 : 3);
        }

        void Save(string file)
        {
            if (_target == null) { ScreenCapture.CaptureScreenshot(file); return; }
            var tex = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            RenderTexture.active = _target;
            tex.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
        }

        /// Sends mouse events through the panel, which finds the control under the position as it does for a real mouse.
        IEnumerator Pointer(List<string> faults)
        {
            void Expect(bool ok, string what) { if (!ok) faults.Add("pointer: " + what); }
            void Hover(Vector2 at) { using var e = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = at }); _root.panel.visualTree.SendEvent(e); }
            void Click(Vector2 at)
            {
                using (var e = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0, mousePosition = at })) _root.panel.visualTree.SendEvent(e);
                using (var e = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, button = 0, mousePosition = at })) _root.panel.visualTree.SendEvent(e);
            }
            var toggle = _root.Q<UiToggle>(); var slider = _root.Q<UiSlider>(); var option = _root.Q<UiOption>();
            Hover(toggle.worldBound.center); yield return Frames(20);
            Expect(_nav.Focused == toggle, "hovering focuses the control");
            bool was = toggle.On; Click(toggle.worldBound.center); yield return Frames(3);
            Expect(toggle.On != was, "a click flips the switch once");
            var t = slider.Track.worldBound;
            Click(new Vector2(t.xMin + t.width * 0.25f, t.center.y)); yield return Frames(20);
            Expect(slider.Amount == (_ctx.Rtl ? 75 : 25), $"slider follows the click (got {slider.Amount})");
            var glyphs = option.Query<UiGlyph>().ToList();               // previous, next
            Click(glyphs[1].worldBound.center); yield return Frames(20); Expect(option.Index == 2, "next arrow");
            Click(glyphs[0].worldBound.center); yield return Frames(3); Expect(option.Index == 1, "previous arrow");
            var tabs = _root.Query<UiTab>().ToList();
            Click(tabs[2].worldBound.center); yield return Frames(5); Expect(_tab == 2, "a click opens the tab");
            var reset = _root.Q<UiButton>();
            Click(reset.worldBound.center); yield return Frames(5);
            var dialog = _root.Q<UiDialog>(); Expect(dialog != null, "a click opens the dialog");
            var on = _root.Q<UiToggle>(); was = on.On;
            Click(on.worldBound.center); yield return Frames(3); Expect(on.On == was, "the dialog blocks clicks on the screen behind");
            if (dialog != null) { Click(dialog.Q<UiButton>().worldBound.center); yield return Frames(3); Expect(_root.Q<UiDialog>() == null, "cancel closes the dialog"); }
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
