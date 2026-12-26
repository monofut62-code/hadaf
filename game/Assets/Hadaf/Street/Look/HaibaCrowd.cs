using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// The neighbours on the steps: one jointed body drawn once for each of them by its number, dressed, posed and moved by HaibaCrowd.shader. They follow the
    /// ball with their heads, clap, sway, jump when their side scores and hold their heads when the other does.
    public sealed class HaibaCrowd : MonoBehaviour
    {
        /// Feet and size; way he faces, a number of his own, side (0 ours, 1 theirs, 2 neither); shirt and its pattern; skin and what is on the head; hair and what is in the hand; trousers and breadth.
        struct One { public Vector4 At, Face, Shirt, Skin, Hair, Legs; }
        sealed class Stand { public Vector4[] Seats; public Vector3 Inward; public float Ours, Theirs; public int First; public GraphicsBuffer Ones; public Material Look; public RenderParams How, Shade; public int Count; }
        readonly List<Stand> _stands = new List<Stand>(); Mesh _body, _far, _shape; System.Random _r = new System.Random(77); int _seats; float _us, _them, _usFor, _themFor, _tense, _clock; public int Count { get; private set; } public int Us { get; private set; } public int Them { get; private set; }
        static readonly int Mood = Shader.PropertyToID("_HaibaMood"), Ball = Shader.PropertyToID("_HaibaBall"), Rival = Shader.PropertyToID("_HaibaRival");

        float F(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        static Vector4 V(Color c, float w) { c = c.linear; return new Vector4(c.r, c.g, c.b, w); }

        /// A stand and its seats; w of a seat: how late it is taken, 0 to 1. `ours`, `theirs`: each side's share of the people on it when we are followed as at first.
        public void Add(Material look, List<Vector4> seats, Vector3 inward, float ours, float theirs)
        {
            if (!_body) { _body = Body(0); _far = Body(1); _shape = Body(2); }
            var box = new Bounds((Vector3)seats[0] + Vector3.up, Vector3.one); foreach (var p in seats) box.Encapsulate(new Bounds((Vector3)p + Vector3.up * 1.2f, new Vector3(2f, 3f, 2f)));
            var b = new Stand { Seats = seats.ToArray(), Inward = inward, Ours = ours, Theirs = theirs, First = _seats, Ones = new GraphicsBuffer(GraphicsBuffer.Target.Structured, seats.Count, 96), Look = new Material(look) }; _seats += seats.Count;
            b.Look.SetBuffer("_Ones", b.Ones); b.How = new RenderParams(b.Look) { worldBounds = box, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }; b.Shade = b.How; b.Shade.shadowCastingMode = ShadowCastingMode.ShadowsOnly; _stands.Add(b);
        }

        /// Who sits on a stand when we are followed by so many (0 to 1, a half as at first): the share of ours, of theirs, and how full it is.
        static (float ours, float theirs, float full) Share(Stand s, float followed)
        {
            float up = Mathf.Clamp01(followed * 2f - 1f), down = Mathf.Clamp01(1f - followed * 2f);
            return (s.Ours * (1f - 0.88f * down) + (1f - s.Ours) * 0.55f * up, s.Theirs * (1f - 0.65f * up) + (1f - s.Theirs) * 0.45f * down, 0.84f - 0.20f * down + 0.15f * up);
        }

        // Each seat has numbers of its own, so the same people come back and only the difference comes or goes.
        static System.Random Seat(int i) { uint h = (uint)i * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return new System.Random((int)(h & 0x7fffffff)); }
        static int Side(float who, float ours, float theirs) => who < ours ? 0 : who >= 1f - theirs ? 1 : 2;

        /// How many of ours and of theirs would come.
        public (int us, int them) Expect(float followed)
        {
            int us = 0, them = 0; foreach (var s in _stands) { var (o, t, full) = Share(s, followed); for (int i = 0; i < s.Seats.Length; i++) if (s.Seats[i].w < full) { int side = Side((float)Seat(s.First + i).NextDouble(), o, t); if (side == 0) us++; else if (side == 1) them++; } } return (us, them);
        }

        /// Before a match: the stands fill.
        public void Gather(float followed) { Count = 0; foreach (var s in _stands) Sit(s, followed); (Us, Them) = Expect(followed); Debug.Log($"HADAF_CROWD followed={followed:0.00} people={Count} us={Us} them={Them}"); }

        void Sit(Stand b, float followed)
        {
            var (ours, theirs, full) = Share(b, followed); var inward = b.Inward;
            var side = Vector3.Cross(Vector3.up, inward); var all = new List<One>(b.Seats.Length);
            Color[] skins = { new Color(0.95f, 0.78f, 0.66f), new Color(0.91f, 0.72f, 0.58f), new Color(0.85f, 0.65f, 0.50f), new Color(0.74f, 0.54f, 0.40f), new Color(0.52f, 0.36f, 0.27f) }, hairs = { new Color(0.07f, 0.05f, 0.045f), new Color(0.13f, 0.08f, 0.05f), new Color(0.24f, 0.14f, 0.08f), new Color(0.55f, 0.52f, 0.50f), new Color(0.42f, 0.27f, 0.13f) };
            Color[] plain = { new Color(0.82f, 0.80f, 0.75f), new Color(0.20f, 0.24f, 0.33f), new Color(0.36f, 0.42f, 0.34f), new Color(0.55f, 0.35f, 0.26f), new Color(0.30f, 0.50f, 0.60f), new Color(0.42f, 0.42f, 0.45f), new Color(0.72f, 0.56f, 0.42f), new Color(0.13f, 0.13f, 0.15f) }, legs = { new Color(0.16f, 0.21f, 0.33f), new Color(0.10f, 0.10f, 0.12f), new Color(0.44f, 0.38f, 0.29f), new Color(0.30f, 0.33f, 0.38f) };
            for (int i = 0; i < b.Seats.Length; i++)
            {
                if (b.Seats[i].w >= full) continue; _r = Seat(b.First + i); var at = (Vector3)b.Seats[i]; int s = Side(F(0f, 1f), ours, theirs); bool child = F(0f, 1f) < 0.10f; var p = at + side * F(-0.11f, 0.11f) + inward * F(-0.12f, 0.14f); var face = (inward + side * F(-0.25f, 0.25f)).normalized; float h = F(0f, 1f);
                int head = h < 0.46f ? 0 : h < 0.64f ? 1 : h < 0.80f ? 2 : h < 0.86f ? 3 : 4; var shirt = s == 0 ? StreetView.Us : s == 1 ? Color.white : plain[_r.Next(plain.Length)]; var hair = head == 1 || head == 2 ? (s == 0 ? (F(0f, 1f) < 0.5f ? new Color(0.10f, 0.10f, 0.12f) : StreetView.Us) : s == 1 ? Color.white : plain[_r.Next(plain.Length)]) : hairs[_r.Next(hairs.Length)];
                float hold = F(0f, 1f); int item = hold < 0.13f ? 1 : s < 2 && hold < 0.17f ? 2 : 0;       // 1 a telephone with its light on, 2 a flare
                all.Add(new One { At = new Vector4(p.x, p.y, p.z, child ? F(0.72f, 0.82f) : F(0.93f, 1.05f)), Face = new Vector4(face.x, face.z, F(0f, 1f), s), Shirt = V(shirt, _r.Next(4)), Skin = V(Color.Lerp(skins[_r.Next(skins.Length)], skins[1], 0.3f), head), Hair = V(hair, item), Legs = V(legs[_r.Next(legs.Length)], F(0.90f, 1.18f)) });
            }
            b.Ones.SetData(all); b.Count = all.Count; Count += all.Count;
        }

        /// side 0 ours, 1 theirs.
        public void Cheer(int side, float seconds) { if (side == 0) { _usFor = seconds; _themFor = 0f; } else { _themFor = seconds; _usFor = 0f; } }
        /// The rivals' people wear what the rivals wear.
        public static void Dress(Color rival) => Shader.SetGlobalVector(Rival, (Vector4)rival.linear);

        /// Every frame: where the ball is, and how near a goal.
        public void Follow(Vector3 ball, float halfLength, float dt)
        {
            _clock += dt; _usFor -= dt; _themFor -= dt; float k = 1f - Mathf.Exp(-dt * 5f); _us = Mathf.Lerp(_us, _usFor > 0f ? 1f : 0f, k); _them = Mathf.Lerp(_them, _themFor > 0f ? 1f : 0f, k); _tense = Mathf.Lerp(_tense, Mathf.InverseLerp(halfLength * 0.45f, halfLength * 0.9f, Mathf.Abs(ball.x)), 1f - Mathf.Exp(-dt * 2f));
            Shader.SetGlobalVector(Mood, new Vector4(_us, _them, _tense, _clock)); Shader.SetGlobalVector(Ball, ball);
        }

        void LateUpdate()
        {
            var eye = Camera.main; foreach (var s in _stands) { bool near = eye && s.How.worldBounds.SqrDistance(eye.transform.position) < 49f; Graphics.RenderMeshPrimitives(s.How, near ? _body : _far, 0, s.Count); Graphics.RenderMeshPrimitives(s.Shade, _shape, 0, s.Count); }
        }
        void OnDestroy() { foreach (var s in _stands) { s.Ones.Release(); Destroy(s.Look); } _stands.Clear(); if (_body) Destroy(_body); if (_far) Destroy(_far); if (_shape) Destroy(_shape); }

        // ------------------------------------------------------------------ the body
        /// Rings of an ellipse up an axis. Trunk and head stand where they are; a limb's y runs 0 to 1 to the joint and 1 to 2 beyond it, and the shader bends it.
        /// uv: round, along; uv2.x: which part. `rough`: 1 fewer sides, for a camera far off; 2 no small parts either, for the shadow.
        static Mesh Body(int rough)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var id = new List<Vector2>(); var t = new List<int>();
            void Loft(int part, int round, params float[] r)      // y, half width, half depth, forward: four a ring
            {
                if (rough == 2 && (part == 2 || part == 3 || part == 4 || part >= 9)) return; if (rough > 0) round = part <= 4 && rough == 1 ? 7 : 4;
                int rings = r.Length / 4, first = v.Count;
                for (int k = 0; k < rings; k++) for (int a = 0; a <= round; a++)
                    {
                        float w = a * 2f * Mathf.PI / round, x = Mathf.Sin(w), z = Mathf.Cos(w), rx = r[k * 4 + 1], rz = r[k * 4 + 2]; int lo = Mathf.Max(0, k - 1), hi = Mathf.Min(rings - 1, k + 1); float dy = Mathf.Max(1e-4f, r[hi * 4] - r[lo * 4]), dr = (r[hi * 4 + 1] + r[hi * 4 + 2] - r[lo * 4 + 1] - r[lo * 4 + 2]) / 2f; if (part >= 5 && part <= 8) dy *= 0.3f;
                        v.Add(new Vector3(x * rx, r[k * 4], z * rz + r[k * 4 + 3])); n.Add(new Vector3(x / Mathf.Max(rx, 0.01f) * Mathf.Max(rx, rz), -dr / dy, z / Mathf.Max(rz, 0.01f) * Mathf.Max(rx, rz)).normalized); uv.Add(new Vector2(a / (float)round, k / (rings - 1f))); id.Add(new Vector2(part, 0f));
                    }
                for (int k = 0; k + 1 < rings; k++) for (int a = 0; a < round; a++) { int i = first + k * (round + 1) + a, j = i + round + 1; t.Add(i); t.Add(i + 1); t.Add(j); t.Add(i + 1); t.Add(j + 1); t.Add(j); }
            }
            void Ball(int part, int round, int rings, Vector3 c, Vector3 s, float from = 0f)
            {
                var r = new float[rings * 4]; for (int k = 0; k < rings; k++) { float a = Mathf.Lerp(from, 1f, k / (rings - 1f)) * Mathf.PI; r[k * 4] = c.y - s.y * Mathf.Cos(a); r[k * 4 + 1] = s.x * Mathf.Sin(a) + 1e-4f; r[k * 4 + 2] = s.z * Mathf.Sin(a) + 1e-4f; r[k * 4 + 3] = c.z; } Loft(part, round, r);
            }
            // 0 trunk, 1 head and neck, 2 hair, 3 peak of a cap, 4 head cloth, 5 6 arms, 7 8 legs, 9 10 shoes, 11 what is in the hand
            Loft(0, 12, 0.80f, 0.150f, 0.105f, 0f, 0.92f, 0.160f, 0.115f, 0f, 1.04f, 0.145f, 0.105f, 0.005f, 1.18f, 0.165f, 0.115f, 0.012f, 1.31f, 0.180f, 0.112f, 0.008f, 1.39f, 0.165f, 0.092f, 0f, 1.445f, 0.105f, 0.068f, -0.008f, 1.475f, 0.058f, 0.052f, -0.008f);
            Loft(1, 12, 1.43f, 0.052f, 0.052f, -0.010f, 1.49f, 0.049f, 0.052f, -0.004f, 1.515f, 0.046f, 0.062f, 0.016f, 1.535f, 0.058f, 0.082f, 0.012f, 1.57f, 0.070f, 0.094f, 0.006f, 1.61f, 0.077f, 0.099f, 0f, 1.65f, 0.078f, 0.100f, -0.004f, 1.69f, 0.069f, 0.089f, -0.008f, 1.72f, 0.043f, 0.055f, -0.010f, 1.732f, 0.001f, 0.001f, -0.010f);
            Ball(2, 12, 6, new Vector3(0f, 1.645f, -0.020f), new Vector3(0.089f, 0.105f, 0.108f), 0.36f);
            Loft(3, 10, 1.662f, 0.066f, 0.075f, 0.100f, 1.670f, 0.068f, 0.078f, 0.100f, 1.674f, 0.001f, 0.001f, 0.09f);
            Loft(4, 12, 1.36f, 0.165f, 0.125f, -0.005f, 1.43f, 0.120f, 0.100f, -0.008f, 1.50f, 0.084f, 0.084f, -0.018f, 1.57f, 0.091f, 0.098f, -0.022f, 1.65f, 0.093f, 0.105f, -0.022f, 1.71f, 0.078f, 0.090f, -0.020f, 1.745f, 0.045f, 0.052f, -0.016f, 1.758f, 0.001f, 0.001f, -0.016f);
            foreach (int p in new[] { 5, 6 }) Loft(p, 7, -0.10f, 0.030f, 0.030f, 0f, 0.05f, 0.058f, 0.058f, 0f, 0.40f, 0.054f, 0.054f, 0f, 0.66f, 0.056f, 0.056f, 0f, 0.68f, 0.040f, 0.042f, 0f, 1.0f, 0.037f, 0.039f, 0f, 1.3f, 0.037f, 0.037f, 0f, 1.95f, 0.024f, 0.027f, 0f, 2.10f, 0.038f, 0.024f, 0f, 2.32f, 0.038f, 0.020f, 0f, 2.55f, 0.022f, 0.012f, 0f, 2.60f, 0.001f, 0.001f, 0f);
            foreach (int p in new[] { 7, 8 }) Loft(p, 8, -0.12f, 0.070f, 0.070f, 0f, 0.10f, 0.088f, 0.092f, 0f, 0.60f, 0.072f, 0.076f, 0f, 1.0f, 0.060f, 0.064f, 0f, 1.45f, 0.057f, 0.062f, 0f, 1.98f, 0.052f, 0.056f, 0f);
            foreach (int p in new[] { 9, 10 }) Ball(p, 8, 5, new Vector3(0f, -0.035f, 0.055f), new Vector3(0.048f, 0.050f, 0.125f));
            Loft(11, 4, -0.01f, 0.001f, 0.001f, 0f, 0f, 0.050f, 0.012f, 0f, 0.15f, 0.050f, 0.012f, 0f, 0.16f, 0.001f, 0.001f, 0f);
            var m = new Mesh { name = "Neighbour", indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, id); m.SetTriangles(t, 0); Debug.Log($"HADAF_CROWD body rough={rough} vertices={v.Count} triangles={t.Count / 3}"); return m;
        }
    }
}
