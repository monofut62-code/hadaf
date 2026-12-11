using Hadaf.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// Mirrors a UI Toolkit tree for right-to-left languages (Localisation Guide §4).
    /// UI Toolkit shapes Arabic and applies BiDi itself, but it does not mirror layouts.
    /// Apply(root, dir) is idempotent: applying the current direction again does nothing,
    /// and switching back restores the original layout exactly.
    /// Works on inline styles (our screens are built in code); elements with the class
    /// "no-mirror" and their children are left untouched.
    public static class RtlMirror
    {
        public const string NoMirrorClass = "no-mirror";
        public const string RtlClass = "hadaf-rtl";

        public static bool IsRtl(VisualElement root) => root.ClassListContains(RtlClass);

        public static void Apply(VisualElement root, TextDirection dir)
        {
            bool wantRtl = dir == TextDirection.Rtl;
            if (IsRtl(root) == wantRtl) return;
            Mirror(root);
            if (wantRtl) root.AddToClassList(RtlClass); else root.RemoveFromClassList(RtlClass);
            SetLanguageDirection(root, wantRtl);
        }

        static void SetLanguageDirection(VisualElement e, bool rtl)
        {
            e.languageDirection = rtl ? LanguageDirection.RTL : LanguageDirection.LTR;
        }

        static void Mirror(VisualElement e)
        {
            if (e.ClassListContains(NoMirrorClass)) return;
            var s = e.style;

            if (s.flexDirection.keyword == StyleKeyword.Undefined)
            {
                var fd = s.flexDirection.value;
                if (fd == FlexDirection.Row) s.flexDirection = FlexDirection.RowReverse;
                else if (fd == FlexDirection.RowReverse) s.flexDirection = FlexDirection.Row;
            }

            if (s.unityTextAlign.keyword == StyleKeyword.Undefined)
                s.unityTextAlign = MirrorAnchor(s.unityTextAlign.value);

            (s.marginLeft, s.marginRight) = (s.marginRight, s.marginLeft);
            (s.paddingLeft, s.paddingRight) = (s.paddingRight, s.paddingLeft);
            (s.borderLeftWidth, s.borderRightWidth) = (s.borderRightWidth, s.borderLeftWidth);
            (s.borderLeftColor, s.borderRightColor) = (s.borderRightColor, s.borderLeftColor);
            (s.borderTopLeftRadius, s.borderTopRightRadius) = (s.borderTopRightRadius, s.borderTopLeftRadius);
            (s.borderBottomLeftRadius, s.borderBottomRightRadius) = (s.borderBottomRightRadius, s.borderBottomLeftRadius);
            (s.left, s.right) = (s.right, s.left);

            foreach (var child in e.Children()) Mirror(child);
        }

        public static TextAnchor MirrorAnchor(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
                case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
                case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
                case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
                default: return a;          // centre alignments are unchanged
            }
        }
    }
}
