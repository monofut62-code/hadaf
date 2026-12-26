using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// Everything on the roofs that never moves, once it has been put up piece by piece: what no camera of the match can ever see is left out, the light of the sky that
    /// each point gets is worked out once, and the rest becomes a few packed meshes with a single material, one for each part of the neighbourhood.
    public static class StreetMasonry
    {
        /// 32 bytes a corner: place in 16 bits a side of the mesh's own box, direction, colour and smoothness, strip of the trim sheet, what it is made of, light.
        [StructLayout(LayoutKind.Sequential)] struct Corner { public short X, Y, Z, W; public uint Normal, Colour; public short U, V; public uint Made, More, Light; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.SNorm16, 4), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.SNorm16, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.UNorm8, 4),
        };
        sealed class Part { public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> S = new List<Vector2>(); public readonly List<Piece> Of = new List<Piece>(); public readonly List<int> T = new List<int>(); }
        sealed class Piece { public uint Colour, Made, More; public float Trim; public bool Fine; }
        public struct Block { public Vector3 Lo, Hi; public Vector3 Colour; }

        /// How much there was and what is left, for the log.
        public static string Report = "";
        static uint B(float a, float b, float c, float d) { uint Q(float x) => (uint)Mathf.RoundToInt(Mathf.Clamp01(x) * 255f); return Q(a) | Q(b) << 8 | Q(c) << 16 | Q(d) << 24; }
        static uint S(Vector3 n) { uint Q(float x) => (uint)(byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(x, -1f, 1f) * 127f); return Q(n.x) | Q(n.y) << 8 | Q(n.z) << 16; }

        // ------------------------------------------------------------------ what can be seen
        static bool Hit(in Block b, Vector3 o, Vector3 inv, float far)
        {
            float a0 = (b.Lo.x - o.x) * inv.x, a1 = (b.Hi.x - o.x) * inv.x, b0 = (b.Lo.y - o.y) * inv.y, b1 = (b.Hi.y - o.y) * inv.y, c0 = (b.Lo.z - o.z) * inv.z, c1 = (b.Hi.z - o.z) * inv.z;
            float near = Mathf.Max(Mathf.Max(Mathf.Min(a0, a1), Mathf.Min(b0, b1)), Mathf.Min(c0, c1)), end = Mathf.Min(Mathf.Min(Mathf.Max(a0, a1), Mathf.Max(b0, b1)), Mathf.Max(c0, c1)); return end > Mathf.Max(near, 0.01f) && near < far;
        }
        static Vector3 Inv(Vector3 d) => new Vector3(1f / (Mathf.Abs(d.x) < 1e-6f ? 1e-6f : d.x), 1f / (Mathf.Abs(d.y) < 1e-6f ? 1e-6f : d.y), 1f / (Mathf.Abs(d.z) < 1e-6f ? 1e-6f : d.z));

        /// Every place a camera of the match may be, over the court and, for its reflection, under it.
        public static List<Vector3> Eyes(float hl, float hw)
        {
            var e = new List<Vector3>(); foreach (float y in new[] { 0.9f, 2.6f, 5f, 8.6f }) for (float x = -hl; x <= hl + 0.1f; x += hl / 4f) for (float z = -hw - 9f; z <= hw - 0.5f; z += 3.5f) { if (z > hw - 4f && y > 6f) continue; e.Add(new Vector3(x, y, z)); } foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -1.2f, 0f, 1.2f }) e.Add(new Vector3(s * (hl + 2.1f), 1.9f, z)); return e;   // the last: from behind the nets
        }

        /// Is any of these points seen from any of the eyes? Last things that were in the way are tried first.
        public static bool Seen(Vector3[] points, List<Vector3> eyes, Block[] walls, int self)
        {
            foreach (var p in points)
            {
                int last = -1;
                foreach (var e in eyes)
                {
                    var d = p - e; var inv = Inv(d); if (last >= 0 && last != self && Hit(walls[last], e, inv, 0.999f)) continue; bool free = true;
                    for (int i = 0; i < walls.Length; i++) if (i != self && Hit(walls[i], e, inv, 0.999f)) { last = i; free = false; break; } if (free) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ the light of the sky
        static readonly Vector3[] Sphere = Enumerable.Range(0, 48).Select(i => { float y = 1f - (i + 0.5f) / 24f, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }).ToArray();
        /// xyz: colour of what lies round it, as light thrown back; w: how much of the sky it sees.
        public static Vector4 Sky(Vector3 p, Vector3 n, Block[] walls) => Sky(p, n, walls, walls.Length);
        static Vector4 Sky(Vector3 p, Vector3 n, Block[] walls, int count)
        {
            float all = 0f, sky = 0f; var back = Vector3.zero;
            foreach (var d in Sphere)
            {
                float w = Vector3.Dot(d, n); if (w <= 0.02f) continue; all += w; var inv = Inv(d); float near = 40f; int hit = -1;
                for (int i = 0; i < count; i++)
                {
                    ref readonly var b = ref walls[i]; float a0 = (b.Lo.x - p.x) * inv.x, a1 = (b.Hi.x - p.x) * inv.x, b0 = (b.Lo.y - p.y) * inv.y, b1 = (b.Hi.y - p.y) * inv.y, c0 = (b.Lo.z - p.z) * inv.z, c1 = (b.Hi.z - p.z) * inv.z;
                    float from = Mathf.Max(Mathf.Max(Mathf.Min(a0, a1), Mathf.Min(b0, b1)), Mathf.Min(c0, c1)), to = Mathf.Min(Mathf.Min(Mathf.Max(a0, a1), Mathf.Max(b0, b1)), Mathf.Max(c0, c1)); if (to > Mathf.Max(from, 0f) && from > -0.02f && from < near) { near = from; hit = i; }
                }
                if (hit < 0) sky += d.y > -0.15f ? w : 0.4f * w; else back += w * walls[hit].Colour;
            }
            all = Mathf.Max(all, 1e-3f); back /= all; return new Vector4(back.x, back.y, back.z, sky / all);
        }

        /// The same light for a flat floor, as a small picture: `wide` by `deep` metres round the middle, turned as the court's plane is.
        public static Texture2D Floor(float wide, float deep, Block[] walls)
        {
            int w = Mathf.CeilToInt(wide * 4f), h = Mathf.CeilToInt(deep * 4f); var px = new Color[w * h]; walls = walls.Where((b, i) => i == 0 || b.Hi.y > 0.1f && b.Lo.x < wide / 2f + 6f && b.Hi.x > -wide / 2f - 6f && b.Lo.z < deep / 2f + 6f && b.Hi.z > -deep / 2f - 6f).ToArray(); System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { var l = Sky(new Vector3(((x + 0.5f) / w - 0.5f) * wide, 0.03f, ((y + 0.5f) / h - 0.5f) * deep), Vector3.up, walls); px[y * w + x] = new Color(l.x, l.y, l.z, l.w); } });
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { name = "Light of the sky", wrapMode = TextureWrapMode.Clamp }; t.SetPixels(px); t.Apply(false, true); return t;
        }

        // ------------------------------------------------------------------ the pieces become a few meshes
        /// Takes every still piece under `root` that wears the wall shader. `at`: where the court ends.
        public static Block[] Build(Transform root, Shader lit, Material look, Transform into, Block[] nearby, float hl, float hw, bool cull)
        {
            float began = Time.realtimeSinceStartup, culled = 0f, joined = 0f; var pieces = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.sharedMaterial.shader == lit).ToArray(); var blocks = new List<Block>(nearby); var index = new int[pieces.Length]; var boxes = pieces.Select(p => p.bounds).ToArray();
            for (int i = 0; i < pieces.Length; i++)
            {
                index[i] = -1; bool cube = pieces[i].GetComponent<MeshFilter>().sharedMesh.vertexCount == 24 && Quaternion.Angle(pieces[i].transform.rotation, Quaternion.identity) < 0.1f; var s = boxes[i].size; if (!cube || Mathf.Min(s.x, s.y, s.z) < 0.19f || Mathf.Max(s.x, s.y, s.z) < 1.2f) continue;
                index[i] = blocks.Count; var c = pieces[i].sharedMaterial.GetColor("_BaseColor"); blocks.Add(new Block { Lo = boxes[i].min, Hi = boxes[i].max, Colour = new Vector3(c.r, c.g, c.b) * 0.5f });
            }
            var walls = blocks.ToArray(); var big = walls.Select((b, i) => (b, i)).Where(x => { var s = x.b.Hi - x.b.Lo; return s.x * s.y > 2f || s.z * s.y > 2f; }).ToArray(); var stop = big.Select(x => x.b).ToArray(); var self = new Dictionary<int, int>(); for (int i = 0; i < big.Length; i++) self[big[i].i] = i;
            var eyes = Eyes(hl, hw); var under = eyes.Where((e, i) => i % 3 == 0).Select(e => new Vector3(e.x, -e.y, e.z)).ToList(); var hidden = new bool[pieces.Length]; var above = stop.Where(b => b.Hi.y > 0.3f).ToArray(); var info = new Piece[pieces.Length]; var fine = new bool[pieces.Length];
            if (cull) System.Threading.Tasks.Parallel.For(0, pieces.Length, i =>
            {
                var b = boxes[i]; if (b.size.magnitude > 60f) return; var p = new List<Vector3>(); for (int k = 0; k < 27; k++) { if (k == 13) continue; p.Add(b.center + Vector3.Scale(b.extents * 1.001f, new Vector3(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1))); }
                p.Sort((x, y) => y.y.CompareTo(x.y)); int own = index[i] >= 0 && self.TryGetValue(index[i], out int o) ? o : -1; if (Seen(p.ToArray(), eyes, stop, own)) return;
                // The mirror under the court sees through the floor, but not through anything that stands on it.
                p.RemoveAll(q => q.y <= 0f); hidden[i] = p.Count == 0 || !Seen(p.ToArray(), under, above, -1);
            });
            culled = Time.realtimeSinceStartup; var parts = new Dictionary<(int, bool, int), Part>(); int before = 0, left = 0, seen = 0; var made = new Dictionary<Material, Piece>(); var pos = new List<Vector3>(); var nor = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i < pieces.Length; i++)
            {
                var r = pieces[i]; var mesh = r.GetComponent<MeshFilter>().sharedMesh; before += mesh.vertexCount; if (hidden[i]) { Object.DestroyImmediate(r.gameObject); continue; }
                seen++; var m = r.sharedMaterial; if (!made.TryGetValue(m, out var piece)) { var c = m.GetColor("_BaseColor"); made[m] = piece = new Piece { Colour = B(c.r, c.g, c.b, m.GetFloat("_Smoothness")), Made = B(m.GetFloat("_Set") / 4f, m.GetFloat("_Worn"), m.GetFloat("_Detail") / 2f, 0f), More = B(m.GetFloat("_Glint") / 2f, m.GetFloat("_Wash"), m.GetFloat("_Keep") / 16f, m.GetFloat("_Metallic")), Trim = m.GetFloat("_Trim") }; }
                var at = boxes[i].center; float away = Mathf.Max(Mathf.Abs(at.x) - hl - 6f, at.z - hw - 6f); int where = away <= 0f || at.z < hw && Mathf.Abs(at.x) < hl + 6f ? 0 : 1 + Mathf.Clamp(Mathf.FloorToInt((at.x + 51f) / 34f), 0, 2) + (at.z > 55f ? 3 : 0); bool shadow = r.shadowCastingMode != ShadowCastingMode.Off;
                if (!parts.TryGetValue((where, shadow, r.gameObject.layer), out var to)) parts[(where, shadow, r.gameObject.layer)] = to = new Part();
                var x = r.transform.localToWorldMatrix; var turn = x.inverse.transpose; mesh.GetVertices(pos); mesh.GetNormals(nor); mesh.GetTriangles(tri, 0); var size = boxes[i].size; bool near = where == 0 && index[i] >= 0, isBrick = m.GetFloat("_Set") == 1f;
                if (mesh.vertexCount == 24)
                {
                    // A box: its faces one by one, those nobody can see left out, near the court cut into pieces small enough to carry the light.
                    foreach (var side in nor.Select((v, i) => (v, i)).GroupBy(v => Vector3Int.RoundToInt(v.v)))
                    {
                        var at4 = side.Select(v => v.i).ToArray(); Vector3 a = x.MultiplyPoint3x4(pos[at4[0]]), b = x.MultiplyPoint3x4(pos[at4[1]]), c = x.MultiplyPoint3x4(pos[at4[2]]), d = x.MultiplyPoint3x4(pos[at4[3]]), n = turn.MultiplyVector(nor[at4[0]]).normalized; if (cull && !shadow && n.z > 0.9f && at.z > hw + 1f) continue; if (cull && n.y < -0.9f && a.y < -2f) continue;
                        // Four corners in any order: the two that lie across, the two that lie along.
                        var q = new[] { a, b, c, d }; var o = a; var far = q.OrderByDescending(v => (v - o).sqrMagnitude).First(); var rest = q.Where(v => v != o && v != far).ToArray(); if (rest.Length != 2) { rest = new[] { b, c }; } var e = rest[0] - o; var g = rest[1] - o; if (Vector3.Dot(Vector3.Cross(e, g), n) < 0f) { var s = e; e = g; g = s; }
                        int ne = near ? Mathf.Clamp(Mathf.CeilToInt(e.magnitude / 1.6f), 1, 24) : 1, ng = near ? Mathf.Clamp(Mathf.CeilToInt(g.magnitude / 0.8f), 1, 24) : 1; if (near && g.magnitude < 0.5f) ng = 1; if (near && e.magnitude < 0.5f) ne = 1; float trim = Mathf.Min(e.magnitude, g.magnitude) <= 1.6f ? piece.Trim : 0f; if (piece.Trim == 0f && Mathf.Min(e.magnitude, g.magnitude) < 0.62f && Mathf.Min(e.magnitude, g.magnitude) > 0.17f && Mathf.Max(e.magnitude, g.magnitude) > 3f && isBrick) trim = 4f;
                        bool along = e.sqrMagnitude >= g.sqrMagnitude; int first = to.P.Count; var own = trim == 0f ? piece : new Piece { Colour = piece.Colour, Made = piece.Made & 0xffffff | (uint)(Mathf.RoundToInt(trim) * 32) << 24, More = piece.More };
                        for (int v = 0; v <= ng; v++) for (int u = 0; u <= ne; u++) { float s = u / (float)ne, t = v / (float)ng; var p = o + e * s + g * t; to.P.Add(p); to.N.Add(n); to.Of.Add(own); float long_ = along ? s * e.magnitude : t * g.magnitude, across = along ? t : s; if (Mathf.Abs(n.y) < 0.5f && Mathf.Abs((along ? g : e).normalized.y) > 0.7f && (along ? g : e).y < 0f) across = 1f - across; to.S.Add(new Vector2(long_ + (at.x + at.z) % 2f, across)); }
                        for (int v = 0; v < ng; v++) for (int u = 0; u < ne; u++) { int k = first + v * (ne + 1) + u, w = k + ne + 1; to.T.Add(k); to.T.Add(k + 1); to.T.Add(w); to.T.Add(k + 1); to.T.Add(w + 1); to.T.Add(w); }
                    }
                }
                else
                {
                    int first = to.P.Count; var own = piece.Trim == 0f ? piece : new Piece { Colour = piece.Colour, Made = piece.Made & 0xffffff | (uint)(Mathf.RoundToInt(piece.Trim) * 32) << 24, More = piece.More };
                    for (int k = 0; k < pos.Count; k++) { var p = x.MultiplyPoint3x4(pos[k]); to.P.Add(p); to.N.Add(turn.MultiplyVector(nor[k]).normalized); to.Of.Add(own); to.S.Add(new Vector2(Mathf.Atan2(pos[k].z, pos[k].x) * size.x * 0.5f, Mathf.Clamp01(pos[k].y * 0.5f + 0.5f))); } foreach (int k in tri) to.T.Add(first + k);
                }
                Object.DestroyImmediate(r.gameObject);
            }
            foreach (var m in made.Keys) Object.Destroy(m);            // their colours are in the corners now
            joined = Time.realtimeSinceStartup; int tris = 0, bytes = 0;
            foreach (var kv in parts.OrderBy(k => k.Key))
            {
                var p = kv.Value; int n = p.P.Count; left += n; tris += p.T.Count / 3; var box = new Bounds(p.P[0], Vector3.zero); foreach (var v in p.P) box.Encapsulate(v); var half = Vector3.Max(box.extents, Vector3.one * 0.01f); var light = new uint[n]; bool near = kv.Key.Item1 == 0;
                var round = walls.Where(b => { var o = new Bounds((b.Lo + b.Hi) * 0.5f, b.Hi - b.Lo + Vector3.one * (near ? 10f : 20f)); return o.Intersects(box); }).ToArray();
                float reach = near ? 200f : 14f;
                // Each corner asks only the walls before it and, among the houses, near it.
                System.Threading.Tasks.Parallel.For(0, n, () => new Block[round.Length], (k, _, mine) =>
                {
                    var o = p.N[k]; var q = p.P[k] + o * 0.06f + (box.center - p.P[k]).normalized * 0.01f; int c = 0;
                    foreach (var b in round)
                    {
                        if ((o.x > 0f ? b.Hi.x - q.x : b.Lo.x - q.x) * o.x + (o.y > 0f ? b.Hi.y - q.y : b.Lo.y - q.y) * o.y + (o.z > 0f ? b.Hi.z - q.z : b.Lo.z - q.z) * o.z <= 0f) continue;
                        if (Mathf.Max(Mathf.Max(b.Lo.x - q.x, q.x - b.Hi.x), Mathf.Max(b.Lo.z - q.z, q.z - b.Hi.z)) < reach) mine[c++] = b;
                    }
                    var l = Sky(q, o, mine, c); light[k] = B(l.x, l.y, l.z, l.w); return mine;
                }, _ => { });
                var c = new Corner[n]; for (int k = 0; k < n; k++) { var q = p.P[k] - box.center; var o = p.Of[k]; c[k] = new Corner { X = (short)Mathf.RoundToInt(q.x / half.x * 32767f), Y = (short)Mathf.RoundToInt(q.y / half.y * 32767f), Z = (short)Mathf.RoundToInt(q.z / half.z * 32767f), W = 32767, Normal = S(p.N[k]), Colour = o.Colour, U = (short)Mathf.RoundToInt(Mathf.Clamp(p.S[k].x / 64f, -1f, 1f) * 32767f), V = (short)Mathf.RoundToInt(p.S[k].y * 32767f), Made = o.Made, More = o.More, Light = light[k] }; }
                var mesh = new Mesh { name = $"Masonry {kv.Key}", indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertexBufferParams(n, Layout); mesh.SetVertexBufferData(c, 0, 0, n); mesh.SetTriangles(p.T, 0, false); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f); mesh.UploadMeshData(true); bytes += n * 32 + p.T.Count * (n > 65535 ? 4 : 2);
                // The normals are kept in the world's own directions: the shader does not turn them by the box's scale.
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = kv.Key.Item3 }; go.transform.SetParent(into, false); go.transform.position = box.center; go.transform.localScale = half; go.GetComponent<MeshFilter>().sharedMesh = mesh; var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = look; mr.shadowCastingMode = kv.Key.Item2 ? ShadowCastingMode.On : ShadowCastingMode.Off; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            Report = $"HADAF_MASONRY pieces={pieces.Length} seen={seen} meshes={parts.Count} corners={before}->{left} triangles={tris} kb={bytes / 1024} (was {before * 48 / 1024}) ms={(culled - began) * 1000f:0}+{(joined - culled) * 1000f:0}+{(Time.realtimeSinceStartup - joined) * 1000f:0}"; Debug.Log(Report); return stop;
        }
    }
}
