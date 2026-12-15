using System;
using System.Collections.Generic;
using System.Globalization;
using Hadaf.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// Base of every control: draws its own plate (optionally with the notched corner) and focus ring,
    /// and takes commands from FocusNav. Controls are built for one UiContext and thrown away with the screen.
    public abstract class UiControl : VisualElement
    {
        protected readonly UiContext Ctx;
        public FocusNav Nav;
        public bool Enabled { get; private set; } = true;
        public bool Focused { get; private set; }
        public bool Rtl => Ctx.Rtl;
        protected bool Primary, Notched, Plate = true;

        protected UiControl(UiContext ctx)
        {
            Ctx = ctx;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            if (!ctx.ReduceMotion)
            {
                style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
                style.transitionDuration = new List<TimeValue> { new TimeValue(UiContext.FocusSeconds, TimeUnit.Second) };
                style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut) };
            }
            generateVisualContent += Draw;
            // Move, not enter: a new screen opening under a resting mouse must not take the focus from the pad.
            RegisterCallback<PointerMoveEvent>(_ => Nav?.Focus(this));
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (!Enabled || e.button != 0) return;
                Nav?.Focus(this);
                OnPointer(e.position);
                e.StopPropagation();
            });
        }

        protected Color PlateColour => Primary ? Ctx.Colours.Accent : Focused ? Ctx.Colours.PanelFocus : Ctx.Colours.Panel;
        protected Color TextColour => Primary ? Ctx.Colours.Bg : Ctx.Colours.Text;

        public void SetEnabledState(bool on) { Enabled = on; style.opacity = on ? 1f : 0.45f; }

        internal void SetFocused(bool on)
        {
            Focused = on;
            float k = on ? FocusScale : 1f;
            style.scale = new Scale(new Vector3(k, k, 1f));
            MarkDirtyRepaint();
        }

        protected virtual float FocusScale => 1.04f;
        /// A click at a panel position (the control already has the focus).
        protected virtual void OnPointer(Vector2 world) => Submit();
        public abstract void Submit();
        /// What a list scrolls to when the control takes the focus.
        public virtual VisualElement ScrollTarget => this;
        /// Left/right while focused: +1 towards the reading end. False lets the focus move instead.
        public virtual bool Adjust(int step) => false;

        void Draw(MeshGenerationContext mgc)
        {
            var r = new Rect(0, 0, layout.width, layout.height);
            if (r.width < 1f || r.height < 1f) return;
            var p = mgc.painter2D;
            if (Plate) { p.fillColor = PlateColour; Outline(p, r, UiContext.Radius); p.Fill(); }
            DrawOver(p, r);
            if (!Focused) return;
            // The ring stands off by a gap: directly on an accent-coloured plate it would disappear.
            p.strokeColor = Ctx.Colours.Accent; p.lineWidth = 3f;
            Outline(p, new Rect(r.x - 5f, r.y - 5f, r.width + 10f, r.height + 10f), UiContext.Radius + 5f); p.Stroke();
        }

        protected virtual void DrawOver(Painter2D p, Rect r) { }

        /// Rounded rectangle; a notched one has its reading-end top corner cut.
        void Outline(Painter2D p, Rect r, float radius)
        {
            const float cut = 22f;
            bool cutRight = Notched && !Rtl, cutLeft = Notched && Rtl;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + (cutLeft ? cut : radius), r.yMin));
            if (cutRight) { p.LineTo(new Vector2(r.xMax - cut, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin + cut)); }
            else p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), radius);
            if (cutLeft) p.LineTo(new Vector2(r.xMin, r.yMin + cut));
            else p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), radius);
            p.ClosePath();
        }

        protected void Pad(float x, float y) { style.paddingLeft = style.paddingRight = x; style.paddingTop = style.paddingBottom = y; }
    }

    /// A push button: the primary action is accent-coloured.
    public sealed class UiButton : UiControl
    {
        readonly Action _action;
        public UiButton(UiContext ctx, VisualElement parent, string key, Action action, bool primary = false) : base(ctx)
        {
            _action = action; Primary = primary;
            Pad(32f, 14f);
            style.minWidth = 200f; style.minHeight = 60f; style.justifyContent = Justify.Center;
            ctx.TextKey(this, key, UiContext.LabelSize, TextColour, true);
            parent?.Add(this);
        }
        public override void Submit() => _action?.Invoke();
    }

    /// A menu tile: title and one line under it. Primary tiles are accent-coloured with the notched corner.
    public sealed class UiTile : UiControl
    {
        readonly Action _action;
        public UiTile(UiContext ctx, VisualElement parent, string titleKey, string subtitle, Action action, bool primary = false) : base(ctx)
        {
            _action = action; Primary = primary; Notched = primary;
            Pad(28f, 24f);
            style.flexDirection = FlexDirection.Column; style.alignItems = Align.Stretch; style.justifyContent = Justify.FlexEnd;
            ctx.TextKey(this, titleKey, primary ? UiContext.Headline : UiContext.Title, TextColour, true).style.whiteSpace = WhiteSpace.Normal;
            if (!string.IsNullOrEmpty(subtitle))
                ctx.Text(this, subtitle, UiContext.Body, primary ? TextColour : ctx.Colours.TextDim).style.whiteSpace = WhiteSpace.Normal;
            parent?.Add(this);
        }
        protected override float FocusScale => Primary ? 1.01f : base.FocusScale;     // the large tile would cover the gap to its neighbours
        public override void Submit() => _action?.Invoke();
    }

    /// A card to read, not to press: it takes the focus only so that a list of them scrolls with the pad and the keyboard.
    public sealed class UiCard : UiControl
    {
        readonly VisualElement _frame;                                   // room for the focus ring inside the list
        public override VisualElement ScrollTarget => _frame;
        public UiCard(UiContext ctx, VisualElement parent) : base(ctx)
        {
            Pad(24f, 16f);
            style.flexDirection = FlexDirection.Column; style.alignItems = Align.Stretch;
            _frame = UiContext.Box(parent, FlexDirection.Column);
            _frame.style.paddingLeft = _frame.style.paddingRight = _frame.style.paddingTop = _frame.style.paddingBottom = 9f;
            _frame.Add(this);
        }
        protected override float FocusScale => 1f;
        public override void Submit() { }
    }

    /// A settings row: the label at the reading start, the control at the end.
    public abstract class UiRow : UiControl
    {
        protected UiRow(UiContext ctx, VisualElement parent, string key) : base(ctx)
        {
            Pad(24f, 10f);
            style.minHeight = 64f; style.marginBottom = 14f;
            var l = ctx.TextKey(this, key, UiContext.LabelSize, ctx.Colours.Text);
            l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginRight = 24f;
            parent?.Add(this);
        }
        protected override float FocusScale => 1.01f;     // wide rows: 4 % would push them over their neighbours

        protected Label Value(float width)
        {
            var v = Ctx.Text(this, "", UiContext.LabelSize, Ctx.Colours.Text, true);
            v.style.unityTextAlign = TextAnchor.MiddleCenter; v.style.minWidth = width * Ctx.TextScale;
            return v;
        }
    }

    /// Chooses one of several values with left and right; submit goes to the next one and wraps.
    public sealed class UiOption : UiRow
    {
        readonly string[] _values; readonly Action<int> _changed; readonly Label _value; readonly UiGlyph _prev, _next;
        public int Index { get; private set; }

        public UiOption(UiContext ctx, VisualElement parent, string key, string[] values, int index, Action<int> changed) : base(ctx, parent, key)
        {
            _values = values; _changed = changed;
            _prev = new UiGlyph(ctx, this, GlyphShape.ChevronStart);
            _value = Value(220f);
            _next = new UiGlyph(ctx, this, GlyphShape.ChevronEnd);
            Choose(Mathf.Clamp(index, 0, values.Length - 1), false);
        }
        void Choose(int i, bool notify)
        {
            Index = i; _value.text = _values[i];
            _prev.style.opacity = i > 0 ? 1f : 0.25f; _next.style.opacity = i < _values.Length - 1 ? 1f : 0.25f;
            if (notify) _changed?.Invoke(i);
        }
        public override bool Adjust(int step)
        {
            int i = Index + step;
            if (i >= 0 && i < _values.Length) Choose(i, true);
            return true;                                   // at an end the focus still stays on the row
        }
        public override void Submit() => Choose((Index + 1) % _values.Length, true);
        protected override void OnPointer(Vector2 world)
        {
            if (_prev.worldBound.Contains(world)) Adjust(-1); else if (_next.worldBound.Contains(world)) Adjust(1); else Submit();
        }
    }

    /// On/off: a switch and the word, so the state never depends on colour alone.
    public sealed class UiToggle : UiRow
    {
        const float W = 64f, H = 32f;
        readonly Action<bool> _changed; readonly Label _word; readonly VisualElement _switch;
        public bool On { get; private set; }
        public UiToggle(UiContext ctx, VisualElement parent, string key, bool on, Action<bool> changed) : base(ctx, parent, key)
        {
            _changed = changed; On = on;
            _word = Value(90f);
            _switch = new VisualElement { pickingMode = PickingMode.Ignore };
            _switch.style.width = W; _switch.style.height = H; _switch.style.marginLeft = 12f; _switch.style.flexShrink = 0;
            _switch.generateVisualContent += m =>
            {
                var p = m.painter2D; float c = H * 0.5f, x = On != Rtl ? W - c : c;
                p.lineCap = LineCap.Round; p.lineWidth = H; p.strokeColor = On ? Ctx.Colours.Accent : Ctx.Colours.Bg;
                p.BeginPath(); p.MoveTo(new Vector2(c, c)); p.LineTo(new Vector2(W - c, c)); p.Stroke();
                p.fillColor = On ? Ctx.Colours.Bg : Ctx.Colours.TextDim;
                p.BeginPath(); p.Arc(new Vector2(x, c), 11f, 0f, 360f); p.Fill();
            };
            Add(_switch);
            _word.text = Word;
        }
        string Word => Ctx.Loc.Get(On ? "ui.on" : "ui.off");
        public override void Submit() { On = !On; _word.text = Word; _switch.MarkDirtyRepaint(); _changed?.Invoke(On); }
        public override bool Adjust(int step) { if (step > 0 != On) Submit(); return true; }
    }

    /// An action and the key or button that does it; submit asks for another one (the screen does the asking).
    public sealed class UiBind : UiRow
    {
        public Action Wanted;
        readonly Label _name; readonly UiGlyph _glyph;
        public UiBind(UiContext ctx, VisualElement parent, string key, string name, GlyphShape? face) : base(ctx, parent, key)
        {
            if (face.HasValue) { _glyph = new UiGlyph(ctx, this, face.Value, 40f); _glyph.style.marginRight = 30f; }
            _name = Value(name == null ? 0f : 100f); _name.text = name ?? "";
        }
        /// Shows that it is waiting for a press.
        public void Wait(string text) { _name.text = text; _name.style.color = Ctx.Colours.Accent; if (_glyph != null) _glyph.style.display = DisplayStyle.None; }
        public override void Submit() => Wanted?.Invoke();
    }

    /// A value from 0 to 100 in steps of 5. It fills from the reading start.
    public sealed class UiSlider : UiRow
    {
        const int StepSize = 5; const float W = 260f, H = 32f;
        readonly Action<int> _changed; readonly Label _number; readonly VisualElement _track;
        public int Amount { get; private set; }
        internal VisualElement Track => _track;
        public UiSlider(UiContext ctx, VisualElement parent, string key, int amount, Action<int> changed) : base(ctx, parent, key)
        {
            _changed = changed;
            _track = new VisualElement();
            _track.style.width = W; _track.style.height = H; _track.style.flexShrink = 0;
            _track.generateVisualContent += m =>
            {
                var p = m.painter2D; float y = H * 0.5f, f = Amount / 100f;
                float a = Rtl ? W : 0f, b = Rtl ? W * (1f - f) : W * f;
                p.lineWidth = 8f; p.lineCap = LineCap.Round;
                p.strokeColor = Ctx.Colours.Bg; p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(W, y)); p.Stroke();
                if (Amount > 0) { p.strokeColor = Ctx.Colours.Accent; p.BeginPath(); p.MoveTo(new Vector2(a, y)); p.LineTo(new Vector2(b, y)); p.Stroke(); }
                p.fillColor = Ctx.Colours.Text; p.BeginPath(); p.Arc(new Vector2(b, y), 12f, 0f, 360f); p.Fill();
            };
            _track.RegisterCallback<PointerDownEvent>(e => { _track.CapturePointer(e.pointerId); Nav?.Focus(this); FromPointer(e.localPosition.x); e.StopPropagation(); });
            _track.RegisterCallback<PointerMoveEvent>(e => { if (_track.HasPointerCapture(e.pointerId)) FromPointer(e.localPosition.x); });
            _track.RegisterCallback<PointerUpEvent>(e => _track.ReleasePointer(e.pointerId));
            Add(_track);
            _number = Value(80f); _number.style.marginLeft = 12f;
            Choose(amount, false);
        }
        void FromPointer(float x)
        {
            float f = Mathf.Clamp01(x / W); if (Rtl) f = 1f - f;
            Choose(Mathf.RoundToInt(f * 100f / StepSize) * StepSize, true);
        }
        void Choose(int v, bool notify)
        {
            v = Mathf.Clamp(v, 0, 100);
            bool same = v == Amount; Amount = v;
            _number.text = Bidi.Isolate(Digits.Apply(v.ToString(CultureInfo.InvariantCulture), Ctx.Loc.Numerals));
            _track.MarkDirtyRepaint();
            if (notify && !same) _changed?.Invoke(v);
        }
        public override bool Adjust(int step) { Choose(Amount + step * StepSize, true); return true; }
        public override void Submit() { }
    }

    /// One tab of a TabBar; the selected one is underlined and bold.
    public sealed class UiTab : UiControl
    {
        readonly TabBar _bar; readonly int _index;
        internal UiTab(UiContext ctx, TabBar bar, int index, string key) : base(ctx)
        {
            _bar = bar; _index = index; Plate = false;
            Pad(24f, 12f); style.marginRight = 16f;
            bool sel = bar.Selected == index;
            ctx.TextKey(this, key, UiContext.LabelSize, sel ? ctx.Colours.Text : ctx.Colours.TextDim, sel);
        }
        public override void Submit() => _bar.Select(_index);
        protected override void DrawOver(Painter2D p, Rect r)
        {
            if (_bar.Selected != _index) return;
            p.strokeColor = Ctx.Colours.Accent; p.lineWidth = 4f;
            p.BeginPath(); p.MoveTo(new Vector2(r.xMin + 12f, r.yMax - 2f)); p.LineTo(new Vector2(r.xMax - 12f, r.yMax - 2f)); p.Stroke();
        }
    }

    /// Tabs along the top of a screen. The screen rebuilds itself in `selected`. Shoulder buttons step through them.
    public sealed class TabBar : VisualElement
    {
        readonly int _count; readonly Action<int> _selected;
        public int Selected { get; }
        public TabBar(UiContext ctx, VisualElement parent, string[] keys, int index, Action<int> selected)
        {
            Selected = index; _count = keys.Length; _selected = selected;
            style.flexDirection = FlexDirection.Row; style.marginBottom = 24f; style.flexShrink = 0;
            for (int i = 0; i < keys.Length; i++) Add(new UiTab(ctx, this, i, keys[i]));
            parent?.Add(this);
        }
        internal void Select(int i) { if (i != Selected) _selected?.Invoke(i); }
        public bool Step(int d) { int i = Selected + d; if (i < 0 || i >= _count) return false; Select(i); return true; }
    }

    /// A question over the screen. Opening it moves the focus into it; closing gives the focus back.
    public sealed class UiDialog : VisualElement
    {
        readonly FocusNav _nav;
        public UiDialog(UiContext ctx, FocusNav nav, VisualElement root, string titleKey, string bodyKey, string yesKey, Action yes, string noKey = "ui.cancel")
        {
            _nav = nav;
            style.position = Position.Absolute; style.left = style.right = style.top = style.bottom = 0f;
            style.backgroundColor = new Color(0f, 0f, 0f, 0.7f);
            style.alignItems = Align.Center; style.justifyContent = Justify.Center;
            var box = UiContext.Box(this, FlexDirection.Column);
            var s = box.style;
            s.width = 820f; s.backgroundColor = ctx.Colours.Bg;
            s.paddingLeft = s.paddingRight = 48f; s.paddingTop = s.paddingBottom = 40f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = UiContext.Radius;
            ctx.TextKey(box, titleKey, UiContext.Title, ctx.Colours.Text, true).style.marginBottom = 12f;
            var body = ctx.TextKey(box, bodyKey, UiContext.LabelSize, ctx.Colours.TextDim);
            body.style.whiteSpace = WhiteSpace.Normal; body.style.marginBottom = 32f;
            var row = UiContext.Box(box, FlexDirection.Row);
            row.style.justifyContent = Justify.FlexEnd;
            var no = new UiButton(ctx, row, noKey, Close); no.style.marginRight = 24f;
            new UiButton(ctx, row, yesKey, () => { Close(); yes?.Invoke(); }, true);
            RtlMirror.Apply(this, ctx.Loc.Direction);
            root.Add(this);
            nav.Push(this, no, Close);                     // the safe answer has the focus first
        }
        void Close() { _nav.Pop(); RemoveFromHierarchy(); }
    }

    public enum GlyphShape { ChevronStart, ChevronEnd, FaceBottom, FaceRight, Up, Down, FaceTop, FaceLeft }

    /// Small drawn symbols, so nothing depends on the font having them. Pad buttons are shown by position
    /// (which of the four face buttons), which is right for every make of controller.
    public sealed class UiGlyph : VisualElement
    {
        public UiGlyph(UiContext ctx, VisualElement parent, GlyphShape shape, float size = 32f)
        {
            pickingMode = PickingMode.Ignore;
            style.width = style.height = size; style.flexShrink = 0;
            generateVisualContent += m =>
            {
                var p = m.painter2D; float s = size, c = s * 0.5f;
                if (shape == GlyphShape.ChevronStart || shape == GlyphShape.ChevronEnd)
                {
                    float d = (shape == GlyphShape.ChevronEnd) != ctx.Rtl ? 1f : -1f;
                    p.strokeColor = ctx.Colours.Text; p.lineWidth = 4f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                    p.BeginPath(); p.MoveTo(new Vector2(c - d * s * 0.12f, s * 0.25f)); p.LineTo(new Vector2(c + d * s * 0.14f, c)); p.LineTo(new Vector2(c - d * s * 0.12f, s * 0.75f)); p.Stroke();
                }
                else if (shape == GlyphShape.Up || shape == GlyphShape.Down)
                {
                    float d = shape == GlyphShape.Up ? -1f : 1f;
                    p.fillColor = shape == GlyphShape.Up ? ctx.Colours.Accent : ctx.Colours.Neg;
                    p.BeginPath(); p.MoveTo(new Vector2(c, c + d * s * 0.28f)); p.LineTo(new Vector2(c - s * 0.3f, c - d * s * 0.24f)); p.LineTo(new Vector2(c + s * 0.3f, c - d * s * 0.24f)); p.ClosePath(); p.Fill();
                }
                else
                    for (int i = 0; i < 4; i++)            // 0 bottom, 1 right, 2 top, 3 left
                    {
                        var at = new Vector2(c, c) + s * 0.32f * new Vector2(i == 1 ? 1f : i == 3 ? -1f : 0f, i == 0 ? 1f : i == 2 ? -1f : 0f);
                        bool on = i == (shape == GlyphShape.FaceBottom ? 0 : shape == GlyphShape.FaceRight ? 1 : shape == GlyphShape.FaceTop ? 2 : 3);
                        p.BeginPath(); p.Arc(at, s * (on ? 0.17f : 0.13f), 0f, 360f);
                        if (on) { p.fillColor = ctx.Colours.Text; p.Fill(); } else { p.strokeColor = ctx.Colours.TextDim; p.lineWidth = 2f; p.Stroke(); }
                    }
            };
            parent?.Add(this);
        }
    }

    /// The line of button hints at the bottom of a screen, for the device used last.
    public sealed class UiHintBar : VisualElement
    {
        public UiHintBar(UiContext ctx, VisualElement parent, bool back = true, bool tabs = false)
        {
            style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; style.flexShrink = 0; style.marginTop = 20f; style.minHeight = 40f;
            bool pad = ctx.Input == InputKind.Pad;
            void Hint(string key, GlyphShape? glyph, params string[] caps)
            {
                if (glyph.HasValue) new UiGlyph(ctx, this, glyph.Value, 36f);
                else foreach (var cap in caps)
                {
                    var s = ctx.Text(this, cap, UiContext.Body, ctx.Colours.Text, true).style;
                    s.backgroundColor = ctx.Colours.PanelFocus; s.paddingLeft = s.paddingRight = 10f; s.paddingTop = s.paddingBottom = 2f;
                    s.marginRight = 6f; s.unityTextAlign = TextAnchor.MiddleCenter;
                    s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4f;
                }
                var l = ctx.TextKey(this, key, UiContext.Body, ctx.Colours.TextDim);
                l.style.marginLeft = 6f; l.style.marginRight = 36f;
            }
            if (pad) Hint("ui.hint.select", GlyphShape.FaceBottom); else Hint("ui.hint.select", null, "Enter");
            if (back) { if (pad) Hint("ui.hint.back", GlyphShape.FaceRight); else Hint("ui.hint.back", null, "Esc"); }
            if (tabs) { if (pad) Hint("ui.hint.tabs", null, "L1", "R1"); else Hint("ui.hint.tabs", null, "Q", "E"); }
            parent?.Add(this);
        }
    }
}
