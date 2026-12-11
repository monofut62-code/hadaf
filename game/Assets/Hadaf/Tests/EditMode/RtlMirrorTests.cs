using Hadaf.Localisation;
using Hadaf.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Tests
{
    /// Localisation Guide §4: layout mirroring for RTL.
    public class RtlMirrorTests
    {
        static (VisualElement root, VisualElement row, Label label, VisualElement media) Build()
        {
            var root = new VisualElement();
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginLeft = 10; row.style.marginRight = 2;
            row.style.paddingLeft = 6;
            row.style.left = 30;
            var label = new Label("x");
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.borderLeftWidth = 3;
            var media = new VisualElement();
            media.AddToClassList(RtlMirror.NoMirrorClass);
            media.style.flexDirection = FlexDirection.Row;
            row.Add(label); root.Add(row); root.Add(media);
            return (root, row, label, media);
        }

        [Test] public void RtlMirrorsRowsAlignmentAndSides()
        {
            var (root, row, label, media) = Build();
            RtlMirror.Apply(root, TextDirection.Rtl);
            Assert.AreEqual(FlexDirection.RowReverse, row.style.flexDirection.value);
            Assert.AreEqual(2f, row.style.marginLeft.value.value);
            Assert.AreEqual(10f, row.style.marginRight.value.value);
            Assert.AreEqual(6f, row.style.paddingRight.value.value);
            Assert.AreEqual(30f, row.style.right.value.value);
            Assert.AreEqual(TextAnchor.MiddleRight, label.style.unityTextAlign.value);
            Assert.AreEqual(3f, label.style.borderRightWidth.value);
            Assert.AreEqual(FlexDirection.Row, media.style.flexDirection.value, "no-mirror elements are untouched");
            Assert.AreEqual(LanguageDirection.RTL, root.languageDirection);
            Assert.IsTrue(RtlMirror.IsRtl(root));
        }

        [Test] public void ApplyingTheSameDirectionTwiceIsANoOp()
        {
            var (root, row, _, _) = Build();
            RtlMirror.Apply(root, TextDirection.Rtl);
            RtlMirror.Apply(root, TextDirection.Rtl);
            Assert.AreEqual(FlexDirection.RowReverse, row.style.flexDirection.value);
        }

        [Test] public void SwitchingBackRestoresTheOriginalLayout()
        {
            var (root, row, label, _) = Build();
            RtlMirror.Apply(root, TextDirection.Rtl);
            RtlMirror.Apply(root, TextDirection.Ltr);
            Assert.AreEqual(FlexDirection.Row, row.style.flexDirection.value);
            Assert.AreEqual(10f, row.style.marginLeft.value.value);
            Assert.AreEqual(2f, row.style.marginRight.value.value);
            Assert.AreEqual(6f, row.style.paddingLeft.value.value);
            Assert.AreEqual(30f, row.style.left.value.value);
            Assert.AreEqual(TextAnchor.MiddleLeft, label.style.unityTextAlign.value);
            Assert.AreEqual(LanguageDirection.LTR, root.languageDirection);
        }

        [Test] public void CentreAlignmentIsUnchanged()
        {
            Assert.AreEqual(TextAnchor.MiddleCenter, RtlMirror.MirrorAnchor(TextAnchor.MiddleCenter));
            Assert.AreEqual(TextAnchor.UpperRight, RtlMirror.MirrorAnchor(TextAnchor.UpperLeft));
        }
    }
}
