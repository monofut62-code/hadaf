using System.Linq;
using Hadaf.Animation;
using Hadaf.Sim.Data;
using Hadaf.Sim.Players;
using UnityEngine;

namespace Hadaf.Presentation
{
    /// Dresses the reference character in a kit: colours baked from the original Hadaf masks, back numbers and names.
    /// One instance per match, given that match's kits (home, home keeper, away, away keeper, referee).
    public sealed class KitPainter
    {
        const int RefereeKit = 4;
        readonly MatchView.Kit[] _colours;
        readonly Material[] _kits = new Material[18];   // [kit * 2 + slot], then the markings; shared by the players wearing them
        public KitPainter(MatchView.Kit[] kits) { _colours = kits; }

        public void Clear()
        {
            for (int k = 0; k < _kits.Length; k++) if (_kits[k]) { if (k < 10) Object.Destroy(_kits[k].GetTexture("_BaseMap")); Object.Destroy(_kits[k]); }
            foreach (var m in _numberMeshes) Object.Destroy(m);
            _numberMeshes.Clear();
        }

        /// Kit texture from an original Hadaf mask (KitDesign): shirt R = trim; shorts R = trim, G = socks, B = under the shirt.
        /// Baked once per kit and slot, then compressed (DXT1) and made non-readable to free the CPU copy.
        static Texture2D BakeKit(Texture2D mask, MatchView.Kit k, bool shorts)
        {
            var m = mask.GetPixels32();
            var o = new Color32[m.Length];
            Color32 a = shorts ? k.Shorts : k.Shirt;
            for (int i = 0; i < m.Length; i++)
            {
                Color32 c = a;
                if (shorts && m[i].g > 0) c = Color32.Lerp(c, k.Socks, m[i].g / 255f);
                if (!shorts && k.Pattern != KitPattern.Plain && m[i].g > 0) c = Color32.Lerp(c, k.Second, Pattern(k.Pattern, (m[i].g / 255f - 0.5f) * 0.64f, m[i].b / 255f));
                if (m[i].r > 0) c = Color32.Lerp(c, k.Trim, m[i].r / 255f);
                if (shorts && m[i].b > 0) c = Color32.Lerp(c, k.Shirt, m[i].b / 255f);   // waistband under the shirt
                o[i] = c;
            }
            var t = new Texture2D(mask.width, mask.height, TextureFormat.RGBA32, true) { anisoLevel = 4, name = "Kit" };
            t.SetPixels32(o); t.Apply(true); t.Compress(false); t.Apply(false, true);
            return t;
        }

        /// Share of the second colour at a place on the torso: x metres from the centre line, y from 0 (hem) to 1 (collar).
        /// The edges are blended over 4 mm.
        public static float Pattern(KitPattern p, float x, float y)
        {
            float Inside(float d) => Mathf.Clamp01(0.5f + d / 0.004f);           // d: metres inside the edge
            const float Height = 0.62f;                                          // hem to collar, near enough for a width in metres
            switch (p)
            {
                case KitPattern.Stripes: return Inside(Mathf.Abs(Mathf.Repeat(x + 0.07f, 0.14f) - 0.07f) - 0.035f);        // 7 cm, shirt colour in the middle
                case KitPattern.Hoops: return Inside(Mathf.Abs(Mathf.Repeat(y * Height, 0.16f) - 0.08f) - 0.04f);          // 8 cm
                case KitPattern.Halves: return Inside(x);
                case KitPattern.Sash: return Inside(0.055f - Mathf.Abs(x * 0.8f - (y - 0.55f) * Height * 0.6f));           // 11 cm, shoulder to hip
                case KitPattern.Band: return Inside(0.05f - Mathf.Abs(y - 0.60f) * Height);                                // 10 cm across the chest
                default: return 0f;
            }
        }

        /// Number and name colour: the trim, or where that does not read on every colour of the shirt, the best of white and black.
        static Color32 MarkingColour(MatchView.Kit k)
        {
            float Worst(Color32 c) => k.Pattern == KitPattern.Plain ? Contrast(c, k.Shirt) : Mathf.Min(Contrast(c, k.Shirt), Contrast(c, k.Second));
            if (Worst(k.Trim) >= 60f) return k.Trim;
            Color32 white = new Color32(245, 245, 242, 255), black = new Color32(16, 18, 22, 255);
            return Worst(white) >= Worst(black) ? white : black;
        }

        // ---- back numbers
        const int AtlasCells = 37, CellW = 92, CellH = 160;   // digits 0-9, a blank cell, then A-Z
        const int Blank = 10, LetterA = 11;
        /// Original Hadaf stroke font (digits 0-9, then A-Z): polylines on a 0..1 box. Also used by the stadium boards.
        public static readonly float[][][] FontStrokes =
        {
            new[] { new[] { 0f,0, 1,0, 1,1, 0,1, 0,0 } },
            new[] { new[] { 0.6f,0, 0.6f,1 }, new[] { 0.25f,0.75f, 0.6f,1 } },
            new[] { new[] { 0f,1, 1,1, 1,0.5f, 0,0.5f, 0,0, 1,0 } },
            new[] { new[] { 0f,1, 1,1, 1,0, 0,0 }, new[] { 0.2f,0.5f, 1,0.5f } },
            new[] { new[] { 0f,1, 0,0.42f, 1,0.42f }, new[] { 0.78f,1, 0.78f,0 } },
            new[] { new[] { 1f,1, 0,1, 0,0.52f, 1,0.52f, 1,0, 0,0 } },
            new[] { new[] { 1f,1, 0,1, 0,0, 1,0, 1,0.52f, 0,0.52f } },
            new[] { new[] { 0f,1, 1,1, 0.4f,0 } },
            new[] { new[] { 0f,0, 1,0, 1,1, 0,1, 0,0 }, new[] { 0f,0.52f, 1,0.52f } },
            new[] { new[] { 0f,0, 1,0, 1,1, 0,1, 0,0.48f, 1,0.48f } },
            // A-Z
            new[] { new[] { 0f,0, 0.5f,1, 1,0 }, new[] { 0.22f,0.42f, 0.78f,0.42f } },
            new[] { new[] { 0f,0, 0,1, 0.72f,1, 0.95f,0.86f, 0.95f,0.66f, 0.72f,0.52f, 0,0.52f }, new[] { 0.72f,0.52f, 1,0.38f, 1,0.14f, 0.78f,0, 0,0 } },
            new[] { new[] { 1f,1, 0,1, 0,0, 1,0 } },
            new[] { new[] { 0f,0, 0,1, 0.62f,1, 1,0.7f, 1,0.3f, 0.62f,0, 0,0 } },
            new[] { new[] { 1f,1, 0,1, 0,0, 1,0 }, new[] { 0f,0.52f, 0.75f,0.52f } },
            new[] { new[] { 1f,1, 0,1, 0,0 }, new[] { 0f,0.52f, 0.75f,0.52f } },
            new[] { new[] { 1f,1, 0,1, 0,0, 1,0, 1,0.48f, 0.55f,0.48f } },
            new[] { new[] { 0f,0, 0,1 }, new[] { 1f,0, 1,1 }, new[] { 0f,0.52f, 1,0.52f } },
            new[] { new[] { 0.5f,0, 0.5f,1 }, new[] { 0.2f,1, 0.8f,1 }, new[] { 0.2f,0, 0.8f,0 } },
            new[] { new[] { 1f,1, 1,0, 0,0, 0,0.3f } },
            new[] { new[] { 0f,0, 0,1 }, new[] { 1f,1, 0,0.42f }, new[] { 0.32f,0.6f, 1,0 } },
            new[] { new[] { 0f,1, 0,0, 1,0 } },
            new[] { new[] { 0f,0, 0,1, 0.5f,0.45f, 1,1, 1,0 } },
            new[] { new[] { 0f,0, 0,1, 1,0, 1,1 } },
            new[] { new[] { 0f,0, 1,0, 1,1, 0,1, 0,0 } },
            new[] { new[] { 0f,0, 0,1, 1,1, 1,0.5f, 0,0.5f } },
            new[] { new[] { 0f,0, 1,0, 1,1, 0,1, 0,0 }, new[] { 0.6f,0.28f, 1,0 } },
            new[] { new[] { 0f,0, 0,1, 1,1, 1,0.5f, 0,0.5f }, new[] { 0.45f,0.5f, 1,0 } },
            new[] { new[] { 1f,1, 0,1, 0,0.52f, 1,0.52f, 1,0, 0,0 } },
            new[] { new[] { 0f,1, 1,1 }, new[] { 0.5f,1, 0.5f,0 } },
            new[] { new[] { 0f,1, 0,0, 1,0, 1,1 } },
            new[] { new[] { 0f,1, 0.5f,0, 1,1 } },
            new[] { new[] { 0f,1, 0.2f,0, 0.5f,0.6f, 0.8f,0, 1,1 } },
            new[] { new[] { 0f,0, 1,1 }, new[] { 0f,1, 1,0 } },
            new[] { new[] { 0f,1, 0.5f,0.5f, 1,1 }, new[] { 0.5f,0.5f, 0.5f,0 } },
            new[] { new[] { 0f,1, 1,1, 0,0, 1,0 } },
        };
        static Texture2D _digits;

        /// Original Hadaf number font: thick strokes with round joins on a 0..1 box, drawn as a distance field into an
        /// atlas (white, alpha = coverage). One shared texture for every number of every kit.
        static Texture2D Digits()
        {
            if (_digits) return _digits;
            var font = FontStrokes;
            int W = CellW * AtlasCells, H = CellH;
            var px = new Color32[W * H];
            const float mx = 16f, my = 18f, half = 10f;   // margins and half stroke width, texels
            for (int d = 0; d < font.Length; d++)
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < CellW; x++)
                    {
                        float best = 1e9f;
                        foreach (var line in font[d])
                            for (int k = 0; k + 3 < line.Length; k += 2)
                            {
                                var a = new Vector2(mx + line[k] * (CellW - 2 * mx), my + line[k + 1] * (H - 2 * my));
                                var b = new Vector2(mx + line[k + 2] * (CellW - 2 * mx), my + line[k + 3] * (H - 2 * my));
                                var p = new Vector2(x + 0.5f, y + 0.5f); var ab = b - a;
                                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                            }
                        byte al = (byte)(Mathf.Clamp01(half + 0.5f - best) * 255f);
                        int cell = d < 10 ? d : d + 1;           // cell 10 stays blank
                        px[y * W + cell * CellW + x] = new Color32(255, 255, 255, al);
                    }
            _digits = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "HadafDigits", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            _digits.SetPixels32(px); _digits.Apply(true, true);
            return _digits;
        }

        /// A per-player copy of the markings mesh (KitDesign: back, chest and shorts numbers, name) with each slot
        /// pointed at its glyph in the atlas, skinned to the body's bones. Submesh 1 (shorts) has its own material.
        void AddMarkings(GameObject c, CharacterSet set, Material onShirt, Material onShorts, int number, string name)
        {
            var body = c.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First();
            var mesh = Object.Instantiate(set.KitNumberMesh);
            var local = new System.Collections.Generic.List<Vector2>(); var slot = new System.Collections.Generic.List<Vector2>();
            mesh.GetUVs(0, local); mesh.GetUVs(1, slot);
            // Slot layout (KitDesign.Slots): 0-2 back, 3-5 chest, 6-8 shorts (tens, ones, single); 9-16 name (8 slots),
            // 17-25 name (9 slots).
            var glyph = new int[26];
            for (int k = 0; k < glyph.Length; k++) glyph[k] = Blank;
            number = Mathf.Clamp(number, 0, 99);
            for (int b = 0; b < 9; b += 3)
                if (number >= 10) { glyph[b] = number / 10; glyph[b + 1] = number % 10; } else glyph[b + 2] = number;
            name = (name ?? "").ToUpperInvariant();
            if (name.Length > 9) name = name.Substring(0, 9);
            if (name.Length > 0)
            {
                int first = name.Length % 2 == 0 ? 9 + (8 - name.Length) / 2 : 17 + (9 - name.Length) / 2;
                for (int k = 0; k < name.Length; k++) glyph[first + k] = name[k] >= 'A' && name[k] <= 'Z' ? LetterA + (name[k] - 'A') : Blank;
            }
            var uv = new Vector2[local.Count];
            for (int v = 0; v < uv.Length; v++) uv[v] = new Vector2((glyph[(int)slot[v].x] + local[v].x) / AtlasCells, local[v].y);
            mesh.uv = uv;
            var go = new GameObject("Markings");
            go.transform.SetParent(body.transform.parent, false);
            go.transform.localPosition = body.transform.localPosition; go.transform.localRotation = body.transform.localRotation; go.transform.localScale = body.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh; r.bones = body.bones; r.rootBone = body.rootBone; r.localBounds = body.localBounds;
            r.sharedMaterials = new[] { onShirt, onShorts }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _numberMeshes.Add(mesh);
        }

        /// Perceived-brightness distance, to pick a readable marking colour.
        public static float Contrast(Color32 a, Color32 b) => Mathf.Abs((0.3f * a.r + 0.59f * a.g + 0.11f * a.b) - (0.3f * b.r + 0.59f * b.g + 0.11f * b.b));

        readonly System.Collections.Generic.List<Mesh> _numberMeshes = new System.Collections.Generic.List<Mesh>();

        /// Kit materials: [kit * 2 + slot] for kits 0-4 (0-9), markings [10 + kit * 2 + slot] for kits 0-3 (10-17).
        public void ApplyKit(GameObject c, CharacterSet set, int kit, int number, string name)
        {
            if (!set.KitShirt || !set.KitShorts || !set.KitMaskShirt || !set.KitMaskShorts) return;   // older set: reference kit
            Material K(int slot)
            {
                ref var m = ref _kits[kit * 2 + slot];
                if (!m)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    m = new Material(slot == 0 ? set.KitShirt : set.KitShorts) { name = $"Kit{kit}_{slot}" };
                    m.SetTexture("_BaseMap", BakeKit(slot == 0 ? set.KitMaskShirt : set.KitMaskShorts, _colours[kit], slot == 1));
                    m.SetColor("_BaseColor", Color.white);
                    Debug.Log($"HADAF_KIT baked kit={kit} slot={slot} ms={sw.ElapsedMilliseconds}");
                }
                return m;
            }
            foreach (var r in c.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int j = 0; j < mats.Length; j++)
                    if (mats[j] && mats[j].name.StartsWith("M4_Shirt")) mats[j] = K(0);
                    else if (mats[j] && mats[j].name.StartsWith("M4_ShortsSocks")) mats[j] = K(1);
                r.sharedMaterials = mats;
                if (set.KitBodyMesh && r is SkinnedMeshRenderer sk && sk.sharedMesh.vertexCount == set.KitBodyMesh.vertexCount) sk.sharedMesh = set.KitBodyMesh;
            }
            if (kit != RefereeKit && set.KitNumberMesh && set.KitNumber)
            {
                Material N(int slot, Color32 col)
                {
                    ref var nm = ref _kits[10 + kit * 2 + slot];
                    if (!nm) { nm = new Material(set.KitNumber) { name = $"Markings{kit}_{slot}" }; nm.SetTexture("_BaseMap", Digits()); nm.SetColor("_BaseColor", col); }
                    return nm;
                }
                var k = _colours[kit];
                // On the shirt: see MarkingColour. On the shorts: trim or shirt colour, whichever reads better.
                var shortsCol = Contrast(k.Trim, k.Shorts) >= Contrast(k.Shirt, k.Shorts) ? k.Trim : k.Shirt;
                AddMarkings(c, set, N(0, MarkingColour(k)), N(1, shortsCol), number, name);
            }
        }
    }
}
