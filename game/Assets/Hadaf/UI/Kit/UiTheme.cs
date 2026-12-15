using System;
using Hadaf.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// Colour tokens (UI Design System §1). The colour-blind palette replaces the green/red pair with blue/orange.
    public sealed class UiPalette
    {
        public Color Bg, Panel, PanelFocus, Accent, Warn, Neg, Text, TextDim;

        public static readonly UiPalette Standard = new UiPalette
        {
            Bg = Hex(0x0F1B2D), Panel = Hex(0x16263D), PanelFocus = Hex(0x1A2D48), Accent = Hex(0x2BD67B),
            Warn = Hex(0xFFB23F), Neg = Hex(0xFF5A5F), Text = Hex(0xF2F5F8), TextDim = Hex(0xA9B4C2),
        };
        public static readonly UiPalette ColourBlind = new UiPalette
        {
            Bg = Standard.Bg, Panel = Standard.Panel, PanelFocus = Standard.PanelFocus, Accent = Hex(0x5BB8FF),
            Warn = Hex(0xFFE066), Neg = Hex(0xFF9340), Text = Standard.Text, TextDim = Standard.TextDim,
        };

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        /// WCAG 2 contrast ratio of two opaque colours.
        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        static float Luminance(Color c)
        {
            float L(float v) => v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * L(c.r) + 0.7152f * L(c.g) + 0.0722f * L(c.b);
        }
    }

    public enum InputKind { Keyboard, Pad }

    /// Everything a screen needs to build itself. A screen is rebuilt when any of this changes, so controls never
    /// have to restyle themselves. Sizes are pixels at 1080p; PanelSettings scales them with the screen height.
    public sealed class UiContext
    {
        public const int Caption = 14, Body = 18, LabelSize = 22, Title = 28, Headline = 40, Display = 64;
        public const float FocusSeconds = 0.12f, Radius = 6f;

        public Localiser Loc;
        public UiPalette Colours = UiPalette.Standard;
        public Font Regular, Bold;
        public float TextScale = 1f;                 // 1 to 1.5 (accessibility)
        public bool ReduceMotion;
        public InputKind Input = InputKind.Keyboard; // the device used last; the hint bar follows it

        public bool Rtl => Loc.Direction == TextDirection.Rtl;

        public Label Text(VisualElement parent, string text, int size, Color colour, bool bold = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = Mathf.Round(size * TextScale);
            s.color = colour;
            s.unityTextAlign = TextAnchor.MiddleLeft;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0f;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0f;
            if (bold && Bold) s.unityFontDefinition = FontDefinition.FromFont(Bold);
            parent?.Add(l);
            return l;
        }

        public Label TextKey(VisualElement parent, string key, int size, Color colour, bool bold = false) => Text(parent, Loc.Get(key), size, colour, bold);

        /// Clears `root`, builds the screen in its authored left-to-right form, then mirrors it for the language.
        public void Build(VisualElement root, Action<VisualElement> screen)
        {
            root.Clear();
            RtlMirror.Apply(root, TextDirection.Ltr);
            root.style.flexGrow = 1;
            root.style.backgroundColor = Colours.Bg;
            root.style.color = Colours.Text;
            if (Regular) root.style.unityFontDefinition = FontDefinition.FromFont(Regular);
            screen(root);
            RtlMirror.Apply(root, Loc.Direction);
        }

        public static VisualElement Box(VisualElement parent, FlexDirection dir, float gapAfter = 0f)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.flexDirection = dir;
            if (dir == FlexDirection.Row) e.style.alignItems = Align.Center;
            e.style.marginBottom = gapAfter;
            parent?.Add(e);
            return e;
        }
    }
}
