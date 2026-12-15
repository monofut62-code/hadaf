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
                // Some inner faces pass that test (folds at the hem, the sleeves) and, mirrored, would paint the other side's
                // pattern. So where faces share a texel, the one that faces most squarely away from its axis wins; a
                // sleeve's axis is the mean of its vertices in each 1 cm slice.
                var sleeve = new Dictionary<int, (Vector3 sum, int n)>();
                int Slice(float x) => Mathf.RoundToInt(x * 100f);
                foreach (var v in sv) if (W(v, Part.Arm) > 0.5f) { sleeve.TryGetValue(Slice(pos[v].x), out var e); sleeve[Slice(pos[v].x)] = (e.sum + pos[v], e.n + 1); }
                var facing = new float[st.Length / 3];
                for (int t = 0; t < st.Length; t += 3)
                {
                    int a = st[t], b = st[t + 1], c = st[t + 2];
                    Vector3 cen = (pos[a] + pos[b] + pos[c]) / 3f, fn = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]).normalized, axis = new Vector3(0, cen.y, zc);
                    if (W(a, Part.Arm) + W(b, Part.Arm) + W(c, Part.Arm) > 1.5f && sleeve.TryGetValue(Slice(cen.x), out var e)) axis = new Vector3(cen.x, e.sum.y / e.n, e.sum.z / e.n);
                    facing[t / 3] = Vector3.Dot(fn, (cen - axis).normalized);
                }
                var shirtMask = Raster(st, uv, (int a, int b, int c, Vector3 bary) =>
                {
                    Vector3 p = pos[a] * bary.x + pos[b] * bary.y + pos[c] * bary.z;
                    Vector3 n = (nrm[a] * bary.x + nrm[b] * bary.y + nrm[c] * bary.z).normalized;
                    float arm = W(a, Part.Arm) * bary.x + W(b, Part.Arm) * bary.y + W(c, Part.Arm) * bary.z;
                    bool trim;
                    if (arm > 0.5f) trim = Mathf.Abs(p.x) > armMax - 0.035f;                         // cuffs
                    else trim = (p.y > torsoTop - 0.035f && Mathf.Abs(p.x) < 0.10f)                  // collar
                             || (Mathf.Abs(p.x) > Profile(half, p.y) - 0.035f && Mathf.Abs(n.x) > 0.45f && p.y < torsoTop - 0.14f); // side panels
                    // G, B: where the texel lies on the torso, for the match's kit patterns (M5 P3): G = across (0.5 is the
                    // centre line, 1 = 0.32 m to the player's left), B = up from the hem to the collar. Sleeves: 0, no pattern.
                    if (arm > 0.5f) return new Color(trim ? 1 : 0, 0, 0, 1);
                    return new Color(trim ? 1 : 0, Mathf.Clamp(0.5f - p.x / 0.64f, 0.02f, 1f), Mathf.Clamp01((p.y - torsoBottom) / (torsoTop - torsoBottom)), 1);
                }, facing);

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
                set.KitNumberMesh = MarkingsMesh(mesh, pos, outerTris.ToArray(), mesh.GetTriangles(shorts));
                set.KitBodyMesh = BodyMesh(mesh, pos, ht, torsoBottom, zc, m.inverse);
                set.KitFabricNormal = FabricNormal();
                set.KitMaskShirt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Kit_1001_mask.png");
                set.KitMaskShorts = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Kit_1002_mask.png");
                EditorUtility.SetDirty(set);
                AssetDatabase.SaveAssets();
                Debug.Log("HADAF_KIT masks ok");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ shirt markings
        /// All markings of one player in one skinned mesh (one draw call): glyph slots projected onto the kit 5 mm
        /// out, each a 4 x 6 grid with the bone weights of the nearest kit vertex. uv0 = position in the slot (0..1),
        /// uv1.x = slot id. The match copies the mesh per player and points each slot at a glyph of its atlas.
        ///   0-2   back number   (tens, ones, single), digit 0.14 x 0.24 m, centred 1.27 m high
        ///   3-5   chest number  (tens, ones, single), digit 0.055 x 0.09 m, centred 1.37 m high
        ///   6-8   shorts number (tens, ones, single), digit 0.045 x 0.075 m, front of the right leg, 0.72 m high
        ///   9-16  name, 8 letter slots (even-length names); 17-25 name, 9 slots (odd lengths); letter 0.032 x 0.05 m
        public const int SlotBack = 0, SlotChest = 3, SlotShorts = 6, SlotNameEven = 9, SlotNameOdd = 17, SlotCount = 26;
        const int GX = 4, GY = 6;

        struct Slot { public float X, Y, W, H; public bool Front, Shorts; }

        static IEnumerable<Slot> Slots()
        {
            IEnumerable<Slot> Number(float y, float w, float h, float gap, float cx, bool front, bool shorts)
            {
                // Seen by the viewer: tens on the viewer's left. From behind that is -X; from the front it is +X.
                float side = front ? 1f : -1f, off = (w + gap) * 0.5f;
                yield return new Slot { X = cx + side * off, Y = y, W = w, H = h, Front = front, Shorts = shorts };
                yield return new Slot { X = cx - side * off, Y = y, W = w, H = h, Front = front, Shorts = shorts };
                yield return new Slot { X = cx, Y = y, W = w, H = h, Front = front, Shorts = shorts };
            }
            foreach (var x in Number(1.27f, 0.14f, 0.24f, 0.02f, 0f, false, false)) yield return x;
            foreach (var x in Number(1.37f, 0.055f, 0.09f, 0.008f, 0f, true, false)) yield return x;
            foreach (var x in Number(0.72f, 0.045f, 0.075f, 0.006f, 0.095f, true, true)) yield return x;
            const float lw = 0.032f, pitch = 0.034f, ly = 1.445f;
            for (int k = 0; k < 8; k++) yield return new Slot { X = (k - 3.5f) * pitch, Y = ly, W = lw, H = 0.05f };   // left to right as seen from behind = -X to +X
            for (int k = 0; k < 9; k++) yield return new Slot { X = (k - 4f) * pitch, Y = ly, W = lw, H = 0.05f };
        }

        /// A copy of the body mesh (the original is not touched) with the shorts' waistband, which the shirt covers, up to
        /// 12 mm further in: in motion it came through the back of the shirt, as patches of one colour on a patterned kit.
        static Mesh BodyMesh(Mesh body, Vector3[] world, int[] shorts, float hem, float zc, Matrix4x4 toMesh)
        {
            var copy = UnityEngine.Object.Instantiate(body); copy.name = "Kit_Body";
            var v = copy.vertices; int moved = 0;
            foreach (int i in shorts.Distinct())
            {
                float k = Mathf.InverseLerp(hem + 0.01f, hem + 0.04f, world[i].y);
                if (k <= 0f) continue;
                v[i] += toMesh.MultiplyVector(new Vector3(-world[i].x, 0f, zc - world[i].z).normalized * (0.012f * k)); moved++;
            }
            copy.vertices = v;
            string path = CharacterLabSetup.Root + "/Kit_Body.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(copy, path);
            Debug.Log($"HADAF_KIT body mesh: {moved} waistband vertices moved in");
            return copy;
        }

        static Mesh MarkingsMesh(Mesh body, Vector3[] world, int[] shirtTris, int[] shortsTris)
        {
            var bv = body.vertices; var bn = body.normals; var bw = body.boneWeights;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>();
            var weights = new List<BoneWeight>(); var tris = new List<int>(); var trisShorts = new List<int>();
            int id = 0;
            foreach (var sl in Slots())
            {
                int[] surf = sl.Shorts ? shortsTris : shirtTris;
                float dir = sl.Front ? -1f : 1f;                   // ray direction along Z: from behind (+Z) or from the front (-Z)
                int start = verts.Count;
                for (int j = 0; j <= GY; j++)
                    for (int i = 0; i <= GX; i++)
                    {
                        // u runs left to right as the viewer sees it: +X from behind, -X from the front.
                                float x = sl.X + (sl.Front ? -1f : 1f) * (i / (float)GX - 0.5f) * sl.W;
                        float y = sl.Y + (j / (float)GY - 0.5f) * sl.H;
                        float best = float.MaxValue; int bt = -1; Vector3 bb = default;
                        var o = new Vector3(x, y, -dir);
                        for (int t = 0; t < surf.Length; t += 3)
                        {
                            Vector3 a = world[surf[t]], b = world[surf[t + 1]], c = world[surf[t + 2]];
                            if (!RayZ(o, dir, a, b, c, out float d, out Vector3 bary) || d >= best) continue;
                            best = d; bt = t; bb = bary;
                        }
                        if (bt < 0) throw new Exception($"marking slot {id} point ({x:0.000}, {y:0.000}) misses the kit");
                        int ia = surf[bt], ib = surf[bt + 1], ic = surf[bt + 2];
                        Vector3 p = bv[ia] * bb.x + bv[ib] * bb.y + bv[ic] * bb.z;
                        Vector3 n = (bn[ia] * bb.x + bn[ib] * bb.y + bn[ic] * bb.z).normalized;
                        verts.Add(p + n * 0.005f); norms.Add(n);
                        uv0.Add(new Vector2(i / (float)GX, j / (float)GY)); uv1.Add(new Vector2(id, 0));
                        weights.Add(bw[bb.x >= bb.y && bb.x >= bb.z ? ia : bb.y >= bb.z ? ib : ic]);
                    }
                var slotTris = new List<int>();
                for (int j = 0; j < GY; j++)
                    for (int i = 0; i < GX; i++)
                    {
                        int k = start + j * (GX + 1) + i;
                        slotTris.AddRange(new[] { k, k + GX + 1, k + 1, k + 1, k + GX + 1, k + GX + 2 });
                    }
                // Faces must point away from the body: flip the slot if its first face points into it.
                Vector3 fn = Vector3.Cross(verts[slotTris[1]] - verts[slotTris[0]], verts[slotTris[2]] - verts[slotTris[0]]);
                if (Vector3.Dot(fn, norms[slotTris[0]]) < 0) for (int t = 0; t < slotTris.Count; t += 3) (slotTris[t + 1], slotTris[t + 2]) = (slotTris[t + 2], slotTris[t + 1]);
                (sl.Shorts ? trisShorts : tris).AddRange(slotTris);
                id++;
            }
            if (id != SlotCount) throw new Exception("slot count " + id);
            var mesh = new Mesh { name = "Kit_Markings" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1);
            mesh.boneWeights = weights.ToArray(); mesh.bindposes = body.bindposes;
            mesh.subMeshCount = 2;                       // 0 = on the shirt, 1 = on the shorts (its own colour)
            mesh.SetTriangles(tris, 0); mesh.SetTriangles(trisShorts, 1);
            mesh.RecalculateBounds();
            string path = CharacterLabSetup.Root + "/Kit_Numbers.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"HADAF_KIT markings mesh slots={id} verts={verts.Count} tris={tris.Count / 3}+{trisShorts.Count / 3}");
            return mesh;
        }

        /// Ray along dir * Z from o (dir = +1 or -1); barycentric hit and distance.
        static bool RayZ(Vector3 o, float dir, Vector3 a, Vector3 b, Vector3 c, out float d, out Vector3 bary)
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
            d = (a.z * w0 + b.z * w1 + c.z * w2 - o.z) * dir;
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
        /// With `rank` (one value per triangle), only the highest-ranked triangles of a texel paint it.
        static Color[] Raster(int[] tris, Vector2[] uv, Shade shade, float[] rank = null)
        {
            int N = Size;
            var acc = new Color[N * N]; var cnt = new int[N * N];
            float[] top = null;
            if (rank != null) { top = Enumerable.Repeat(-2f, N * N).ToArray(); Pass(true); }
            Pass(false);
            void Pass(bool ranking)
            {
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
                            if (ranking) { top[y * N + x] = Mathf.Max(top[y * N + x], rank[t / 3]); continue; }
                            if (top != null && rank[t / 3] < top[y * N + x] - 0.1f) continue;
                            acc[y * N + x] += shade(a, b, c, new Vector3(w0, w1, w2)); cnt[y * N + x]++;
                        }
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
