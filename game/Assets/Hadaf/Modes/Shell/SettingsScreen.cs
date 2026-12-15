using System;
using System.Linq;
using Hadaf.InputBridge;
using Hadaf.Localisation;
using Hadaf.Persistence;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// Every setting on six pages. It opens from the main menu and from the pause menu; a change shows at once.
    public sealed class SettingsScreen : MenuScreen
    {
        public static readonly string[] Pages = { "graphics", "audio", "keyboard", "controller", "access", "language" };
        readonly bool _overMatch; int _page;
        public SettingsScreen(bool overMatch) { _overMatch = overMatch; }
        public override bool OverMatch => _overMatch;
        public int Page => _page;

        static GameSettings D => GameOptions.Data;

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc;
            ctx.TextKey(root, "menu.settings", UiContext.Headline, ctx.Colours.Text, true).style.marginBottom = 12f;
            new TabBar(ctx, root, Pages.Select(p => "settings.tab." + p).ToArray(), _page, i => { _page = i; FocusIndex = -1; Host.Refresh(); });
            var page = UiContext.Box(root, FlexDirection.Column);
            page.style.flexGrow = 1; page.style.alignItems = Align.Stretch;
            UiControl first = null;
            void First(UiControl c) { if (first == null) first = c; }
            void Change() { GameOptions.Changed(); Host.Redraw(); }
            void Option(string key, string[] values, int index, Action<int> set) => First(new UiOption(ctx, page, "settings." + key, values, index, i => { set(i); Change(); }));
            void Switch(string key, bool on, Action<bool> set) => First(new UiToggle(ctx, page, "settings." + key, on, v => { set(v); Change(); }));
            void Volume(string key, int amount, Action<int> set) => First(new UiSlider(ctx, page, "settings." + key, amount, v => { set(v); GameOptions.Changed(); }));
            void Note(string key)
            {
                var l = ctx.TextKey(page, "settings." + key, UiContext.Body, ctx.Colours.TextDim);
                l.style.whiteSpace = WhiteSpace.Normal; l.style.marginTop = 6f;
            }
            void Binds(Bindings binds, bool pad)
            {
                var cols = UiContext.Box(page, FlexDirection.Row); cols.style.alignItems = Align.FlexStart;
                var actions = binds.Actions.ToList(); int half = (actions.Count + 1) / 2;
                for (int c = 0; c < 2; c++)
                {
                    var col = UiContext.Box(cols, FlexDirection.Column);
                    col.style.flexGrow = 1; col.style.flexBasis = 0; col.style.alignItems = Align.Stretch; if (c == 0) col.style.marginRight = 28f;
                    foreach (var a in actions.Skip(c * half).Take(half))
                    {
                        string control = binds[a], name = pad ? InputBinds.PadName(control) : InputBinds.KeyName(InputBinds.Keys[a]);
                        var row = new UiBind(ctx, col, (pad ? "settings.pad." : "settings.key.") + a, name, name != null ? (GlyphShape?)null : control == "South" ? GlyphShape.FaceBottom : control == "East" ? GlyphShape.FaceRight : control == "North" ? GlyphShape.FaceTop : GlyphShape.FaceLeft);
                        row.Wanted = () => Host.Choose(row, pad, got => { binds.Set(a, got); Change(); });
                        First(row);
                    }
                }
            }

            switch (Pages[_page])
            {
                case "graphics":
                {
                    Option("preset", GameSettings.Qualities.Select(q => L.Get("settings." + q)).ToArray(), Array.IndexOf(GameSettings.Qualities, D.Quality),
                        i => { D.Quality = GameSettings.Qualities[i]; D.RenderScale = GameSettings.PresetScale(D.Quality); });
                    Option("render_scale", GameSettings.RenderScales.Select(n => L.Format("ui.percent", ("n", n))).ToArray(), Nearest(GameSettings.RenderScales, D.RenderScale), i => D.RenderScale = GameSettings.RenderScales[i]);
                    First(new UiOption(ctx, page, "settings.window", new[] { L.Get("settings.window.full"), L.Get("settings.window.windowed") }, D.Windowed ? 1 : 0, i => { D.Windowed = i == 1; GameOptions.DisplayChanged(); }));
                    var sizes = GameOptions.Resolutions();
                    int at = D.Width == 0 ? 0 : Math.Max(0, sizes.IndexOf((D.Width, D.Height)));
                    new UiOption(ctx, page, "settings.resolution", sizes.Select(r => Digits.Apply($"\u2066{r.w} × {r.h}\u2069", L.Numerals)).ToArray(), at,
                        i => { (D.Width, D.Height) = i == 0 ? (0, 0) : sizes[i]; GameOptions.DisplayChanged(); });
                    if (_overMatch) Note("quality.note");
                    break;
                }
                case "audio":
                    Volume("volume.master", D.Master, v => D.Master = v); Volume("volume.crowd", D.Crowd, v => D.Crowd = v); Volume("volume.effects", D.Effects, v => D.Effects = v);
                    break;
                case "keyboard":
                    Binds(D.Keys, false); Note("keyboard.note");
                    break;
                case "controller":
                {
                    Binds(D.Pad, true); Note("controller.note");
                    var row = UiContext.Box(page, FlexDirection.Row); row.style.marginTop = 20f;         // a row, so it stands at the reading start
                    var setup = new UiButton(ctx, row, "settings.pad_setup", Host.StartPadSetup);
                    if (!InputSystem.devices.Any(d => d is Joystick && d.added && d.enabled) || _overMatch) setup.SetEnabledState(false);
                    break;
                }
                case "access":
                    Option("text", GameSettings.TextPercents.Select(n => L.Format("ui.percent", ("n", n))).ToArray(), Nearest(GameSettings.TextPercents, D.TextPercent), i => D.TextPercent = GameSettings.TextPercents[i]);
                    Switch("colour_blind", D.ColourBlind, v => D.ColourBlind = v);
                    Switch("reduce_motion", D.ReduceMotion, v => D.ReduceMotion = v);
                    string[] Hold(string key) => new[] { L.Get("settings.hold"), L.Get(key) };
                    Option("sprint_mode", Hold("settings.press_once"), D.SprintToggle ? 1 : 0, i => D.SprintToggle = i == 1);
                    Option("shot_mode", Hold("settings.press_twice"), D.ShotToggle ? 1 : 0, i => D.ShotToggle = i == 1);
                    break;
                default:
                    Option("language", new[] { "English", "العربية" }, Array.IndexOf(GameSettings.Languages, Host.Locale), i => Host.ChooseLocale(GameSettings.Languages[i]));
                    Option("numerals", GameSettings.DigitStyles.Select(d => L.Get("settings.numerals." + d)).ToArray(), Array.IndexOf(GameSettings.DigitStyles, D.Digits), i => D.Digits = GameSettings.DigitStyles[i]);
                    break;
            }
            var foot = UiContext.Box(root, FlexDirection.Row);
            foot.style.justifyContent = Justify.FlexEnd;
            new UiButton(ctx, foot, "settings.reset", () => Host.Ask("ui.reset.title", "ui.reset.body", "ui.reset", Reset));
            new UiHintBar(ctx, root, true, true);
            return first;
        }

        static int Nearest(int[] of, int n) { int best = 0; for (int i = 1; i < of.Length; i++) if (Math.Abs(of[i] - n) < Math.Abs(of[best] - n)) best = i; return best; }

        /// This page's settings only.
        void Reset()
        {
            var o = new GameSettings();
            switch (Pages[_page])
            {
                case "graphics":
                    D.Quality = o.Quality; D.RenderScale = o.RenderScale;
                    if (D.Width != 0 || D.Windowed) { D.Width = D.Height = 0; D.Windowed = false; GameOptions.DisplayChanged(); }
                    break;
                case "audio": D.Master = o.Master; D.Crowd = o.Crowd; D.Effects = o.Effects; break;
                case "keyboard": D.Keys.Reset(); break;
                case "controller": D.Pad.Reset(); break;
                case "access": D.TextPercent = o.TextPercent; D.ColourBlind = D.ReduceMotion = D.SprintToggle = D.ShotToggle = false; break;
                default: D.Digits = o.Digits; break;                          // the language stays: the player must be able to read the screen
            }
            GameOptions.Changed(); Host.Redraw();
        }
    }
}
