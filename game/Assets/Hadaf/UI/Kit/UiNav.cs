using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    public enum NavCommand { Up, Down, Left, Right, Submit, Cancel, PrevTab, NextTab }

    /// Moves the focus between controls by their position on screen, so the same screen works mirrored.
    /// Input devices only send NavCommands; the mouse focuses by hovering and submits by clicking.
    /// UI Toolkit's own focus is not used: it needs a mapped gamepad, and the game also supports unmapped ones.
    public sealed class FocusNav
    {
        sealed class Scope { public VisualElement Root; public UiControl Focused; public Action Cancel; public TabBar Tabs; }
        readonly Stack<Scope> _scopes = new Stack<Scope>();

        /// 1 on a screen, 2 with a dialog open over it.
        public int Depth => _scopes.Count;
        public UiControl Focused => _scopes.Count > 0 ? _scopes.Peek().Focused : null;

        /// Starts a screen (or, on top of it, a dialog): only controls under `root` take the focus until Pop.
        public void Push(VisualElement root, UiControl first, Action cancel = null, TabBar tabs = null)
        {
            if (_scopes.Count > 0) _scopes.Peek().Focused?.SetFocused(false);
            _scopes.Push(new Scope { Root = root, Cancel = cancel, Tabs = tabs });
            foreach (var c in Controls(root)) c.Nav = this;
            Focus(first != null && first.Enabled ? first : FirstEnabled(root));
        }

        public void Pop()
        {
            if (_scopes.Count == 0) return;
            _scopes.Pop().Focused?.SetFocused(false);
            Focused?.SetFocused(true);
        }

        public void Clear() { while (_scopes.Count > 0) _scopes.Pop().Focused?.SetFocused(false); }

        public void Focus(UiControl c)
        {
            if (c == null || !c.Enabled || _scopes.Count == 0) return;
            var s = _scopes.Peek();
            if (s.Focused == c || !Under(c, s.Root)) return;
            s.Focused?.SetFocused(false);
            s.Focused = c;
            c.SetFocused(true);
            c.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(c.ScrollTarget);
        }

        /// Returns true when the command did something.
        public bool Send(NavCommand cmd)
        {
            if (_scopes.Count == 0) return false;
            var s = _scopes.Peek();
            switch (cmd)
            {
                case NavCommand.Submit: if (s.Focused == null) return false; s.Focused.Submit(); return true;
                case NavCommand.Cancel: if (s.Cancel == null) return false; s.Cancel(); return true;
                case NavCommand.PrevTab: return s.Tabs != null && s.Tabs.Step(-1);
                case NavCommand.NextTab: return s.Tabs != null && s.Tabs.Step(1);
            }
            if (s.Focused == null) { Focus(FirstEnabled(s.Root)); return s.Focused != null; }
            // Values grow towards the reading end: right in English, left in Arabic.
            if (cmd == NavCommand.Left || cmd == NavCommand.Right)
                if (s.Focused.Adjust((cmd == NavCommand.Right ? 1 : -1) * (s.Focused.Rtl ? -1 : 1))) return true;

            var list = new List<UiControl>();
            foreach (var c in Controls(s.Root)) if (c.Enabled) list.Add(c);
            var rects = new Rect[list.Count];
            for (int i = 0; i < rects.Length; i++) rects[i] = list[i].worldBound;
            int to = Pick(rects, list.IndexOf(s.Focused), cmd);
            if (to < 0) return false;
            Focus(list[to]);
            return true;
        }

        /// Index of the rectangle to move to, or -1. The nearest one in the direction, strongly preferring those in
        /// line with the current one. Up and down wrap round; left and right do not.
        public static int Pick(IReadOnlyList<Rect> r, int from, NavCommand dir)
        {
            if (from < 0 || from >= r.Count) return r.Count > 0 ? 0 : -1;
            bool vertical = dir == NavCommand.Up || dir == NavCommand.Down;
            float sign = dir == NavCommand.Down || dir == NavCommand.Right ? 1f : -1f;
            int best = -1, wrap = -1;
            float bestScore = float.MaxValue, wrapScore = float.MaxValue;
            for (int i = 0; i < r.Count; i++)
            {
                if (i == from) continue;
                var d = r[i].center - r[from].center;
                float along = sign * (vertical ? d.y : d.x), offset = Mathf.Abs(vertical ? d.x : d.y);
                float across = vertical ? Gap(r[from].xMin, r[from].xMax, r[i].xMin, r[i].xMax) : Gap(r[from].yMin, r[from].yMax, r[i].yMin, r[i].yMax);
                if (!vertical && across > 0f) continue;              // sideways moves stay in the row
                float side = 3f * across + 0.1f * offset;
                if (along > 4f)                                      // level controls are not above or below each other
                {
                    if (along + side < bestScore) { bestScore = along + side; best = i; }
                }
                else if (vertical && along < -4f && along + side < wrapScore) { wrapScore = along + side; wrap = i; }   // the far end
            }
            return best >= 0 ? best : wrap;
        }

        static float Gap(float aMin, float aMax, float bMin, float bMax) => Mathf.Max(0f, Mathf.Max(bMin - aMax, aMin - bMax));

        public static List<UiControl> Controls(VisualElement root) => root.Query<UiControl>().ToList();
        static UiControl FirstEnabled(VisualElement root) => Controls(root).Find(c => c.Enabled);
        static bool Under(VisualElement e, VisualElement root) { for (; e != null; e = e.parent) if (e == root) return true; return false; }
    }
}
