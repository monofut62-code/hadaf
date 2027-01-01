using System;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Street
{
    /// "The wall": five neighbourhoods to beat, one after another. Each win gives a name back to the wall of the roof, and there it stays, in every match.
    public sealed class StreetStory
    {
        public const string Kept = "street.story";
        /// How many are beaten. (-won N: for pictures, nothing is kept.)
        public int Won { get => Mathf.Clamp((int)Hadaf.Platform.CommandLine.Current.Get("won", PlayerPrefs.GetInt(Kept, 0)), 0, StreetRivals.Count); private set { PlayerPrefs.SetInt(Kept, value); PlayerPrefs.Save(); } }
        /// True when this win was a new one.
        public bool Win(int chapter) { if (chapter != Won) return false; Won = chapter + 1; return true; }
        public void Restart() { Won = 0; PlayerPrefs.DeleteKey(Words); PlayerPrefs.Save(); }

        /// The chapters won after a bold word, one bit each. Three of the five or more: the story ends the loud way. (-words 0..31: for pictures, nothing is kept.)
        public const string Words = "street.story.words";
        int Bold => (int)Hadaf.Platform.CommandLine.Current.Get("words", PlayerPrefs.GetInt(Words, 0));
        public void Said(int chapter, bool bold) { PlayerPrefs.SetInt(Words, bold ? Bold | 1 << chapter : Bold & ~(1 << chapter)); PlayerPrefs.Save(); }
        public bool Loud { get { int n = 0; for (int i = 0; i < StreetRivals.Count; i++) n += Bold >> i & 1; return n >= 3; } }

        // Shirts carry white numbers, so none is light. Null: the red they are painted in.
        static readonly Color?[] Shirt = { new Color(0.03f, 0.13f, 0.62f), new Color(0.52f, 0.03f, 0.30f), null, new Color(0.20f, 0.22f, 0.25f), new Color(0.022f, 0.022f, 0.028f) };
        static readonly Color[] Sign = { new Color(0.25f, 0.50f, 1f), new Color(0.93f, 0.28f, 0.66f), StreetView.Them, new Color(0.62f, 0.66f, 0.72f), new Color(0.93f, 0.93f, 0.96f) };
        static readonly int[] Hour = { 2, 0, 0, 1, 1 };                                                              // midday, sunset, sunset, night, night
        public static Color? ShirtOf(int chapter) => chapter < 0 ? null : Shirt[chapter];
        public static Color SignOf(int chapter) => chapter < 0 ? StreetView.Them : Sign[chapter];
        public static int HourOf(int chapter) => Hour[chapter];
        public static string Name(int chapter) => chapter < 0 ? "street.them" : "street.story.rival." + chapter;

        // ------------------------------------------------------------------ the names on the wall
        const float High = 0.80f; const int H = 160, W = 4096, Frames = 6;
        RenderTexture _picture; PanelSettings _like, _page; Font _bold; UIDocument _doc; int _left;

        /// The paint itself: one flat picture on the far wall.
        public void Paint(UIDocument like, Font bold, Material glass, StreetTuning t)
        {
            _like = like.panelSettings; _bold = bold; _picture = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "Names", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; _picture.Create();
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<Collider>()); q.name = "Names on the wall"; q.transform.position = new Vector3(0f, 0.36f + High / 2f, t.Width * 0.5f - 0.012f); q.transform.localScale = new Vector3(High * W / H, High, 1f);
            var m = new Material(glass); m.SetTexture("_BaseMap", _picture); m.SetColor("_BaseColor", Color.white); var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Letters are drawn as a page of the interface into the picture: it joins Arabic letters properly. The page lives for a few frames only: nothing on it moves.
        /// Won names are paint, the others the pale mark of a name that was wiped off. The last is nobody's until the end.
        public void Write(Func<string, string> text, bool rightToLeft)
        {
            Close(); _page = UnityEngine.Object.Instantiate(_like); _page.targetTexture = _picture; _page.clearColor = true; _page.colorClearValue = new Color(0.05f, 0.09f, 0.22f, 0f); _page.scaleMode = PanelScaleMode.ConstantPixelSize; _page.scale = 1f;
            _doc = new GameObject("Names").AddComponent<UIDocument>(); _doc.panelSettings = _page; _left = Frames; var wall = _doc.rootVisualElement; wall.style.flexGrow = 1; wall.style.flexDirection = rightToLeft ? FlexDirection.RowReverse : FlexDirection.Row; wall.style.justifyContent = Justify.SpaceAround; wall.style.alignItems = Align.Center; if (_bold) wall.style.unityFontDefinition = FontDefinition.FromFont(_bold);
            for (int i = 0; i < StreetRivals.Count; i++)
            {
                bool won = i < Won; var l = new Label(!won && i == StreetRivals.Count - 1 ? "" : text("street.story.name." + i)); l.style.color = new Color(0.05f, 0.09f, 0.22f, won ? 0.92f : 0.24f); l.languageDirection = rightToLeft ? LanguageDirection.RTL : LanguageDirection.LTR;
                l.style.fontSize = 104; l.style.marginTop = l.style.marginBottom = l.style.paddingTop = l.style.paddingBottom = 0; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.width = W / 5 - 40; l.style.rotate = new Rotate(i % 2 == 0 ? -1.2f : 1f); wall.Add(l);
            }
        }

        /// Where along the wall a name stands.
        public static float Where(int name, bool rightToLeft) { float x = High * W / H * ((name + 0.5f) / StreetRivals.Count - 0.5f); return rightToLeft ? -x : x; }

        /// Every frame. False when the picture was lost with the graphics device and must be written again.
        public bool Keep() { if (_doc != null && --_left <= 0) Close(); return _picture.IsCreated(); }
        void Close() { if (_doc != null) UnityEngine.Object.Destroy(_doc.gameObject); if (_page != null) UnityEngine.Object.Destroy(_page); _doc = null; _page = null; }
    }
}
