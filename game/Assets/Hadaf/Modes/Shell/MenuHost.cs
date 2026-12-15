using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.InputBridge;
using Hadaf.Localisation;
using Hadaf.Platform;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// One menu screen. It is built again whenever the language, the input device or the text size changes,
    /// so it keeps no elements, only the data it shows.
    public abstract class MenuScreen
    {
        public MenuHost Host;
        internal int FocusIndex = -1;
        /// The match stays visible, darkened, behind the screen.
        public virtual bool OverMatch => false;
        /// Builds the screen and returns the control that has the focus first (null: the screen has none).
        public abstract UiControl Build(UiContext ctx, VisualElement root);
        public virtual void Cancel() => Host.Back();
        public virtual void StartButton() { }
        public virtual void AnyButton() { }
    }

    /// Draws the open screen, sends it the input of every device, and runs the setup of a new generic controller.
    /// It lives for the whole game, across the menu and match scenes.
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuHost : MonoBehaviour
    {
        public Font Regular, Bold;

        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>();
        readonly Stack<MenuScreen> _stack = new Stack<MenuScreen>();
        readonly FocusNav _nav = new FocusNav();
        readonly HashSet<int> _seenPads = new HashSet<int>();
        VisualElement _root;
        InputKind _drawnFor;
        int _shownFrame = -1;
        bool _dirty;
        PadSetup _setup;

        public readonly MenuInput Input = new MenuInput();
        public MenuScreen Current => _stack.Count > 0 ? _stack.Peek() : null;
        public bool Visible => _stack.Count > 0;
        public VisualElement Root => _root;
        public FocusNav Nav => _nav;
        public string Locale { get; private set; } = "en";
        /// Text size from the settings; SetTextScale tries another one without saving it (tests), 0 goes back.
        public float TextScale => _tryScale > 0f ? _tryScale : GameOptions.Data.TextPercent / 100f;
        float _tryScale;
        public bool SettingUpPad => _setup != null;
        /// Off during a match: MatchDirector looks after new controllers then.
        public bool WatchPads = true;

        void Awake()
        {
            foreach (var f in new[] { "en", "ar" }) _tables[f] = StringTable.FromJson(ConfigSource.Read($"loc/{f}.json"));
            string want = CommandLine.Current.Get("lang", GameOptions.Data.Language != "" ? GameOptions.Data.Language : Application.systemLanguage == SystemLanguage.Arabic ? "ar" : "en");
            Locale = _tables.ContainsKey(want) ? want : "en";
            _root = new VisualElement { name = "menu" };
            _root.style.position = Position.Absolute; _root.style.left = _root.style.right = _root.style.top = _root.style.bottom = 0f;
            GetComponent<UIDocument>().rootVisualElement.Add(_root);
            GetComponent<UIDocument>().rootVisualElement.pickingMode = PickingMode.Ignore;
            Draw();
        }

        // ---- screens
        public void Show(MenuScreen s) { _stack.Clear(); Open(s); }
        public void Open(MenuScreen s) { Remember(); s.Host = this; _stack.Push(s); Draw(); }
        public void Back() { if (_stack.Count > 1) { _stack.Pop(); Draw(); } }
        public void Hide() { _stack.Clear(); Draw(); }

        public void SetLocale(string locale) { if (_tables.ContainsKey(locale) && locale != Locale) { Locale = locale; Redraw(); } }
        /// The player's own choice of language: it is saved.
        public void ChooseLocale(string locale)
        {
            SetLocale(locale);
            if (GameOptions.Data.Language != Locale) { GameOptions.Data.Language = Locale; GameOptions.Changed(); }
        }
        public void SetTextScale(float s) { _tryScale = s; Redraw(); }
        public void ToggleLocale() => ChooseLocale(Locale == "en" ? "ar" : "en");
        /// Builds the open screen again after its data changed; the focus stays where it is.
        public void Redraw() { if (_nav.Depth > 1 && _setup == null) { _dirty = true; return; } Remember(); Draw(); }
        /// The same, with the focus back on the screen's first control (not under an open question).
        public void Refresh() { if (_nav.Depth > 1) { _dirty = true; return; } if (Current != null) Current.FocusIndex = -1; Draw(); }
        void Remember() { if (Current != null && _nav.Depth == 1 && _nav.Focused != null) Current.FocusIndex = FocusNav.Controls(_root).IndexOf(_nav.Focused); }

        public UiContext Context()
        {
            var t = _tables[Locale];
            var o = GameOptions.Data;
            return new UiContext
            {
                Loc = new Localiser(t, o.Digits == "western" ? Numerals.Western : o.Digits == "eastern" ? Numerals.Eastern : Localiser.DefaultNumerals(t)),
                Regular = Regular, Bold = Bold, TextScale = TextScale, Input = Input.Kind, Colours = GameOptions.Palette, ReduceMotion = o.ReduceMotion,
            };
        }

        void Draw()
        {
            _dirty = false;
            _shownFrame = Time.frameCount;
            _drawnFor = Input.Kind;
            _nav.Clear();
            var s = Current;
            _root.style.display = s == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (s == null) { _root.Clear(); return; }
            UiControl first = null;
            var ctx = Context();
            ctx.Build(_root, r =>
            {
                r.style.paddingLeft = r.style.paddingRight = 64f; r.style.paddingTop = 40f; r.style.paddingBottom = 24f;
                if (_setup != null) DrawPadSetup(ctx, r); else first = s.Build(ctx, r);
            });
            if (s.OverMatch) _root.style.backgroundColor = new Color(ctx.Colours.Bg.r, ctx.Colours.Bg.g, ctx.Colours.Bg.b, 0.9f);
            var all = FocusNav.Controls(_root);
            if (s.FocusIndex >= 0 && s.FocusIndex < all.Count && all[s.FocusIndex].Enabled) first = all[s.FocusIndex];
            _nav.Push(_root, first, s.Cancel, _root.Q<TabBar>());
        }

        /// A question over the current screen.
        public void Ask(string title, string body, string yesKey, System.Action yes) => new UiDialog(Context(), _nav, _root, title, body, yesKey, yes);

        void Update()
        {
            Input.Poll(Time.unscaledTime);
            if (!Visible) return;
            if (_chosen != null) { RunChoice(); return; }
            if (WatchPads && WatchForPads()) return;
            if (_shownFrame == Time.frameCount) return;                    // the press that opened this screen is not also for it
            if (HumanInput.LanguagePressed() && _nav.Depth <= 1) { ToggleLocale(); return; }
            var s = Current;
            if (Input.Start && _nav.Depth <= 1) s.StartButton();
            else if (Input.Any && _nav.Depth <= 1) s.AnyButton();
            foreach (var c in Input.Pressed)
            {
                if (Current != s || _shownFrame == Time.frameCount) break; // the screen changed: the rest was not meant for the new one
                _nav.Send(c);
            }
            if (Visible && Input.Kind != _drawnFor) _dirty = true;
            if (_dirty && _nav.Depth <= 1) Redraw();                       // the hints follow the device (not under an open question)
        }

        // ---- choosing a control (settings)
        Action<string> _chosen; bool _choosePad, _released; float _chooseUntil;
        public bool Choosing => _chosen != null;

        /// Waits for a key or a gamepad button for the row. Esc leaves the old one, and so do five seconds without a press
        /// (a pad has no button to spare for that).
        public void Choose(UiBind row, bool pad, Action<string> chosen)
        {
            _choosePad = pad; _chosen = chosen; _released = false; _chooseUntil = Time.unscaledTime + 5f;
            row.Wait(Context().Loc.Get(pad ? "settings.press_button" : "settings.press_key"));
        }

        void RunChoice()
        {
            string got = null; bool esc = false;
            if (!_released) _released = !InputBinds.AnyDown(_choosePad) && !InputBinds.AnyDown(false);      // the press that opened it
            else { got = InputBinds.Pressed(_choosePad); esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame; }
            if (got == null && !esc && Time.unscaledTime < _chooseUntil) return;
            var done = _chosen; _chosen = null;
            if (got != null) done(got); else Redraw();
        }

        // ---- generic controllers
        /// The setup once more, from the settings.
        public void StartPadSetup()
        {
            var d = Input.PadDevice != null && Input.PadDevice.added ? Input.PadDevice : InputSystem.devices.FirstOrDefault(x => x is Joystick && x.added && x.enabled);
            if (d != null) { _setup = new PadSetup(d); Redraw(); }
        }

        /// Uses the saved mapping of a newly seen controller, or runs its setup. True while the setup is open.
        bool WatchForPads()
        {
            if (_setup == null)
                foreach (var d in InputSystem.devices)
                {
                    if (!(d is Joystick) || !d.added || !d.enabled || !_seenPads.Add(d.deviceId)) continue;
                    var m = PadMapping.Load(d);
                    Debug.Log($"HADAF_PAD menu found '{PadMapping.ProductOf(d)}' mapping={(m != null ? "saved" : "none")}");
                    if (m != null) { Input.Pad = m; Input.PadDevice = d; }
                    else { _setup = new PadSetup(d); Redraw(); break; }
                }
            if (_setup == null) return false;
            if (HumanInput.CancelPressed() || !_setup.Device.added) { _setup = null; Redraw(); return true; }
            bool wrong = _setup.WrongDirection, step = _setup.Poll();
            if (_setup.Done)
            {
                _setup.Result.Save(_setup.Device);
                Input.Pad = _setup.Result; Input.PadDevice = _setup.Device;
                _setup = null; Redraw();
            }
            else if (step || wrong != _setup.WrongDirection) Redraw();
            return true;
        }

        void DrawPadSetup(UiContext ctx, VisualElement root)
        {
            var box = UiContext.Box(root, FlexDirection.Column);
            box.style.flexGrow = 1; box.style.justifyContent = Justify.Center;
            void Line(string text, int size, Color c, float gap, bool bold = false)
            {
                var l = ctx.Text(box, text, size, c, bold);
                l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.Normal; l.style.marginBottom = gap;
            }
            Line(ctx.Loc.Get("hud.pad.title"), UiContext.Headline, ctx.Colours.Accent, 24f, true);
            Line(ctx.Loc.Get("hud.pad.step." + (_setup.WrongDirection ? "right_again" : _setup.Current)), UiContext.Headline, ctx.Colours.Text, 16f);
            Line(ctx.Loc.Format("hud.pad.progress", ("n", _setup.Step + 1), ("total", PadSetup.Steps.Length)), UiContext.LabelSize, ctx.Colours.TextDim, 32f);
            Line(ctx.Loc.Get("menu.pad.skip"), UiContext.Body, ctx.Colours.TextDim, 0f);
        }
    }
}
