using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.UI
{
    /// Finds layout faults on a laid-out screen: cut text, text outside its control or the screen, controls that
    /// overlap, missing strings. Needs a live panel (run in the player after layout). Returns one line per fault.
    public static class UiAudit
    {
        public static List<string> Check(VisualElement root)
        {
            var faults = new List<string>();
            var screen = root.worldBound;
            root.Query<Label>().ForEach(l =>
            {
                if (string.IsNullOrEmpty(l.text) || !Shown(l, root)) return;
                string name = "\"" + (l.text.Length > 30 ? l.text.Substring(0, 30) + "…" : l.text) + "\"";
                if (l.text.IndexOf('⟦') >= 0) faults.Add("missing string " + name);
                var box = l.contentRect;
                bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                var need = l.MeasureTextSize(l.text, box.width, wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                if (need.x > box.width + 1.5f || need.y > box.height + 1.5f) faults.Add($"cut text {name}: needs {need.x:0}x{need.y:0}, has {box.width:0}x{box.height:0}");
                if (l.GetFirstAncestorOfType<ScrollView>() == null && !Inside(l.worldBound, screen)) faults.Add("text off the screen " + name);
                var c = l.GetFirstAncestorOfType<UiControl>();
                if (c != null && !Inside(l.worldBound, c.worldBound)) faults.Add("text outside its control " + name);
            });
            var controls = FocusNav.Controls(root).FindAll(c => Shown(c, root) && c.GetFirstAncestorOfType<UiDialog>() == null);
            for (int i = 0; i < controls.Count; i++)
                for (int j = i + 1; j < controls.Count; j++)
                {
                    Rect a = controls[i].worldBound, b = controls[j].worldBound;
                    float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (w > 1f && h > 1f) faults.Add($"controls overlap: {controls[i].GetType().Name} {a} and {controls[j].GetType().Name} {b}");
                }
            return faults;
        }

        static bool Shown(VisualElement e, VisualElement root)
        {
            for (; e != null && e != root.parent; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        static bool Inside(Rect a, Rect b) => a.xMin >= b.xMin - 1.5f && a.yMin >= b.yMin - 1.5f && a.xMax <= b.xMax + 1.5f && a.yMax <= b.yMax + 1.5f;
    }
}
