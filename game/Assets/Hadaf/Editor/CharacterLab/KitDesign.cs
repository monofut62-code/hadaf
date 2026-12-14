using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Animation;
using UnityEditor;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// M4 T8: original Hadaf kit masks, drawn from the player's own mesh (not from the third-party kit picture).
    /// Each kit texel is classified from the body part it lies on (bone weights, bind-pose position and normal):
    ///   shirt tile (1001):  R = trim (collar, cuffs, side panels); everything else is the primary colour
    ///   shorts tile (1002): R = trim (side stripes, hem, sock band), G = socks, B = under the shirt (shirt colour);
    ///   the rest is the shorts colour
    /// The match tints these per kit (CharacterSet.KitMaskShirt / KitMaskShorts). Masks are local files (HadafLocal).
    ///   -executeMethod Hadaf.EditorTools.KitDesign.Build
    public static class KitDesign
    {
        public const int Size = 2048;
        const string Out = CharacterLabSetup.Root + "/Textures";

        public static void Build()
        {
            int code = 1;
            try { BuildMasks(); code = 0; }
            catch (Exception e) { Debug.LogError("HADAF_KIT FAILED " + e); }
            EditorApplication.Exit(code);
        }

        enum Part { Torso, Arm, Neck, Hips, UpperLeg, LowerLeg, Other }

        public static void BuildMasks()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterLabSetup.PlayerFbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var anim = go.GetComponent<Animator>();
                var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First();
                var mesh = smr.sharedMesh;
                var baked = new Mesh(); smr.BakeMesh(baked, true);
                var m = smr.transform.localToWorldMatrix;
                var pos = baked.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray();
                var nrm = baked.normals.Select(v => m.MultiplyVector(v).normalized).ToArray();
                var uv = mesh.uv;

                // Body part of each bone, from the humanoid map.
                var part = new Dictionary<Transform, Part>();
                void Map(Part p, params HumanBodyBones[] bs) { foreach (var b in bs) { var t = anim.GetBoneTransform(b); if (t) part[t] = p; } }
                Map(Part.Torso, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder);
                Map(Part.Arm, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
                Map(Part.Neck, HumanBodyBones.Neck, HumanBodyBones.Head);
                Map(Part.Hips, HumanBodyBones.Hips);
                Map(Part.UpperLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
                Map(Part.LowerLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot);
                var bones = smr.bones;
                var bw = mesh.boneWeights;
                // Arm weight per vertex (continuous, so it can be interpolated across a triangle).
                float W(int v, Part p)
                {
                    var b = bw[v]; float w = 0;
                    void A(int i, float x) { if (x > 0 && part.TryGetValue(bones[i], out var q) && q == p) w += x; }
                    A(b.boneIndex0, b.weight0); A(b.boneIndex1, b.weight1); A(b.boneIndex2, b.weight2); A(b.boneIndex3, b.weight3);
                    return w;
                }
                var mats = smr.sharedMaterials;
                int Sub(string prefix) { for (int i = 0; i < mats.Length; i++) if (mats[i] && mats[i].name.StartsWith(prefix)) return i; throw new Exception("no submesh " + prefix); }
                int shirt = Sub("M4_Shirt"), shorts = Sub("M4_ShortsSocks");

                // ---- shirt
                var st = mesh.GetTriangles(shirt);
                var sv = st.Distinct().ToArray();
                float armMax = sv.Where(v => W(v, Part.Arm) > 0.5f).Select(v => Mathf.Abs(pos[v].x)).DefaultIfEmpty(0).Max();
                float torsoTop = sv.Where(v => W(v, Part.Arm) < 0.5f).Select(v => pos[v].y).Max();
                float torsoBottom = sv.Select(v => pos[v].y).Min();
                // Half-width of the torso per 2 cm height band: the side panel is the outer 3.5 cm on each side.
                var half = new float[Bands];
                foreach (var v in sv) if (W(v, Part.Arm) < 0.3f) { int k = Band(pos[v].y); half[k] = Mathf.Max(half[k], Mathf.Abs(pos[v].x)); }
                half = Smooth(half);
                Debug.Log($"HADAF_KIT shirt verts={sv.Length} tris={st.Length / 3} armMaxX={armMax:0.000} torsoY={torsoBottom:0.000}..{torsoTop:0.000} uv=({sv.Min(v => uv[v].x):0.00}..{sv.Max(v => uv[v].x):0.00}, {sv.Min(v => uv[v].y):0.00}..{sv.Max(v => uv[v].y):0.00})");
                // The shirt has an inner layer that shares the outer layer's UVs: draw only faces that point away from
                // the body's axis (the torso's vertical centre line; arm faces are all kept).
                float zc = sv.Average(v => pos[v].z);
                int inner = 0;
                var outerTris = new List<int>();
                for (int t = 0; t < st.Length; t += 3)
                {
                    int a = st[t], b = st[t + 1], c = st[t + 2];
                    Vector3 cen = (pos[a] + pos[b] + pos[c]) / 3f, fn = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                    bool armTri = W(a, Part.Arm) + W(b, Part.Arm) + W(c, Part.Arm) > 1.5f;
                    Vector3 axis = new Vector3(0, cen.y, zc);
                    if (!armTri && Vector3.Dot(fn, cen - axis) < 0) { inner++; continue; }
                    outerTris.AddRange(new[] { a, b, c });
                }
                Debug.Log($"HADAF_KIT shirt inner faces skipped={inner} of {st.Length / 3}");
                var shirtMask = Raster(outerTris.ToArray(), uv, (int a, int b, int c, Vector3 bary) =>
                {
                    Vector3 p = pos[a] * bary.x + pos[b] * bary.y + pos[c] * bary.z;
                    Vector3 n = (nrm[a] * bary.x + nrm[b] * bary.y + nrm[c] * bary.z).normalized;
                    float arm = W(a, Part.Arm) * bary.x + W(b, Part.Arm) * bary.y + W(c, Part.Arm) * bary.z;
                    bool trim;
                    if (arm > 0.5f) trim = Mathf.Abs(p.x) > armMax - 0.035f;                         // cuffs
                    else trim = (p.y > torsoTop - 0.035f && Mathf.Abs(p.x) < 0.10f)                  // collar
                             || (Mathf.Abs(p.x) > Profile(half, p.y) - 0.035f && Mathf.Abs(n.x) > 0.45f && p.y < torsoTop - 0.14f); // side panels
                    return new Color(trim ? 1 : 0, 0, 0, 1);
                });

                // ---- shorts and socks
                var ht = mesh.GetTriangles(shorts);
                var hv = ht.Distinct().ToArray();
                // Socks vs shorts: the original kit's own regions (socks coloured, shorts black), sampled at each vertex.
                var orig = new Texture2D(2, 2); orig.LoadImage(File.ReadAllBytes($"{Out}/Soccer_Outfit_Kit_01_1002_bcolor.png"));
                var isSock = new Dictionary<int, float>();
                foreach (var v in hv) { var c = orig.GetPixelBilinear(uv[v].x - Mathf.Floor(uv[v].x), uv[v].y - Mathf.Floor(uv[v].y)); isSock[v] = c.maxColorComponent > 0.35f ? 1f : 0f; }
                UnityEngine.Object.DestroyImmediate(orig);
                float sockTop = hv.Where(v => isSock[v] > 0.5f).Select(v => pos[v].y).DefaultIfEmpty(0).Max();
                float shortsBottom = hv.Where(v => isSock[v] < 0.5f).Select(v => pos[v].y).Min();
                // Outer edge of each leg of the shorts per height band: a 2.5 cm stripe down the outside.
                var outer = new float[Bands];
                foreach (var v in hv) if (isSock[v] < 0.5f) { int k = Band(pos[v].y); outer[k] = Mathf.Max(outer[k], Mathf.Abs(pos[v].x)); }
                outer = Smooth(outer);
                Debug.Log($"HADAF_KIT shorts verts={hv.Length} sockTop={sockTop:0.000} shortsBottom={shortsBottom:0.000} uv=({hv.Min(v => uv[v].x):0.00}..{hv.Max(v => uv[v].x):0.00}, {hv.Min(v => uv[v].y):0.00}..{hv.Max(v => uv[v].y):0.00})");
                var shortsMask = Raster(ht, uv, (int a, int b, int c, Vector3 bary) =>
                {
                    Vector3 p = pos[a] * bary.x + pos[b] * bary.y + pos[c] * bary.z;
                    Vector3 n = (nrm[a] * bary.x + nrm[b] * bary.y + nrm[c] * bary.z).normalized;
                    float sk = isSock[a] * bary.x + isSock[b] * bary.y + isSock[c] * bary.z;
                    bool sock = sk > 0.5f;
                    bool trim = sock ? p.y > sockTop - 0.035f                                        // sock band
                                     : p.y < shortsBottom + 0.018f || Mathf.Abs(p.x) > Profile(outer, p.y) - 0.025f;   // hem, side stripes
                    // Under the shirt (above its hem + 3 cm): painted in the shirt colour, so the waistband cannot show
                    // where it pokes through the shirt while running.
                    bool under = !sock && p.y > torsoBottom + 0.03f;
                    return new Color(trim && !under ? 1 : 0, sock ? 1 : 0, under ? 1 : 0, 1);
                });

                Save(shirtMask, $"{Out}/Kit_1001_mask.png");
                Save(shortsMask, $"{Out}/Kit_1002_mask.png");
                var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(CharacterLabSetup.SetPath);
                set.KitNumberMesh = NumberMesh(mesh, baked.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray(), st);
                set.KitFabricNormal = FabricNormal();
                set.KitMaskShirt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Kit_1001_mask.png");
                set.KitMaskShorts = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Kit_1002_mask.png");
                EditorUtility.SetDirty(set);
                AssetDatabase.SaveAssets();
                Debug.Log("HADAF_KIT masks ok");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ shirt numbers
        /// Number layout on the back, metres: digit 0.14 x 0.24, 2 cm apart, centred 1.27 m high.
        public const float DigitW = 0.14f, DigitH = 0.24f, DigitGap = 0.02f, NumberY = 1.27f;
        const int GX = 4, GY = 6;

        /// The back-number mesh, in the body mesh's bind space, skinned like the shirt under it: three digit slots
        /// (left and right of a two-digit number, centre of a one-digit one), each a 4 x 6 grid projected onto the
        /// back of the shirt 5 mm out, with the bone weights of the nearest shirt vertex. uv0 = position in the
        /// slot (0..1), uv1.x = slot. The match copies it per player and sets the digits' atlas UVs.
        static Mesh NumberMesh(Mesh body, Vector3[] world, int[] shirtTris)
        {
            var bv = body.vertices; var bn = body.normals; var bw = body.boneWeights;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>();
            var weights = new List<BoneWeight>(); var tris = new List<int>();
            float[] cx = { -(DigitW + DigitGap) * 0.5f, (DigitW + DigitGap) * 0.5f, 0f };
            for (int slot = 0; slot < 3; slot++)
            {
                int start = verts.Count;
                for (int j = 0; j <= GY; j++)
                    for (int i = 0; i <= GX; i++)
                    {
                        float x = cx[slot] + (i / (float)GX - 0.5f) * DigitW, y = NumberY + (j / (float)GY - 0.5f) * DigitH;
                        // Ray from behind (-Z) towards +Z: the first shirt triangle hit is the back surface.
                        float best = float.MaxValue; int bt = -1; Vector3 bb = default;
                        var o = new Vector3(x, y, -1f);
                        for (int t = 0; t < shirtTris.Length; t += 3)
                        {
                            Vector3 a = world[shirtTris[t]], b = world[shirtTris[t + 1]], c = world[shirtTris[t + 2]];
                            if (!RayZ(o, a, b, c, out float d, out Vector3 bary) || d >= best) continue;
                            best = d; bt = t; bb = bary;
                        }
                        if (bt < 0) throw new Exception($"number grid point ({x:0.000}, {y:0.000}) misses the shirt");
                        int ia = shirtTris[bt], ib = shirtTris[bt + 1], ic = shirtTris[bt + 2];
                        Vector3 p = bv[ia] * bb.x + bv[ib] * bb.y + bv[ic] * bb.z;
                        Vector3 n = (bn[ia] * bb.x + bn[ib] * bb.y + bn[ic] * bb.z).normalized;
                        verts.Add(p + n * 0.005f); norms.Add(n);
                        uv0.Add(new Vector2(i / (float)GX, j / (float)GY)); uv1.Add(new Vector2(slot, 0));
                        int near = bb.x >= bb.y && bb.x >= bb.z ? ia : bb.y >= bb.z ? ib : ic;
                        weights.Add(bw[near]);
                    }
                for (int j = 0; j < GY; j++)
                    for (int i = 0; i < GX; i++)
                    {
                        int k = start + j * (GX + 1) + i;
                        // Faces point away from the body (towards -Z, the viewer behind the player).
                        tris.AddRange(new[] { k, k + GX + 1, k + 1, k + 1, k + GX + 1, k + GX + 2 });
                    }
            }
            var mesh = new Mesh { name = "Kit_Numbers" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1);
            mesh.boneWeights = weights.ToArray(); mesh.bindposes = body.bindposes;
            mesh.SetTriangles(tris, 0);
            // Check the winding against the surface normal; flip if the faces point into the body.
            var tri = mesh.triangles;
            Vector3 fn = Vector3.Cross(verts[tri[1]] - verts[tri[0]], verts[tri[2]] - verts[tri[0]]);
            if (Vector3.Dot(fn, norms[tri[0]]) < 0) { for (int t = 0; t < tri.Length; t += 3) (tri[t + 1], tri[t + 2]) = (tri[t + 2], tri[t + 1]); mesh.triangles = tri; }
            mesh.RecalculateBounds();
            string path = CharacterLabSetup.Root + "/Kit_Numbers.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"HADAF_KIT number mesh verts={verts.Count} tris={tris.Count / 3}");
            return mesh;
        }

        /// Ray along +Z from o; barycentric hit and distance.
        static bool RayZ(Vector3 o, Vector3 a, Vector3 b, Vector3 c, out float d, out Vector3 bary)
        {
            d = 0; bary = default;
            if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > o.x || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < o.x ||
                Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > o.y || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < o.y) return false;
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (Mathf.Abs(area) < 1e-12f) return false;
            float w0 = ((b.x - o.x) * (c.y - o.y) - (c.x - o.x) * (b.y - o.y)) / area;
            float w1 = ((c.x - o.x) * (a.y - o.y) - (a.x - o.x) * (c.y - o.y)) / area;
            float w2 = 1 - w0 - w1;
            if (w0 < 0 || w1 < 0 || w2 < 0) return false;
            bary = new Vector3(w0, w1, w2);
            d = a.z * w0 + b.z * w1 + c.z * w2 - o.z;
            return d > 0;
        }

        // ------------------------------------------------------------------ fabric
        /// Original fine knit for the shirt (the third-party shirt maps carry a printed graphic, so they are not used):
        /// a 256 x 256 tiling normal map of small round cells, used as URP Lit's detail normal.
        static Texture2D FabricNormal()
        {
            const int N = 256, Cells = 32; var h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float cs = N / (float)Cells, fx = x / cs, fy = y / cs;
                    float row = Mathf.Floor(fy); float off = ((int)row & 1) * 0.5f;     // staggered rows
                    float dx = (fx + off) - Mathf.Floor(fx + off) - 0.5f, dy = fy - row - 0.5f;
                    h[y * N + x] = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                }
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float hx = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], hy = h[((y + 1) % N) * N + x] - h[((y + N - 1) % N) * N + x];
                    var n = new Vector3(-hx * 1.5f, -hy * 1.5f, 1f).normalized;
                    px[y * N + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false, true); t.SetPixels32(px); t.Apply();
            string path = $"{Out}/Kit_fabric_norm.png";
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.NormalMap; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        const int Bands = 200; const float BandH = 0.01f;                    // 1 cm bands, 0..2 m
        static int Band(float y) => Mathf.Clamp((int)(y / BandH), 0, Bands - 1);
        /// Body outline per band: the max over +-3 bands (fills bands with no vertex), then a +-4 band average.
        static float[] Smooth(float[] a)
        {
            var m = new float[a.Length]; var o = new float[a.Length];
            for (int i = 0; i < a.Length; i++) for (int k = -3; k <= 3; k++) if (i + k >= 0 && i + k < a.Length) m[i] = Mathf.Max(m[i], a[i + k]);
            for (int i = 0; i < a.Length; i++) { float s = 0; int n = 0; for (int k = -4; k <= 4; k++) if (i + k >= 0 && i + k < a.Length && m[i + k] > 0) { s += m[i + k]; n++; } o[i] = n > 0 ? s / n : 0; }
            return o;
        }
        /// Linear interpolation between band centres, so the outline has no steps.
        static float Profile(float[] a, float y)
        {
            float f = Mathf.Clamp(y / BandH - 0.5f, 0, Bands - 1.001f); int i = (int)f;
            return Mathf.Lerp(a[i], a[i + 1], f - i);
        }

        delegate Color Shade(int a, int b, int c, Vector3 bary);

        /// Rasterise triangles in UV space (UV wrapped to 0..1, 2x2 supersampled), then grow islands 8 texels into the
        /// gutters so mip levels and seams do not pick up unpainted texels.
        static Color[] Raster(int[] tris, Vector2[] uv, Shade shade)
        {
            int N = Size;
            var acc = new Color[N * N]; var cnt = new int[N * N];
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                // Wrap the whole triangle by the same tile so it is not torn apart across a UV tile border.
                Vector2 off = new Vector2(Mathf.Floor((uv[a].x + uv[b].x + uv[c].x) / 3f), Mathf.Floor((uv[a].y + uv[b].y + uv[c].y) / 3f));
                Vector2 pa = (uv[a] - off) * N, pb = (uv[b] - off) * N, pc = (uv[c] - off) * N;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x)))), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)))), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))));
                float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
                if (Mathf.Abs(area) < 1e-9f) continue;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        for (int s = 0; s < 4; s++)
                        {
                            float px = x + 0.25f + 0.5f * (s & 1), py = y + 0.25f + 0.5f * (s >> 1);
                            float w0 = ((pb.x - px) * (pc.y - py) - (pc.x - px) * (pb.y - py)) / area;
                            float w1 = ((pc.x - px) * (pa.y - py) - (pa.x - px) * (pc.y - py)) / area;
                            float w2 = 1 - w0 - w1;
                            if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                            acc[y * N + x] += shade(a, b, c, new Vector3(w0, w1, w2)); cnt[y * N + x]++;
                        }
            }
            var o = new Color[N * N];
            for (int i = 0; i < o.Length; i++) o[i] = cnt[i] > 0 ? acc[i] / cnt[i] : new Color(0, 0, 0, 0);
            for (int pass = 0; pass < 8; pass++)
            {
                var n = (Color[])o.Clone();
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        if (o[y * N + x].a > 0) continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int xx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), yy = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (xx < 0 || yy < 0 || xx >= N || yy >= N || o[yy * N + xx].a <= 0) continue;
                            n[y * N + x] = o[yy * N + xx]; break;
                        }
                    }
                o = n;
            }
            for (int i = 0; i < o.Length; i++) o[i].a = 1;
            return o;
        }

        static void Save(Color[] px, string path)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = false; ti.isReadable = true; ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = Size;
            ti.SaveAndReimport();
        }
    }
}
