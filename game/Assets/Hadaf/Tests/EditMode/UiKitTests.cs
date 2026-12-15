using System.Collections.Generic;
using Hadaf.Localisation;
using Hadaf.Platform;
using Hadaf.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Tests
{
    /// M5 P1: the design system's tokens, focus movement and controls (no panel: positions are given).
    public class UiKitTests
    {
        static UiContext Ctx(string locale)
        {
            var t = StringTable.FromJson(ConfigSource.Read($"loc/{locale}.json"));
            return new UiContext { Loc = new Localiser(t, Localiser.DefaultNumerals(t)) };
        }

        [Test] public void EveryTextColourReadsOnEveryGroundItIsUsedOn()
        {
            foreach (var p in new[] { UiPalette.Standard, UiPalette.ColourBlind })
            {
                foreach (var ground in new[] { p.Bg, p.Panel, p.PanelFocus })
                    foreach (var text in new[] { p.Text, p.TextDim, p.Accent, p.Warn, p.Neg })
                        Assert.GreaterOrEqual(UiPalette.Contrast(text, ground), 4.5f, $"#{ColorUtility.ToHtmlStringRGB(text)} on #{ColorUtility.ToHtmlStringRGB(ground)}");
                Assert.GreaterOrEqual(UiPalette.Contrast(p.Bg, p.Accent), 4.5f, "text on a primary button");
            }
            Assert.AreEqual(21f, UiPalette.Contrast(Color.black, Color.white), 0.01f);
        }

        //  0 big tile | 2 row
        //  1 tile  3  | 4 row          (3 sits beside 1; 5 is a button under the rows, on the far side)
        static readonly Rect[] Layout =
        {
            new Rect(0, 0, 400, 200), new Rect(0, 220, 190, 100), new Rect(450, 0, 500, 60), new Rect(210, 220, 190, 100),
            new Rect(450, 70, 500, 60), new Rect(800, 260, 150, 60),
        };

        [TestCase(0, NavCommand.Down, 1)]
        [TestCase(0, NavCommand.Right, 4)]
        [TestCase(1, NavCommand.Right, 3)]
        [TestCase(1, NavCommand.Up, 0)]
        [TestCase(2, NavCommand.Down, 4)]
        [TestCase(2, NavCommand.Left, 0)]
        [TestCase(4, NavCommand.Down, 5)]
        [TestCase(3, NavCommand.Right, 5)]
        [TestCase(2, NavCommand.Up, 5)]         // wraps to the far end of its column
        [TestCase(2, NavCommand.Right, -1)]     // sideways does not wrap
        public void FocusMovesToTheControlYouSeeThere(int from, NavCommand dir, int to) =>
            Assert.AreEqual(to, FocusNav.Pick(Layout, from, dir));

        [Test] public void EveryControlCanBeReachedWithTheFourDirections()
        {
            var seen = new HashSet<int> { 0 };
            var open = new Queue<int>(seen);
            while (open.Count > 0)
            {
                int at = open.Dequeue();
                foreach (var d in new[] { NavCommand.Up, NavCommand.Down, NavCommand.Left, NavCommand.Right })
                { int to = FocusNav.Pick(Layout, at, d); if (to >= 0 && seen.Add(to)) open.Enqueue(to); }
            }
            Assert.AreEqual(Layout.Length, seen.Count);
        }

        [TestCase("en", NavCommand.Right)]
        [TestCase("ar", NavCommand.Left)]
        public void ValuesGrowTowardsTheReadingEnd(string locale, NavCommand more)
        {
            var ctx = Ctx(locale); var root = new VisualElement(); var nav = new FocusNav();
            UiSlider slider = null; UiOption option = null; UiToggle toggle = null; int told = -1;
            ctx.Build(root, r =>
            {
                slider = new UiSlider(ctx, r, "settings.volume.master", 50, v => told = v);
                option = new UiOption(ctx, r, "settings.preset", new[] { "a", "b" }, 0, null);
                toggle = new UiToggle(ctx, r, "settings.reduce_motion", false, null);
            });
            nav.Push(root, slider);
            nav.Send(more); Assert.AreEqual(55, slider.Amount); Assert.AreEqual(55, told);
            nav.Focus(option); nav.Send(more); nav.Send(more); Assert.AreEqual(1, option.Index, "stops at the last value");
            nav.Focus(toggle); nav.Send(more); Assert.IsTrue(toggle.On);
        }

        [Test] public void DialogTakesTheFocusAndGivesItBack()
        {
            var ctx = Ctx("en"); var root = new VisualElement(); var nav = new FocusNav();
            UiGallery.Screen(ctx, root, nav, 0, null);
            var before = nav.Focused;
            var dialog = UiGallery.Ask(ctx, nav, root);
            Assert.AreNotSame(before, nav.Focused);
            nav.Focus(before); Assert.AreNotSame(before, nav.Focused, "nothing behind the dialog takes the focus");
            nav.Send(NavCommand.Cancel);
            Assert.IsNull(dialog.parent); Assert.AreSame(before, nav.Focused);
        }

        [Test] public void DisabledControlsAndMissingTabsAreSkipped()
        {
            var ctx = Ctx("en"); var root = new VisualElement(); var nav = new FocusNav(); int pressed = 0;
            var off = new UiButton(ctx, root, "ui.apply", () => pressed += 10); off.SetEnabledState(false);
            var on = new UiButton(ctx, root, "ui.reset", () => pressed++);
            nav.Push(root, off);
            Assert.AreSame(on, nav.Focused);
            nav.Send(NavCommand.Submit); Assert.AreEqual(1, pressed);
            Assert.IsFalse(nav.Send(NavCommand.NextTab)); Assert.IsFalse(nav.Send(NavCommand.Cancel));
        }

        [Test] public void ArabicGalleryHasEveryStringAndIsMirrored()
        {
            var ctx = Ctx("ar"); var root = new VisualElement();
            ctx.Build(root, r => UiGallery.Screen(ctx, r, new FocusNav(), 0, null));
            root.Query<Label>().ForEach(l => Assert.IsFalse(l.text.Contains("⟦"), l.text));
            Assert.IsTrue(RtlMirror.IsRtl(root));
            Assert.AreEqual(FlexDirection.RowReverse, root.Q<TabBar>().style.flexDirection.value);
        }
    }
}
